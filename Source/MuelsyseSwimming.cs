using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Muelsyse
{
    [HarmonyPatch(typeof(JoyGiver), nameof(JoyGiver.GetChance))]
    internal static class Patch_MuelsyseSwimming
    {
        private const float FullWaterWeight = 12f;
        private const float LowWaterWeight = 40f;

        private static void Postfix(JoyGiver __instance, Pawn pawn, ref float __result)
        {

            if (__instance.def?.defName != "GoSwimming" || !MuelsyseIdentity.IsMuelsyse(pawn))
                return;

            if (pawn.genes?.GetFirstGeneOfType<Gene_Hydro>() is { Active: true } hydro)
                __result *= Mathf.Lerp(LowWaterWeight, FullWaterWeight, hydro.ValuePercent);
        }
    }
}
