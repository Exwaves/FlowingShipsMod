using System.Collections.Generic;
using System.Runtime.CompilerServices;
using RimWorld;
using Verse;
using Verse.AI;

namespace Muelsyse
{
    [DefOf]
    internal static class MuelsyseSwimDefOf
    {
        public static AbilityDef Muelsyse_Swim;
        public static AbilityDef Muelsyse_Condense;

        static MuelsyseSwimDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(MuelsyseSwimDefOf));
    }

    public sealed class Ability_MuelsyseSwim : Ability
    {

        public Ability_MuelsyseSwim(Pawn pawn) : base(pawn) { }
        public Ability_MuelsyseSwim(Pawn pawn, AbilityDef def) : base(pawn, def) { }

        public override bool GizmoDisabled(out string reason)
        {
            if (pawn.CurJobDef == def.jobDef)
            {
                reason = "Muelsyse_SwimBusy".Translate();
                return true;
            }
            if (base.GizmoDisabled(out reason))
                return true;

            var hydro = pawn.genes?.GetFirstGeneOfType<Gene_Hydro>();
            if (!pawn.Spawned || !MuelsyseIdentity.IsMuelsyse(pawn) || hydro?.Active != true ||
                pawn.InMentalState || !pawn.health.capacities.CapableOf(PawnCapacityDefOf.Moving))
                reason = "Muelsyse_SwimUnavailable".Translate();
            else if (pawn.Drafted)
                reason = "Muelsyse_SwimDrafted".Translate();
            else if (hydro.Value >= hydro.Max)
                reason = "Muelsyse_SwimFull".Translate();
            else if (!SwimWater.HasSurface(pawn.Map))
                reason = "Muelsyse_SwimNoWater".Translate();
            else
                return false;
            return true;
        }

        public override void QueueCastingJob(LocalTargetInfo target, LocalTargetInfo destination)
        {
            if (GizmoDisabled(out _))
                return;
            IntVec3 water = SwimWater.FindEntry(pawn);
            if (!water.IsValid)
            {
                Messages.Message("Muelsyse_SwimNoWater".Translate(), pawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            Job order = WaterWork.Order(this, water);
            pawn.jobs.TryTakeOrderedJob(order, JobTag.Misc);
        }
    }

    internal static class SwimWater
    {

        private static readonly ConditionalWeakTable<Map, FloodFiller> Searches = new();

        private static readonly System.Reflection.FieldInfo WaterTiles =
            typeof(TerrainGrid).GetField("waterCells", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        private static readonly ConditionalWeakTable<Map, SurfaceCheck> SurfaceChecks = new();

        private sealed class SurfaceCheck
        {
            internal IntVec3 sample = IntVec3.Invalid;
            internal int count, retry;
        }

        internal static bool HasSurface(Map map)
        {
            if (!map.terrainGrid.AnyWaterCells) return false;
            SurfaceCheck check = SurfaceChecks.GetOrCreateValue(map);
            if (check.sample.IsValid && MuelsyseWaterWalking.IsSurfaceWater(check.sample, map)) return true;
            if (WaterTiles?.GetValue(map.terrainGrid) is not HashSet<IntVec3> cells) return true;
            if (!check.sample.IsValid && check.count == cells.Count && GenTicks.TicksGame < check.retry)
                return false;
            foreach (IntVec3 cell in cells)
            {
                if (!MuelsyseWaterWalking.IsSurfaceWater(cell, map)) continue;
                check.sample = cell;
                return true;
            }
            check.sample = IntVec3.Invalid;
            check.count = cells.Count;
            check.retry = GenTicks.TicksGame + 120;
            return false;
        }


        internal static bool Usable(IntVec3 cell, Pawn pawn)
        {
            Map map = pawn.Map;
            return MuelsyseWaterWalking.IsSurfaceWater(cell, map) && !cell.Fogged(map) &&
                !cell.IsForbidden(pawn) && !cell.GetTerrain(map).dangerous &&
                cell.GetTerrain(map).toxicBuildupFactor <= 0f && cell.StandableBy(map, pawn) &&
                !PawnUtility.KnownDangerAt(cell, map, pawn) && cell.GetDangerFor(pawn, map) != Danger.Deadly;
        }

        internal static IntVec3 FindEntry(Pawn pawn, int radius = 0)
        {
            Map map = pawn.Map;
            IntVec3 entry = IntVec3.Invalid;
            var grid = map.pathing.For(pawn).pathGrid;
            bool Pass(IntVec3 c)
            {
                if (c == pawn.Position) return true;
                if (radius > 0 && pawn.Position.DistanceToSquared(c) > radius * radius) return false;
                if (!grid.WalkableFast(c) || c.Fogged(map) || c.IsForbidden(pawn))
                    return false;
                if (c.GetEdifice(map) is Building_Door door && !door.CanPhysicallyPass(pawn))
                    return false;
                return c.GetDangerFor(pawn, map) != Danger.Deadly;
            }
            Searches.GetValue(map, static m => new FloodFiller(m)).FloodFill(pawn.Position, Pass, cell =>
            {
                if (!Usable(cell, pawn)) return false;
                entry = cell;
                return true;
            });
            return entry;
        }

        internal static IntVec3 Next(Pawn pawn, IntVec3 previous)
        {
            IntVec3 here = pawn.Position;
            IntVec3 fallback = here;
            int first = (GenTicks.TicksGame / 120 + pawn.thingIDNumber) & 3;
            for (int i = 0; i < 4; i++)
            {
                IntVec3 candidate = here + GenAdj.CardinalDirectionsAround[(first + i) & 3];
                if (!Usable(candidate, pawn) || candidate.GetFirstPawn(pawn.Map) != null) continue;
                if (candidate != previous) return candidate;
                fallback = candidate;
            }
            return fallback;
        }
    }

    public sealed class JobDriver_MuelsyseSwim : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed) => true;

        private JobCondition CheckSwimming()
        {
            if (!pawn.Spawned || pawn.Drafted || pawn.Downed || pawn.InMentalState ||
                pawn.genes?.GetFirstGeneOfType<Gene_Hydro>() is not { Active: true } hydro)
                return JobCondition.Incompletable;
            if (hydro.Value >= WaterWork.Goal(job, hydro)) return JobCondition.Succeeded;
            if (!job.playerForced && !WaterWork.MayAuto(pawn)) return JobCondition.InterruptForced;
            if (!SwimWater.Usable(job.targetA.Cell, pawn))
                return JobCondition.Incompletable;
            return JobCondition.Ongoing;
        }

        private void UpdatePose()
        {
            job.swimming = MuelsyseWaterWalking.IsSurfaceWater(pawn.Position, pawn.Map);
            if (job.swimming) pawn.mindState.lastSwamTick = GenTicks.TicksGame;
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            AddEndCondition(CheckSwimming);
            AddFinishAction(_ => job.swimming = false);
            var move = Toils_Goto.GotoCell(TargetIndex.A, PathEndMode.OnCell);
            move.AddPreInitAction(UpdatePose);
            move.tickIntervalAction = _ => UpdatePose();
            yield return move;

            var swim = Toils_General.Wait(120);
            swim.AddPreInitAction(() =>
            {
                job.locomotionUrgency = LocomotionUrgency.Walk;
                UpdatePose();
            });
            swim.tickIntervalAction = _ => UpdatePose();
            swim.FailOn(() => pawn.Position != job.targetA.Cell);
            yield return swim;

            yield return Toils_General.Do(() =>
            {
                job.targetA = SwimWater.Next(pawn, job.targetB.Cell);
                job.targetB = pawn.Position;
            });
            yield return Toils_Jump.Jump(move);
        }
    }
}
