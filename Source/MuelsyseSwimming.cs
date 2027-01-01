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

    [HarmonyPatch]
    internal static class Patch_MuelsyseSwimmingBackHair
    {
        private static System.Reflection.MethodBase TargetMethod() =>
            AccessTools.DeclaredMethod(AccessTools.TypeByName("AlienRace.AlienPawnRenderNodeWorker_BodyAddon"),
                "CanDrawNow", new[] { typeof(PawnRenderNode), typeof(PawnDrawParms) });

        private static void Postfix(PawnRenderNode node, in PawnDrawParms parms, ref bool __result)
        {
            if (!__result || !parms.swimming || parms.Portrait || parms.Cache || parms.Statue)
                return;

            if ((parms.flipHead ? parms.facing.Opposite : parms.facing) == Rot4.South &&
                node.Props.debugLabel == "BackHair" && MuelsyseIdentity.IsMuelsyse(parms.pawn))
                __result = false;
        }
    }
}
