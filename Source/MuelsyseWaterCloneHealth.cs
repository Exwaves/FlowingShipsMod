using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Muelsyse
{
    internal static class MuelsyseWaterCloneHealth
    {
        private static readonly HashSet<HediffDef> Diseases = BuildDiseases();

        private static HashSet<HediffDef> BuildDiseases()
        {
            var diseases = new HashSet<HediffDef>();
            foreach (IncidentDef incident in DefDatabase<IncidentDef>.AllDefsListForReading)
                if (incident.diseaseIncident != null)
                    diseases.Add(incident.diseaseIncident);

            foreach (HediffDef def in DefDatabase<HediffDef>.AllDefsListForReading)
            {
                if (def.isInfection || (def.isBad && (def.chronic || def.PossibleToDevelopImmunityNaturally())) ||
                    def.defName is "Scaria" or "LungRot" or "LungRotExposure" or "HeartAttack" or "Cirrhosis" or "FoodPoisoning")
                    diseases.Add(def);
            }
            diseases.RemoveWhere(def => def.countsAsAddedPartOrImplant ||
                typeof(Hediff_Injury).IsAssignableFrom(def.hediffClass) ||
                typeof(Hediff_MissingPart).IsAssignableFrom(def.hediffClass) ||
                typeof(Hediff_AddedPart).IsAssignableFrom(def.hediffClass));
            return diseases;
        }

        internal static bool Blocks(Pawn pawn, HediffDef def) =>
            MuelsyseWaterClone.IsWaterClone(pawn) && def != null && Diseases.Contains(def);

        internal static void RemoveExistingDiseases(Pawn clone)
        {
            if (!MuelsyseWaterClone.IsWaterClone(clone) || clone.health?.hediffSet == null)
                return;

            List<Hediff> hediffs = clone.health.hediffSet.hediffs;
            foreach (Hediff disease in hediffs.Where(h => Diseases.Contains(h.def)).ToArray())
                if (hediffs.Contains(disease))
                    clone.health.RemoveHediff(disease);
        }
    }

    [HarmonyPatch]
    internal static class Patch_MuelsyseDiseaseCandidates
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.DeclaredMethod(typeof(IncidentWorker_DiseaseAnimal), "PotentialVictimCandidates");
            yield return AccessTools.DeclaredMethod(typeof(IncidentWorker_DiseaseHuman), "PotentialVictimCandidates");
        }

        private static void Postfix(ref IEnumerable<Pawn> __result) =>
            __result = __result.Where(pawn => !MuelsyseWaterClone.IsWaterClone(pawn));
    }

    [HarmonyPatch(typeof(HediffGiverUtility), nameof(HediffGiverUtility.TryApply))]
    internal static class Patch_MuelsyseDiseaseGiver
    {
        private static bool Prefix(Pawn pawn, HediffDef hediff, ref bool __result)
        {
            if (!MuelsyseWaterCloneHealth.Blocks(pawn, hediff))
                return true;

            __result = false;
            return false;
        }
    }

    [HarmonyPatch]
    internal static class Patch_MuelsyseDirectDisease
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.DeclaredMethod(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.AddHediff),
                new[] { typeof(Hediff), typeof(BodyPartRecord), typeof(DamageInfo?), typeof(DamageWorker.DamageResult) });
            yield return AccessTools.DeclaredMethod(typeof(HediffSet), nameof(HediffSet.AddDirect));
        }

        private static bool Prefix(Pawn ___pawn, Hediff hediff) =>
            !MuelsyseWaterCloneHealth.Blocks(___pawn, hediff?.def);
    }
}
