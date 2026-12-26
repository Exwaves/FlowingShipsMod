using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Muelsyse
{

    public static class MuelsyseSterility
    {

        internal static bool Applies(StatDef stat, StatRequest req)
        {
            return stat == StatDefOf.Fertility && MuelsyseIdentity.IsMuelsyse(req.Thing as Pawn ?? req.Pawn);
        }
    }

    [HarmonyPatch(typeof(StatWorker), nameof(StatWorker.GetValueUnfinalized))]
    public static class Patch_StatWorker_GetValueUnfinalized_Fertility
    {
        [HarmonyPostfix]
        public static void Postfix(StatDef ___stat, StatRequest req, ref float __result)
        {
            if (MuelsyseSterility.Applies(___stat, req))
            {
                __result = 0f;
            }
        }
    }

    [HarmonyPatch(typeof(StatWorker), nameof(StatWorker.FinalizeValue))]
    public static class Patch_StatWorker_FinalizeValue_Fertility
    {
        [HarmonyPostfix]
        public static void Postfix(StatDef ___stat, StatRequest req, ref float val)
        {
            if (MuelsyseSterility.Applies(___stat, req))
            {
                val = 0f;
            }
        }
    }

    [HarmonyPatch(typeof(StatWorker), nameof(StatWorker.ShouldShowFor))]
    public static class Patch_StatWorker_ShouldShowFor_Fertility
    {
        [HarmonyPostfix]
        public static void Postfix(StatDef ___stat, StatRequest req, ref bool __result)
        {
            if (__result && MuelsyseSterility.Applies(___stat, req))
            {
                __result = false;
            }
        }
    }

    public static class MuelsyseHediffCleanup
    {
        public static void StripSterilized(Pawn pawn)
        {
            if (pawn == null || pawn.health == null || pawn.health.hediffSet == null)
            {
                return;
            }
            List<Hediff> found = null;
            foreach (Hediff hediff in pawn.health.hediffSet.hediffs)
            {
                if (hediff.def == HediffDefOf.Sterilized)
                {
                    (found ??= new List<Hediff>()).Add(hediff);
                }
            }
            if (found == null)
            {
                return;
            }
            foreach (Hediff hediff in found)
            {
                pawn.health.RemoveHediff(hediff);
            }
        }
    }
}
