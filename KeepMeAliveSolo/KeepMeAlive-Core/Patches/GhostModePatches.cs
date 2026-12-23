//====================[ Imports ]====================
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using EFT;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace KeepMeAlive.Patches
{
    //====================[ GhostModeGroupPatch ]====================
    internal class GhostModeGroupPatch : ModulePatch
    {
        //====================[ Patching ]====================
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(BotGroupHostility), nameof(BotGroupHostility.AddEnemyAction));

        [PatchPrefix]
        private static bool Prefix(IPlayer __0) => !GhostMode.ShouldIgnore(__0);
    }

    //====================[ GhostModeMemoryPatch ]====================
    internal class GhostModeMemoryPatch : ModulePatch
    {
        //====================[ Patching ]====================
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(BotMemory), nameof(BotMemory.AddEnemyInfo), new[] { typeof(IPlayer), typeof(BotGroupEnemyInfo), typeof(bool) });

        [PatchPrefix]
        private static bool Prefix(IPlayer __0) => !GhostMode.ShouldIgnore(__0);
    }

    //====================[ GhostModeWarnPatch ]====================
    internal class GhostModeWarnPatch : ModulePatch
    {
        //====================[ Patching ]====================
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(BotGroupWarnData), nameof(BotGroupWarnData.UpdateWarnTargets));

        [PatchPostfix]
        private static void Postfix(Il2CppSystem.Collections.Generic.List<BotGroupEnemyInfo> __result) => GhostMode.RemoveGhostedWarnTargets(__result);
    }

    //====================[ GhostModeSAINPatch ]====================
    internal class GhostModeSAINPatch : ModulePatch
    {
        //====================[ Patching ]====================
        protected override MethodBase GetTargetMethod()
        {
            var type = AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(a => a.GetName().Name == "SAIN")?
                .GetType("SAIN.SAINComponent.Classes.EnemyClasses.EnemyListController");

            return type != null ? AccessTools.Method(type, "tryAddEnemy", new[] { typeof(IPlayer) }) : null;
        }

        [PatchPrefix]
        private static bool Prefix(IPlayer enemyPlayer, ref object __result)
        {
            if (!GhostMode.ShouldIgnore(enemyPlayer)) return true;
            __result = null;
            return false;
        }
    }
}
