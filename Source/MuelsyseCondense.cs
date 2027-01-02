using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace Muelsyse
{
    public sealed class Ability_MuelsyseCondense : Ability
    {
        public Ability_MuelsyseCondense(Pawn pawn) : base(pawn) { }
        public Ability_MuelsyseCondense(Pawn pawn, AbilityDef def) : base(pawn, def) { }

        public override bool GizmoDisabled(out string reason)
        {
            if (base.GizmoDisabled(out reason)) return true;
            if (!WaterWork.CanAct(pawn))
                reason = "Muelsyse_DewUnavailable".Translate();
            else if (pawn.Drafted)
                reason = "Muelsyse_DewDrafted".Translate();
            else if (pawn.CurJobDef == def.jobDef)
                reason = "Muelsyse_DewBusy".Translate();
            else if (!WaterWork.Safe(pawn))
                reason = "Muelsyse_DewDanger".Translate();
            else if (WaterWork.NeedsBreak(pawn))
                reason = "Muelsyse_DewNeeds".Translate();
            else if (pawn.genes.GetFirstGeneOfType<Gene_Hydro>().Value >= Gene_Hydro.InitialMax)
                reason = "Muelsyse_SwimFull".Translate();
            else return false;
            return true;
        }

        public override void QueueCastingJob(LocalTargetInfo target, LocalTargetInfo destination)
        {
            if (GizmoDisabled(out _)) return;
            var hydro = pawn.genes.GetFirstGeneOfType<Gene_Hydro>();
            Job job = WaterWork.Order(this, pawn.Position);
            if (hydro.AutoTarget > 0 && hydro.AutoTarget <= hydro.Value)
                job.count = hydro.AutoTarget;
            pawn.jobs.TryTakeOrderedJob(job, JobTag.Misc);
        }
    }

    internal static class WaterWork
    {
        private const int SearchRadius = 24;
        internal static bool CanAct(Pawn pawn) =>
            pawn.Spawned && !pawn.Dead && !pawn.Downed && !pawn.InMentalState &&
            MuelsyseIdentity.IsMuelsyse(pawn) && pawn.genes?.GetFirstGeneOfType<Gene_Hydro>() is { CanOffset: true } &&
            pawn.health.capacities.CapableOf(PawnCapacityDefOf.Moving);

        internal static bool Condensing(Pawn p) =>
            p.CurJobDef == MuelsyseSwimDefOf.Muelsyse_Condense.jobDef && p.Spawned && !p.Drafted &&
            !p.Downed && !p.InMentalState && p.CurJob.targetA.Cell == p.Position;

        internal static bool NeedsBreak(Pawn p) => PawnUtility.WillSoonHaveBasicNeed(p, 0f);

        internal static bool Safe(Pawn p) =>
            !p.mindState.anyCloseHostilesRecently && !p.IsBurning() && !p.Position.IsForbidden(p) &&
            !PawnUtility.KnownDangerAt(p.Position, p.Map, p) &&
            !p.health.hediffSet.HasTemperatureInjury(TemperatureInjuryStage.Serious) &&
            p.Position.GetDangerFor(p, p.Map) != Danger.Deadly;

        internal static float Goal(Job job, Gene_Hydro hydro)
        {
            if (job == null) return hydro.Max;
            if (job.def == MuelsyseSwimDefOf.Muelsyse_Swim.jobDef)
                return job.playerForced ? hydro.Max : hydro.AutoTarget;
            if (job.def != MuelsyseSwimDefOf.Muelsyse_Condense.jobDef) return hydro.Max;
            if (job.playerForced && (job.count == hydro.AutoTarget || hydro.AutoTarget == 0)) return hydro.Max;
            return hydro.AutoTarget;
        }

        internal static Job Order(Ability ability, IntVec3 cell)
        {
            Job job = JobMaker.MakeJob(ability.def.jobDef, cell);
            job.ability = ability;
            job.verbToUse = ability.verb;
            job.locomotionUrgency = LocomotionUrgency.Jog;
            return job;
        }

        internal static bool MayAuto(Pawn pawn) =>
            pawn.IsColonistPlayerControlled && !pawn.Drafted && !pawn.IsPrisoner &&
            pawn.Map.weatherManager.RainRate <= 0f && !HealthAIUtility.ShouldSeekMedicalRest(pawn) &&
            (pawn.timetable == null || pawn.timetable.CurrentAssignment == TimeAssignmentDefOf.Work ||
                pawn.timetable.CurrentAssignment == TimeAssignmentDefOf.Anything) &&
            !PawnUtility.WillSoonHaveBasicNeed(pawn) && Safe(pawn);

        [HarmonyPatch(typeof(JobGiver_Work), nameof(JobGiver_Work.TryIssueJobPackage))]
        private static class RefillBeforeWork
        {
            private static bool Prefix(JobGiver_Work __instance, Pawn pawn, ref ThinkResult __result)
            {
                if (__instance.emergency || !MuelsyseIdentity.IsMuelsyse(pawn) || pawn.CurJob != null ||
                    pawn.jobs.jobQueue.Count != 0 || pawn.genes?.GetFirstGeneOfType<Gene_Hydro>() is not { WantsWater: true } hydro ||
                    !CanAct(pawn) || !MayAuto(pawn) || !hydro.TryStartSearch())
                    return true;

                IntVec3 water = SwimWater.HasSurface(pawn.Map)
                    ? SwimWater.FindEntry(pawn, SearchRadius) : IntVec3.Invalid;
                var ability = pawn.abilities?.GetAbility(water.IsValid
                    ? MuelsyseSwimDefOf.Muelsyse_Swim : MuelsyseSwimDefOf.Muelsyse_Condense);
                if (ability == null || ability.GizmoDisabled(out _)) return true;
                __result = new ThinkResult(Order(ability, water.IsValid ? water : pawn.Position), __instance, JobTag.SatisfyingNeeds);
                return false;
            }
        }
    }

    public sealed class JobDriver_MuelsyseCondense : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed) => true;

        private JobCondition CheckWork()
        {
            if (!WaterWork.Condensing(pawn) || !WaterWork.CanAct(pawn))
                return JobCondition.Incompletable;
            var gene = pawn.genes.GetFirstGeneOfType<Gene_Hydro>();
            if (gene.Value >= WaterWork.Goal(job, gene)) return JobCondition.Succeeded;
            if (job.playerForced ? WaterWork.NeedsBreak(pawn) || !WaterWork.Safe(pawn) : !WaterWork.MayAuto(pawn))
                return JobCondition.InterruptForced;
            return JobCondition.Ongoing;
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            AddEndCondition(CheckWork);
            AddFinishAction(_ => pawn.MapHeld?.GetComponent<MuelsyseCloneSkillVfx>()?.EndCondensing(pawn));
            var draw = ToilMaker.MakeToil("CondenseWater");
            draw.initAction = () =>
            {
                pawn.pather.StopDead();
                pawn.Map.GetComponent<MuelsyseCloneSkillVfx>()?.BeginCondensing(pawn);
            };
            draw.defaultCompleteMode = ToilCompleteMode.Never;
            yield return draw.PlaySoundAtStart(MuelsyseSoundDefOf.Muelsyse_CondenseStart);
        }
    }
}
