//====================[ Imports ]====================
using BepInEx;
using BepInEx.Unity.IL2CPP;
using BepInEx.Logging;
using Il2CppInterop.Runtime.Injection;
using System.Collections.Generic;
using HarmonyLib;
using EFT.HealthSystem;
using System;
using System.Reflection;
using UnityEngine;

namespace KeepMeAlive
{
    //====================[ Plugin ]====================
    [BepInDependency("com.fika.core", "3.0.0")]
    [BepInDependency("com.fika.headless", BepInDependency.DependencyFlags.SoftDependency)]
    // Soft dependency so SAIN (if installed) is already in IL2CPPChainloader.Instance.Plugins when Load runs.
    [BepInDependency("me.sol.sain", BepInDependency.DependencyFlags.SoftDependency)]
    // Same for TraumaCore: DeathMode needs to know it is loaded (it never lets a shot take the head below 1 HP).
    [BepInDependency(Plugin.TraumaCoreGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInPlugin(Plugin.PluginGuid, "KeepMeAlive", "1.2.1")]
    public class Plugin : BasePlugin
    {
        //====================[ Identity ]====================
        public const string PluginGuid = "com.keepmealive.fika";

        //====================[ Shared State ]====================
        public static ManualLogSource LogSource;
        public static MonoBehaviour StaticCoroutineRunner;

        // Pass-through to FikaBridge's headless flag.
        public static bool IAmDedicatedClient => FikaBridge.IsHeadless();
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
            ClassInjector.RegisterTypeInIl2Cpp<LocalBodyCamera>();
            ClassInjector.RegisterTypeInIl2Cpp<BodyInteractable>();
            ClassInjector.RegisterTypeInIl2Cpp<BodyInteractable.BodyInteractableProxy>();
            ClassInjector.RegisterTypeInIl2Cpp<DownedSpectateCam>();
            ClassInjector.RegisterTypeInIl2Cpp<FikaOverlayController>();
            ClassInjector.RegisterTypeInIl2Cpp<WheelSegmentGraphic>();
            ClassInjector.RegisterTypeInIl2Cpp<WheelPointerGraphic>();
            ClassInjector.RegisterTypeInIl2Cpp<CrouchHoldState>();
            StaticCoroutineRunner = AddComponent<CoroutineRunner>();

            LogAssemblyInfo();
            LogSource.LogInfo("KeepMeAlive plugin loaded!");

            KeepMeAliveSettings.Init(Config);
            SyncedServerConfigStore.Load();

            EnableCorePatches();
            EnableGhostModePatches();
            FikaRaidLifecycle.Init();
        }


        //====================[ Patch Registration ]====================
        private static void EnableCorePatches()
        {
            new RevivalTickPatch().Enable();
            new DeathPatch().Enable();
            new DownedVitalsApplyDamagePatch().Enable();
            new RagdollDeathHandoffPatch().Enable();
            new PlayerPosePatch().Enable();
            new ObservedPlayerPosePatch().Enable();
            new DragPickupMovePatch().Enable();
            new DragPickupCommandPatch().Enable();
            new DragLeftHandCommandPatch().Enable();
            new RaidExtractSafetyPatch().Enable();
            new RaidCoopStopSafetyPatch().Enable();
            new DownedFikaWeaponProceedBlockPatch().Enable();
            new DownedTryProceedBlockPatch().Enable();
            new ObservedDownedRestoreSkipPatch().Enable();
            new AvailableActionsPatch().Enable();
            new BodyProxyFindInteractablePatch().Enable();
            new DownedInventoryScreenBlockPatch().Enable();
            new DownedApplyItemBlockPatch().Enable();
            new DownedQuickSlotSelectorBlockPatch().Enable();
            new SpecialSlotDefibPatch().Enable();
            new DefibDescriptionPatch().Enable();
            new FikaOverlayPatch().Enable();
            new FikaHealthBarUpdateHealthPatch().Enable();
            new DownedPlayerLootPatch().Enable();
            new DownedLootGuardPatch().Enable();
            new DownedLootInventoryKeyPatch().Enable();
            new TeamHealDoMedEffectPatch().Enable();
            new SilentInventoryCommandBlockPatch().Enable();
            new DraggerReviveInputPatch().Enable();
            new TeamHealWheelCommandPatch().Enable();
            new TeamHealWheelLookPatch().Enable();
            new TinnitusCapPatch().Enable();
            new DownedBreathPatch().Enable();
            new LocalOnlyPhrasePatch().Enable();
            new DownedVoiceTracePatch().Enable();
            new ObservedHitLinePatch().Enable();
            new ObservedDamageHitLinePatch().Enable();
            new DownedDeathLinePatch().Enable();
            new ObservedDownedDeathLinePatch().Enable();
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
