//====================[ Imports ]====================
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using System.Collections.Generic;
using HarmonyLib;
using EFT.HealthSystem;
using System;
using System.Reflection;
using UnityEngine;

namespace KeepMeAlive
{
    //====================[ Plugin ]====================
    [BepInDependency("com.fika.core")]
    [BepInDependency("com.fika.headless", BepInDependency.DependencyFlags.SoftDependency)]
    // Soft dependency so SAIN (if installed) is already in Chainloader.PluginInfos when Awake runs.
    [BepInDependency("me.sol.sain", BepInDependency.DependencyFlags.SoftDependency)]
    // Same for TraumaCore: DeathMode needs to know it is loaded (it never lets a shot take the head below 1 HP).
    [BepInDependency(Plugin.TraumaCoreGuid, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInPlugin(Plugin.PluginGuid, "KeepMeAlive", "1.2.1")]
    public class Plugin : BaseUnityPlugin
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
        private void Awake()
        {
            SAINInstalled = Chainloader.PluginInfos.ContainsKey("me.sol.sain");
            TraumaCoreInstalled = Chainloader.PluginInfos.ContainsKey(TraumaCoreGuid);

            LogSource = Logger;
            StaticCoroutineRunner = this;

            LogAssemblyInfo();
            LogSource.LogInfo("KeepMeAlive plugin loaded!");

            KeepMeAliveSettings.Init(Config);
            SyncedServerConfigStore.Load();

            // Register ReviveCooldown effect types into EFT's reflection-based type registries.
            // Must run before any health controllers are instantiated.
            RegisterReviveCooldownEffectTypes();

            EnableCorePatches();
            EnableGhostModePatches();
        }

        private void OnEnable() => FikaRaidLifecycle.Init();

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
            new TeamHealUseTimePatch().Enable();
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
        }

        private static void EnableGhostModePatches()
        {
            new GhostModeGroupPatch().Enable();
            new GhostModeMemoryPatch().Enable();
            new GhostModeWarnPatch().Enable();
            LogSource.LogInfo("GhostMode patches enabled (BotsGroup.AddEnemy + BotMemory.AddEnemy + boss warnings).");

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

        //====================[ ReviveCooldown Type Registration ]====================
        // Registers ReviveCooldown effect types into EFT's three reflection-based registries
        // so the effect can be serialized/deserialized over Fika's health sync network.
        private static void RegisterReviveCooldownEffectTypes()
        {
            try
            {
                LogSource.LogInfo("[Plugin] Registering ReviveCooldown effect types...");
                RegisterEffectSenderType(typeof(ReviveCooldownEffect));
                RegisterEffectReceiverType(senderType: typeof(ReviveCooldownEffect), receiverType: typeof(ReviveCooldownNetworkEffect));
                // A placeholder: raid start sets the player-facing name (PostReviveEffects.RefreshCooldownEffectName),
                // since the game's language is not loaded yet.
                HealthHelper._effectNames[typeof(IReviveCooldown)] = "ReviveCooldown";

                // Verify
                var dict0 = (Dictionary<string, byte>)AccessTools.Field(typeof(HealthHelper.EffectTypeCode), "_typeToByte").GetValue(null);
                var closedType = typeof(HealthHelper.EffectActivator<>).MakeGenericType(typeof(NetworkHealthController));
                var recvDict = (Dictionary<string, Func<object>>)AccessTools.Field(closedType, "_constructors").GetValue(null);
                LogSource.LogInfo(
                    $"[Plugin] ReviveCooldown registered - sender: {dict0.ContainsKey(nameof(ReviveCooldownEffect))}, " +
                    $"receiver: {recvDict.ContainsKey(nameof(ReviveCooldownEffect))}, " +
                    $"interface: {HealthHelper._effectNames.ContainsKey(typeof(IReviveCooldown))}");
            }
            catch (Exception ex)
            {
                LogSource.LogError($"[Plugin] ReviveCooldown type registration failed: {ex}");
            }
        }

        // The effect byte travels over Fika's health sync, so every peer must map it to the same
        // effect. A fixed reserved byte (instead of "highest + 1") keeps that mapping identical
        // regardless of which other mods register effects or in what order they load.
        private const byte ReservedEffectByte = 230;

        // HealthHelper.EffectTypeCode: Don't modify _effectTypes (it contains only nested types from ActiveHealthController).
        // Only add to the dictionaries - receiver side has explicit factories via RegisterEffectReceiverType.
        private static void RegisterEffectSenderType(Type effectType)
        {
            var typeCode = typeof(HealthHelper.EffectTypeCode);
            var typeToByte = (Dictionary<string, byte>)AccessTools.Field(typeCode, "_typeToByte").GetValue(null);
            var byteToType = (Dictionary<byte, string>)AccessTools.Field(typeCode, "_byteToType").GetValue(null);

            if (typeToByte.ContainsKey(effectType.Name))
                return;

            // Deterministic fallback: walk down from the reserved byte to the first free slot,
            // staying above EFT's native bytes (0 .. _effectTypes.Length - 1).
            int nativeCount = HealthHelper.EffectTypeCode._effectTypes.Length;
            int index = ReservedEffectByte;
            while (index >= nativeCount && byteToType.ContainsKey((byte)index)) index--;
            if (index < nativeCount)
            {
                LogSource.LogError($"[Plugin] No free effect byte for {effectType.Name}; cooldown icon will not sync to teammates.");
                return;
            }

            if (index != ReservedEffectByte)
                LogSource.LogWarning($"[Plugin] Effect byte {ReservedEffectByte} is taken by '{byteToType[ReservedEffectByte]}'; using {index}. All players must run the same mod set.");

            typeToByte[effectType.Name] = (byte)index;
            byteToType[(byte)index] = effectType.Name;
        }

        // HealthHelper.EffectActivator<NetworkHealthController>._constructors: name -> factory.
        // Key must be the SENDER type's name because HealthHelper.EffectTypeCode resolves byte->senderName,
        // then HealthHelper.EffectActivator looks up that name to instantiate the receiver.
        private static void RegisterEffectReceiverType(Type senderType, Type receiverType)
        {
            var closedType = typeof(HealthHelper.EffectActivator<>).MakeGenericType(typeof(NetworkHealthController));
            var dict0 = (Dictionary<string, Func<object>>)AccessTools.Field(closedType, "_constructors").GetValue(null);
            dict0[senderType.Name] = () => Activator.CreateInstance(receiverType);
        }
    }
}
