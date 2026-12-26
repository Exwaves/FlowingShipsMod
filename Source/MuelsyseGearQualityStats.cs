using HarmonyLib;
using RimWorld;
using Verse;

namespace Muelsyse
{

    [HarmonyPatch(typeof(StatPart_Quality))]
    internal static class Patch_SignatureGear_QualityStats
    {
        private static bool UsesQuality(StatDef stat, ThingDef item)
        {
            bool marketValue = stat == StatDefOf.MarketValue || stat == StatDefOf.MarketValueIgnoreHp;
            if (marketValue && (MuelsyseGear.IsSignatureOutfit(item) || MuelsyseEcoStaff.TierOf(item) != 0))
                return false;

            if (stat == StatDefOf.ArmorRating_Sharp || stat == StatDefOf.ArmorRating_Blunt ||
                stat == StatDefOf.ArmorRating_Heat || stat == StatDefOf.Insulation_Cold || stat == StatDefOf.Insulation_Heat)
                return !MuelsyseGear.IsSignatureOutfit(item);

            if (stat == StatDefOf.AccuracyTouch || stat == StatDefOf.AccuracyShort ||
                stat == StatDefOf.AccuracyMedium || stat == StatDefOf.AccuracyLong ||
                stat == StatDefOf.RangedWeapon_DamageMultiplier)
                return MuelsyseEcoStaff.TierOf(item) == 0;

            return true;
        }

        [HarmonyPrefix]
        [HarmonyPatch(nameof(StatPart_Quality.TransformValue))]
        private static bool TransformValue(StatPart_Quality __instance, StatRequest req) =>
            UsesQuality(__instance.parentStat, req.Def as ThingDef);

        [HarmonyPrefix]
        [HarmonyPatch(nameof(StatPart_Quality.ExplanationPart))]
        private static bool ExplanationPart(StatPart_Quality __instance, StatRequest req, ref string __result)
        {
            if (UsesQuality(__instance.parentStat, req.Def as ThingDef))
                return true;
            __result = null;
            return false;
        }
    }

    [HarmonyPatch(typeof(StatWorker), nameof(StatWorker.ShouldShowFor))]
    internal static class Patch_SignatureGear_MarketValueDisplay
    {
        private static void Postfix(StatDef ___stat, StatRequest req, ref bool __result)
        {

            if (!__result && ___stat == StatDefOf.MarketValue &&
                req.Def is ThingDef item && (MuelsyseGear.IsSignatureOutfit(item) || MuelsyseEcoStaff.TierOf(item) > 0))
                __result = true;
        }
    }
}
