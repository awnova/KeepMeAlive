//====================[ Imports ]====================
using System;
using System.Reflection;
using Comfort.Common;
using EFT;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace KeepMeAlive.Patches
{
    internal class TinnitusCapPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.Method(typeof(Audio.Effects.HearingEffect), nameof(Audio.Effects.HearingEffect.Enable), new[] { typeof(float) });

        [PatchPrefix]
        private static bool Prefix(Audio.Effects.HearingEffect __instance)
        {
            var ring = __instance?.TryCast<Audio.Effects.TinnitusHearingEffect>();
            return ring == null || !TinnitusScope.TryConsume() || TinnitusRing.Start(ring);
        }
    }

    internal static class TinnitusRing
    {
        private static Audio.Effects.TinnitusHearingEffect _active;

        internal static bool Start(Audio.Effects.TinnitusHearingEffect effect)
        {
            if (!KeepMeAliveSettings.ENABLE_TINNITUS_EFFECT.Value) return false;
            effect.SetDuration(15f);
            _active = effect;
            return true;
        }

        public static void Stop()
        {
            if (_active == null) return;
            var effect = _active;
            _active = null;
            if (MonoBehaviourSingleton<BetterAudio>.Instantiated)
                MonoBehaviourSingleton<BetterAudio>.Instance.HearingEffectsController?.Remove(effect);
        }
    }

    //====================[ DownedBreathPatch ]====================
    // Player.UpdateBreathStatus starts the vanilla breath loop (OnBreath, replayed each time the speaker frees up).
    // While bleeding out the breathing is DownedVoiceController's, so the loop is held off; once a revive starts
    // it is the game's again.
    internal class DownedBreathPatch : ModulePatch
    {
        //====================[ Patching ]====================
        protected override MethodBase GetTargetMethod() =>
            AccessTools.Method(typeof(Player), nameof(Player.UpdateBreathStatus));

        [PatchPrefix]
        private static bool Prefix(Player __instance) => !DownedVoiceController.OwnsBreath(__instance);
    }

    //====================[ DownedVoiceTracePatch ]====================
    // Every phrase played on a player goes through PlaySpeechFromTime. For a downed
    // player the debug log gets what it ended up sounding like (DownedVoiceController.TraceSpeech).
    internal class DownedVoiceTracePatch : ModulePatch
    {
        //====================[ Patching ]====================
        protected override MethodBase GetTargetMethod() =>
            AccessTools.Method(typeof(Player), nameof(Player.PlaySpeechFromTime));

        [PatchPostfix]
        private static void Postfix(Player __instance, TaggedClip clip) =>
            DownedVoiceController.TraceSpeech(__instance, clip);
    }

    //====================[ DownedDeathLinePatch ]====================
    // Player.ShouldVocalizeDeath decides, in Player.OnDead, whether the body picks a death line of its own. A
    // downed player's death line is the owner's (DownedVoiceController.DeathVoicedByOwner).
    internal class DownedDeathLinePatch : ModulePatch
    {
        //====================[ Patching ]====================
        protected override MethodBase GetTargetMethod() =>
            AccessTools.Method(typeof(Player), nameof(Player.ShouldVocalizeDeath));

        [PatchPrefix]
        internal static bool Prefix(Player __instance, ref bool __result)
        {
            if (!DownedVoiceController.DeathVoicedByOwner(__instance, out bool vocalize)) return true;
            __result = vocalize;
            return false;
        }
    }
}
