using System;
using System.Reflection;
using EFT.HealthSystem;
using EFT.InventoryLogic;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace KeepMeAlive.Patches
{
    internal class TeamHealDoMedEffectPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.Method(typeof(ActiveHealthController), nameof(ActiveHealthController.DoMedEffect));

        [PatchPrefix]
        private static void Prefix(ActiveHealthController __instance, Item item, out Action __state)
        {
            TeamHealPatient.BeginMedEffect(__instance.Player, item);
            __state = null;
            if (item == null || !TeamHealPatient.IsApplyingTeamHeal) return;

            // IL2CPP inlines HealthEffectsComponent.UseTime into DoMedEffect. Scale the
            // template value for this synchronous call and restore it in the finalizer.
            if (item.Template.TryCast<MedsTemplate>() is { } meds)
            {
                float original = meds.UseTime;
                __state = () => meds.UseTime = original;
                meds.UseTime = TeamHealPatient.Scale(original);
            }
            else if (item.Template.TryCast<FoodDrinkTemplate>() is { } food)
            {
                int original = food.UseTime;
                __state = () => food.UseTime = original;
                food.UseTime = Mathf.CeilToInt(TeamHealPatient.Scale(original));
            }
        }

        [PatchPostfix]
        private static void Postfix(IHealthEffect __result) => TeamHealPatient.OnMedEffect(__result);

        [PatchFinalizer]
        private static void Finalizer(Action __state)
        {
            try
            {
                __state?.Invoke();
            }
            finally
            {
                TeamHealPatient.EndMedEffect();
            }
        }
    }
}
