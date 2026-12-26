using HarmonyLib;
using RimWorld;
using Verse;

namespace Muelsyse
{

    public static class MuelsyseGenes
    {

        private static readonly string[] GeneDefNames =
        {
            "Ageless",
            "Delicate",
            "AptitudeRemarkable_Plants",
            "AptitudeStrong_Intellectual",
            "AptitudeStrong_Social",
            "AptitudePoor_Melee",
            "AptitudeTerrible_Mining",
            "MeleeDamage_Weak",
            "Muelsyse_HydroSymbiosis"
        };

        public static void Apply(Pawn pawn)
        {
            if (pawn == null || pawn.genes == null)
            {
                return;
            }

            foreach (string defName in GeneDefNames)
            {
                GeneDef def = DefDatabase<GeneDef>.GetNamedSilentFail(defName);
                if (def == null)
                {
                    Log.Warning("[Muelsyse] missing GeneDef: " + defName);
                    continue;
                }

                if (pawn.genes.GetGene(def) != null)
                {
                    continue;
                }

                pawn.genes.AddGene(def, xenogene: false);
            }
        }
    }

    [HarmonyPatch(typeof(Pawn_GeneTracker))]
    internal static class Patch_MuelsyseSpeciesLabel
    {
        [HarmonyPostfix]
        [HarmonyPatch(nameof(Pawn_GeneTracker.XenotypeLabel), MethodType.Getter)]
        private static void Label(Pawn_GeneTracker __instance, ref string __result)
        {
            if (MuelsyseIdentity.IsMuelsyse(__instance.pawn))
                __result = __instance.pawn.def.label;
        }

        [HarmonyPostfix]
        [HarmonyPatch(nameof(Pawn_GeneTracker.XenotypeDescShort), MethodType.Getter)]
        private static void Description(Pawn_GeneTracker __instance, ref string __result)
        {
            if (MuelsyseIdentity.IsMuelsyse(__instance.pawn))
                __result = "Muelsyse_ElfDescription".Translate();
        }
    }
}
