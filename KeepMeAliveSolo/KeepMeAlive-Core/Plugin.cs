//====================[ Imports ]====================
using BepInEx;
using BepInEx.Unity.IL2CPP;
using BepInEx.Logging;
using Il2CppInterop.Runtime.Injection;
using EFT.HealthSystem;
using System;
using System.Reflection;
using UnityEngine;

namespace KeepMeAlive
{
    //====================[ Plugin ]====================
    // Soft dependency so SAIN (if installed) is already in IL2CPPChainloader.Instance.Plugins when Load runs.
    [BepInDependency("me.sol.sain", BepInDependency.DependencyFlags.SoftDependency)]
    // Same for TraumaCore: DeathMode needs to know it is loaded (it never lets a shot take the head below 1 HP).
    [BepInDependency(Plugin.TraumaCoreGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInPlugin(Plugin.PluginGuid, "KeepMeAlive", "1.2.1")]
    public class Plugin : BasePlugin
    {
        //====================[ Identity ]====================
        public const string PluginGuid = "com.keepmealive.solo";

        //====================[ Shared State ]====================
        public static ManualLogSource LogSource;
        public static MonoBehaviour StaticCoroutineRunner;

        public static bool SAINInstalled { get; private set; }

        public const string TraumaCoreGuid = "com.hysocs.traumacore";
        public static bool TraumaCoreInstalled { get; private set; }

        //====================[ Unity Lifecycle ]====================
        public override void Load()
        {
            SAINInstalled = IL2CPPChainloader.Instance.Plugins.ContainsKey("me.sol.sain");
            TraumaCoreInstalled = IL2CPPChainloader.Instance.Plugins.ContainsKey(TraumaCoreGuid);

            LogSource = Log;
            ClassInjector.RegisterTypeInIl2Cpp<DownedPose>();
            ClassInjector.RegisterTypeInIl2Cpp<HudDriver>();
            StaticCoroutineRunner = AddComponent<CoroutineRunner>();

            LogAssemblyInfo();
            LogSource.LogInfo("KeepMeAlive plugin loaded!");

            KeepMeAliveSettings.Init(Config);
            SyncedServerConfigStore.Load();

            EnableCorePatches();
            EnableGhostModePatches();

        }

        //====================[ Patch Registration ]====================
        private static void EnableCorePatches()
        {
            new RevivalTickPatch().Enable();
            new DeathPatch().Enable();
            new DownedVitalsApplyDamagePatch().Enable();
            new RagdollDeathHandoffPatch().Enable();
            new GameWorldOnGameStartedPatch().Enable();
            new RaidLocalStopSafetyPatch().Enable();
            new GameWorldDisposeSafetyPatch().Enable();
            new DownedWeaponProceedBlockPatch().Enable();
            new DownedTryProceedBlockPatch().Enable();
            new DownedInventoryScreenBlockPatch().Enable();
            new DownedApplyItemBlockPatch().Enable();
            new DownedQuickSlotSelectorBlockPatch().Enable();
            new SilentInventoryCommandBlockPatch().Enable();
            new TinnitusCapPatch().Enable();
            new DownedBreathPatch().Enable();
            new DownedVoiceTracePatch().Enable();
            new DownedDeathLinePatch().Enable();
            new DownedBloodApplyVignettePatch().Enable();
            new DownedBloodRenderPatch().Enable();
            new DownedVignetteFlickerPatch().Enable();
            new DownedBlendPatch().Enable();
        }

        private static void EnableGhostModePatches()
        {
            new GhostModeGroupPatch().Enable();
            new GhostModeMemoryPatch().Enable();
            new GhostModeWarnPatch().Enable();
            LogSource.LogInfo("GhostMode patches enabled (BotGroupHostility.AddEnemyAction + BotMemory.AddEnemyInfo + boss warnings).");

            if (SAINInstalled)
            {
                new GhostModeSAINPatch().Enable();
                LogSource.LogInfo("GhostMode SAIN patch enabled (EnemyListController.tryAddEnemy).");
            }
        }

        //====================[ Diagnostics ]====================
        private static void LogAssemblyInfo()
        {
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                LogSource.LogInfo($"Revival assembly: {asm.GetName().Name} v{asm.GetName().Version}");
            }
            catch (Exception ex)
            {
                LogSource.LogWarning($"Could not retrieve assembly info: {ex.Message}");
            }
        }

    }

    internal sealed class CoroutineRunner(IntPtr pointer) : MonoBehaviour(pointer);
}
