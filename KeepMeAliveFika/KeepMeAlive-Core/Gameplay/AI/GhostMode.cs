//====================[ Imports ]====================
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Comfort.Common;
using EFT;
using UnityEngine;

namespace KeepMeAlive.Gameplay.AI
{
    //====================[ GhostMode ]====================
    // Removes downed players from AI enemy lists (Host-only for Fika compat) and handles SAIN reflection support.
    public static class GhostMode
    {
        //====================[ Fields & State ]====================
        private static readonly HashSet<string> _ghostedPlayers = new();
        // Groups that had the player as an enemy when ghosting began. On exit only these are
        // restored - re-adding to every group would turn neutral/friendly groups hostile.
        private static readonly Dictionary<string, List<BotsGroup>> _groupsToRestore = new();

        public static void ClearAll()
        {
            _ghostedPlayers.Clear();
            _groupsToRestore.Clear();
            _nextSweep.Clear();
            _warnSkipLogged.Clear();
        }

        private static bool _sainReflectionInitialized;
        private static bool _sainAvailable;
        private static Type _sainBotComponentType;           // SAIN.Components.BotComponent
        private static PropertyInfo _sainEnemyControllerProp; // BotComponent.EnemyController
        private static MethodInfo _sainRemoveEnemyMethod;     // SAINEnemyController.RemoveEnemy(string)

        //====================[ Queries ]====================
        // Returns true if the given player profile is currently ghosted (invisible to AI).
        public static bool IsGhosted(string profileId) => _ghostedPlayers.Contains(profileId);

        // Shared query used by patches to check whether AI may target this player.
        public static bool ShouldIgnore(IPlayer player)
        {
            try
            {
                return player != null && IsGhosted(player.ProfileId);
            }
            catch (Exception ex)
            {
                Plugin.LogSource.LogError($"[GhostMode] Error checking ghost state: {ex.Message}");
                return false;
            }
        }

        // I treat the client as host when it has BotsController or BotOwner instances. True in single-player.
        private static bool IsHost => FikaBridge.IAmHost();

        //====================[ SAIN Reflection ]====================
        // Lazily initializes reflection handles for SAIN types/methods. Safe to call even if SAIN is not installed.
        private static void EnsureSAINReflection()
        {
            if (_sainReflectionInitialized) return;
            
            _sainReflectionInitialized = true;

            try
            {
                var sainAssembly = AppDomain.CurrentDomain.GetAssemblies()
                    .FirstOrDefault(a => a.GetName().Name == "SAIN");

                if (sainAssembly == null)
                {
                    Plugin.LogSource.LogInfo("[GhostMode] SAIN assembly not found - SAIN integration disabled");
                    _sainAvailable = false;
                    return;
                }

                // BotComponent : MonoBehaviour (on same GameObject as BotOwner)
                _sainBotComponentType = sainAssembly.GetType("SAIN.Components.BotComponent");
                if (_sainBotComponentType == null)
                {
                    Plugin.LogSource.LogWarning("[GhostMode] SAIN BotComponent type not found");
                    _sainAvailable = false;
                    return;
                }

                // BotComponent.EnemyController  (SAINEnemyController)
                _sainEnemyControllerProp = _sainBotComponentType.GetProperty(
                    "EnemyController",
                    BindingFlags.Public | BindingFlags.Instance);

                if (_sainEnemyControllerProp == null)
                {
                    Plugin.LogSource.LogWarning("[GhostMode] SAIN EnemyController property not found");
                    _sainAvailable = false;
                    return;
                }

                // SAINEnemyController.RemoveEnemy(string profileId)
                var enemyControllerType = _sainEnemyControllerProp.PropertyType;
                _sainRemoveEnemyMethod = enemyControllerType.GetMethod(
                    "RemoveEnemy",
                    BindingFlags.Public | BindingFlags.Instance,
                    null,
                    new[] { typeof(string) },
                    null);

                if (_sainRemoveEnemyMethod == null)
                {
                    Plugin.LogSource.LogWarning("[GhostMode] SAIN RemoveEnemy(string) method not found");
                    _sainAvailable = false;
                    return;
                }

                _sainAvailable = true;
                Plugin.LogSource.LogInfo("[GhostMode] SAIN reflection initialized successfully");
            }
            catch (Exception ex)
            {
                Plugin.LogSource.LogWarning($"[GhostMode] SAIN reflection init error: {ex.Message}");
                _sainAvailable = false;
            }
        }

        // Removes the player from every SAIN bot's enemy tracking via reflection.
        private static int RemoveFromSAIN(string profileId)
        {
            EnsureSAINReflection();
            if (!_sainAvailable) return 0;

            int removed = 0;
            try
            {
                foreach (var bo in FindAllBotOwners())
                {
                    // SAIN's BotComponent lives on the same GameObject as the BotOwner.
                    var sainBot = bo.GetComponent(_sainBotComponentType);
                    if (sainBot == null) continue;

                    try
                    {
                        var enemyController = _sainEnemyControllerProp.GetValue(sainBot);
                        if (enemyController == null) continue;

                        _sainRemoveEnemyMethod.Invoke(enemyController, new object[] { profileId });
                        removed++;
                    }
                    catch (Exception ex)
                    {
                        Plugin.LogSource.LogWarning($"[GhostMode] SAIN RemoveEnemy error for one bot: {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.LogSource.LogError($"[GhostMode] RemoveFromSAIN error: {ex.Message}");
            }
            return removed;
        }

        //====================[ Execution: Enter ]====================
        public static void EnterGhostMode(Player player)
        {
            if (player == null) return;
            string playerId = player.ProfileId;

            try
            {
                // Mark as ghosted FIRST so the AddEnemy patch blocks re-acquisition
                _ghostedPlayers.Add(playerId);

                if (!IsHost)
                {
                    RevivalDebugLog.LogDebug($"[GhostMode] Enter for {player.Profile.Nickname} ({playerId}) - CLIENT, flag set only");
                    return;
                }

                RevivalDebugLog.LogDebug($"[GhostMode] Enter for {player.Profile.Nickname} ({playerId}) - HOST");
                LogSainPatchStateOnce();
                Sweep(player, reSweep: false);
                _nextSweep[playerId] = Time.time + ResweepSeconds;
            }
            catch (Exception ex)
            {
                Plugin.LogSource.LogError($"[GhostMode] Enter error: {ex.Message}");
            }
        }

        //====================[ Re-sweep ]====================
        // A bot's queued state can put the player back after the first sweep. The host sweeps again every
        // ResweepSeconds and logs each bot that had them back, and where.
        private const float ResweepSeconds = 1f;
        private static readonly Dictionary<string, float> _nextSweep = new();

        // From each human player's tick; acts on the host only.
        public static void Tick(Player player)
        {
            if (player == null || _ghostedPlayers.Count == 0) return;
            string playerId = player.ProfileId;
            if (!_ghostedPlayers.Contains(playerId)) return;
            if (_nextSweep.TryGetValue(playerId, out var next) && Time.time < next) return;
            _nextSweep[playerId] = Time.time + ResweepSeconds;

            try
            {
                if (!IsHost) return;
                Sweep(player, reSweep: true);
            }
            catch (Exception ex)
            {
                Plugin.LogSource.LogError($"[GhostMode] Re-sweep error: {ex.Message}");
            }
        }

        // Takes the player off every bot. reSweep: anything found was re-acquired, and is logged.
        private static void Sweep(Player player, bool reSweep)
        {
            string playerId = player.ProfileId;
            int removedBots = 0;
            int removedGroups = 0;
            int clearedGoals = 0;

            if (!_groupsToRestore.TryGetValue(playerId, out var restoreList))
            {
                restoreList = new List<BotsGroup>();
                _groupsToRestore[playerId] = restoreList;
            }

            // Remove from every BotsGroup FIRST
            foreach (var g in FindAllBotGroups())
            {
                if (g == null || !g.Enemies.ContainsKey(player)) continue;

                try
                {
                    g.RemoveInfo(player);
                    if (!restoreList.Contains(g)) restoreList.Add(g);
                    removedGroups++;
                }
                catch (Exception ex)
                {
                    Plugin.LogSource.LogWarning($"[GhostMode] g.RemoveEnemy error: {ex.Message}");
                }
            }

            // SAIN removal runs BEFORE vanilla CalcGoal so SAIN's CalcGoal patches cannot re-select the downed player.
            int sainRemoved = RemoveFromSAIN(playerId);
            if (sainRemoved > 0 && !reSweep)
            {
                RevivalDebugLog.LogDebug($"[GhostMode] SAIN: removed from {sainRemoved} SAIN bot enemy controllers");
            }

            // Remove the player from BotEnemiesController, clear GoalEnemy/LastEnemy, and stop shooting systems.
            foreach (var bo in FindAllBotOwners())
            {
                try
                {
                    StopWarning(bo, player);

                    string held = null;

                    var ec = bo?.EnemiesController;
                    if (ec != null && ec.EnemyInfos.ContainsKey(player))
                    {
                        ec.Remove(player);
                        removedBots++;
                        held = "EnemyInfos";
                    }

                    var mem = bo?.Memory;
                    if (mem == null)
                    {
                        if (reSweep && held != null) LogReacquired(bo, player, held);
                        continue;
                    }

                    bool wasTargeting = false;

                    if (mem.GoalEnemy?.Person?.ProfileId == playerId)
                    {
                        mem.GoalEnemy = null;    // fires LoseTarget() + OnGoalEnemyChanged
                        clearedGoals++;
                        wasTargeting = true;
                        held = held == null ? "GoalEnemy" : held + "+GoalEnemy";
                    }

                    if (mem.LastEnemy?.Person?.ProfileId == playerId)
                    {
                        mem.LastEnemy = null;    // prevents SuppressShoot fallback
                        held = held == null ? "LastEnemy" : held + "+LastEnemy";
                    }

                    if (reSweep && held != null) LogReacquired(bo, player, held);

                    if (wasTargeting)
                    {
                        try
                        {
                            bo.ShootData?.EndShoot();
                        }
                        catch (Exception ex)
                        {
                            Plugin.LogSource.LogWarning($"[GhostMode] EndShoot error: {ex.Message}");
                        }

                        try
                        {
                            bo.CalcGoal();
                        }
                        catch (Exception ex)
                        {
                            Plugin.LogSource.LogWarning($"[GhostMode] CalcGoal error: {ex.Message}");
                        }
                    }
                }
                catch (Exception ex)
                {
                    Plugin.LogSource.LogWarning($"[GhostMode] bot cleanup error: {ex.Message}");
                }
            }

            ForgetWarnings(player);

            if (reSweep)
            {
                if (removedGroups > 0)
                    Plugin.LogSource.LogWarning($"[GhostMode] Re-sweep: {player.Profile?.Nickname} ({playerId}) was back on {removedGroups} bot group enemy list(s)");
            }
            else
            {
                RevivalDebugLog.LogDebug($"[GhostMode] Enter done (HOST): removed from {removedBots} bot controllers, {removedGroups} groups, cleared {clearedGoals} GoalEnemy refs");
            }

            // SAIN removal (runs AFTER vanilla so SAIN can clean up any remaining EnemyInfo refs)
            sainRemoved = RemoveFromSAIN(playerId);
            if (sainRemoved > 0 && !reSweep)
            {
                RevivalDebugLog.LogDebug($"[GhostMode] SAIN: removed from {sainRemoved} SAIN bot enemy controllers");
            }
        }

        //====================[ Warnings ]====================
        // A boss group warns anyone who is not its enemy, and a warning can mean shooting just over their head.
        // Ghosting takes the player off the enemy lists, which would make a downed player someone to warn.
        private static readonly HashSet<string> _warnSkipLogged = new();

        // Takes ghosted players off a boss group's warn targets, before the group warns them or sends bots to look.
        public static void RemoveGhostedWarnTargets(Il2CppSystem.Collections.Generic.List<BotGroupEnemyInfo> targets)
        {
            if (_ghostedPlayers.Count == 0 || targets == null) return;

            for (int i = targets.Count - 1; i >= 0; i--)
            {
                var player = targets[i]?.Player;
                if (!ShouldIgnore(player)) continue;

                targets.RemoveAt(i);
                if (_warnSkipLogged.Add(player.ProfileId))
                    Plugin.LogSource.LogInfo($"[GhostMode] Boss group held back from warning {player.Profile?.Nickname} ({player.ProfileId})");
            }
        }

        // Ends a warning this bot already had running on the player.
        private static void StopWarning(BotOwner bot, Player player)
        {
            try
            {
                var warn = bot?.WarnData?.WarnPlayerRequest;
                if (warn?.playerToWarn == null || warn.playerToWarn.ProfileId != player.ProfileId) return;

                var state = warn.StateWarnPlayer;
                bot.WarnData.StopWarn();
                bot.ShootData?.EndShoot();
                Plugin.LogSource.LogInfo($"[GhostMode] Cancelled warning from bot {bot.Profile?.Nickname} ({bot.Profile?.Info?.Settings?.Role}) on {player.Profile?.Nickname} ({player.ProfileId}), state {state}");
            }
            catch (Exception ex)
            {
                Plugin.LogSource.LogWarning($"[GhostMode] StopWarn error: {ex.Message}");
            }
        }

        // Drops each group's record of having warned the player. Its attack timer would otherwise keep running
        // while they are down, and the group could turn on them as soon as they are revived.
        private static void ForgetWarnings(Player player)
        {
            foreach (var g in FindAllBotGroups())
            {
                // PlayerDead only removes that record.
                g?.BotGroupWarnData?.PlayerDead(player);
            }
        }

        private static void LogReacquired(BotOwner bot, Player player, string held)
        {
            string botName = bot?.Profile?.Nickname ?? bot?.ProfileId ?? "?";
            Plugin.LogSource.LogWarning($"[GhostMode] Re-sweep: bot {botName} had ghosted {player.Profile?.Nickname} ({player.ProfileId}) back in {held}; removed");
        }

        // GhostModeSAINPatch silently patches nothing if SAIN's tryAddEnemy moved; logged once.
        private static bool _sainPatchLogged;

        private static void LogSainPatchStateOnce()
        {
            if (_sainPatchLogged) return;
            _sainPatchLogged = true;
            EnsureSAINReflection();
            if (!_sainAvailable) return;

            var type = AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(a => a.GetName().Name == "SAIN")?
                .GetType("SAIN.SAINComponent.Classes.EnemyClasses.EnemyListController");
            var method = type != null ? HarmonyLib.AccessTools.Method(type, "tryAddEnemy", new[] { typeof(IPlayer) }) : null;
            if (method == null)
                Plugin.LogSource.LogWarning("[GhostMode] SAIN is loaded but EnemyListController.tryAddEnemy(IPlayer) was not found: SAIN bots can re-add downed players (only the re-sweep removes them)");
            else
                Plugin.LogSource.LogInfo("[GhostMode] SAIN tryAddEnemy patch target found");
        }

        public static void EnterGhostModeById(string playerId)
        {
            try
            {
                var p = PlayerUtils.GetPlayerById(playerId);
                if (p != null)
                {
                    EnterGhostMode(p);
                }
                else
                {
                    _ghostedPlayers.Add(playerId);
                    RevivalDebugLog.LogDebug($"[GhostMode] EnterById: player object not found for {playerId}, flag set only");
                }
            }
            catch (Exception ex)
            {
                Plugin.LogSource.LogError($"[GhostMode] EnterById({playerId}) error: {ex.Message}");
            }
        }

        //====================[ Execution: Exit ]====================
        public static void ExitGhostMode(Player player)
        {
            if (player == null) return;
            
            string playerId = player.ProfileId;

            if (!_ghostedPlayers.Remove(playerId))
            {
                return;
            }

            _groupsToRestore.TryGetValue(playerId, out var restoreList);
            _groupsToRestore.Remove(playerId);
            _nextSweep.Remove(playerId);
            _warnSkipLogged.Remove(playerId);

            try
            {
                if (!IsHost)
                {
                    RevivalDebugLog.LogDebug($"[GhostMode] Exit for {playerId} - CLIENT, flag cleared only");
                    return;
                }

                int addedGroups = 0;
                if (restoreList == null) return;

                // GetPlayerById resolves via EverExisted, so this can be a player who already left the
                // world (extract/disconnect). Re-adding them hands bots an enemy that is still "alive" but
                // missing from GameWorld's alive map, which NREs in BotMemory.set_GoalEnemy.
                if (!Singleton<GameWorld>.Instantiated || Singleton<GameWorld>.Instance.GetAlivePlayerByProfileID(playerId) == null)
                {
                    RevivalDebugLog.LogDebug($"[GhostMode] Exit for {playerId} (HOST): player no longer in world, skipping enemy restore");
                    return;
                }

                foreach (var g in restoreList)
                {
                    if (g == null || g.Enemies.ContainsKey(player)) continue;

                    try
                    {
                        g.BotGroupHostility.AddEnemyAction(player, new BotGroupEnemyInfo(player, g));
                        if (g.Enemies.ContainsKey(player))
                        {
                            addedGroups++;
                        }
                    }
                    catch (Exception ex)
                    {
                        Plugin.LogSource.LogWarning($"[GhostMode] enemy restore error: {ex.Message}");
                    }
                }

                RevivalDebugLog.LogDebug($"[GhostMode] Exit for {playerId} (HOST): restored enemy status in {addedGroups} bot groups");
            }
            catch (Exception ex)
            {
                Plugin.LogSource.LogError($"[GhostMode] Exit error: {ex.Message}");
            }
        }

        public static void ExitGhostModeById(string playerId)
        {
            try
            {
                var p = PlayerUtils.GetPlayerById(playerId);
                if (p != null)
                {
                    ExitGhostMode(p);
                }
                else
                {
                    ClearGhostFlag(playerId);
                }
            }
            catch (Exception ex)
            {
                Plugin.LogSource.LogError($"[GhostMode] ExitById({playerId}) error: {ex.Message}");
            }
        }

        //====================[ Cleanup ]====================
        // Clears the ghosted flag WITHOUT re-adding to enemy lists (used when player is truly dying).
        public static void ClearGhostFlag(string playerId)
        {
            _ghostedPlayers.Remove(playerId);
            _groupsToRestore.Remove(playerId);
            _nextSweep.Remove(playerId);
            _warnSkipLogged.Remove(playerId);
        }

        //====================[ Bot Enumeration ]====================
        // Snapshot copy: removing enemies / recalculating goals can mutate the live bot set.
        private static List<BotOwner> FindAllBotOwners()
        {
            var list = new List<BotOwner>();
            try
            {
                var bots = Singleton<IBotGame>.Instantiated ? Singleton<IBotGame>.Instance.BotsController?.Bots : null;
                if (bots != null)
                {
                    foreach (var bo in bots.BotOwners)
                    {
                        if (bo != null) list.Add(bo);
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.LogSource.LogError($"[GhostMode] FindAllBotOwners error: {ex.Message}");
            }
            return list;
        }

        private static List<BotsGroup> FindAllBotGroups()
        {
            var set = new HashSet<BotsGroup>();
            foreach (var bo in FindAllBotOwners())
            {
                var g = bo.BotsGroup;
                if (g != null) set.Add(g);
            }
            return new List<BotsGroup>(set);
        }
    }
}
