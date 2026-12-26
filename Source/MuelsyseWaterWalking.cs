using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Muelsyse
{
    [DefOf]
    internal static class MuelsyseWaterPathGridDefOf
    {
        public static PathGridDef Muelsyse_WaterWalker;
        public static PathGridDef Muelsyse_WaterWalkerFenceBlocked;

        static MuelsyseWaterPathGridDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(MuelsyseWaterPathGridDefOf));
    }

    public sealed class JobGiver_WaterCloneStayInBed : JobGiver_KeepLyingDown
    {
        protected override Job TryGiveJob(Pawn pawn) =>
            pawn.Downed && pawn.InBed() ? base.TryGiveJob(pawn) : null;
    }

    internal static class MuelsyseWaterWalking
    {
        internal const float SpeedFactor = 1.2f;

        private const int WaterGridCacheKey = int.MinValue;
        private static readonly ConditionalWeakTable<PathFinderMapData, WaterCostSources> NativeCosts = new();

        private sealed record WaterCostSources(CostSource Normal, CostSource FenceBlocked);

        internal static bool AppliesTo(Pawn pawn) =>
            pawn != null && !pawn.Flying && (MuelsyseIdentity.IsMuelsyse(pawn) || MuelsyseWaterClone.IsWaterClone(pawn));

        internal static bool IsSurfaceWater(IntVec3 cell, Map map) =>
            map != null && cell.InBounds(map) && cell.GetTerrain(map)?.IsWater == true;

        internal static PathingContext Context(Pathing pathing, bool fenceBlocked) =>
            pathing.Get(fenceBlocked
                ? MuelsyseWaterPathGridDefOf.Muelsyse_WaterWalkerFenceBlocked
                : MuelsyseWaterPathGridDefOf.Muelsyse_WaterWalker);

        [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetPathContext))]
        private static class PawnPathContext
        {
            private static void Postfix(Pawn __instance, Pathing pathing, ref PathingContext __result)
            {
                if (AppliesTo(__instance))
                    __result = Context(pathing, __result == pathing.FenceBlocked);
            }
        }

        [HarmonyPatch(typeof(Pathing), nameof(Pathing.For), new[] { typeof(TraverseParms) })]
        private static class TraversalPathContext
        {
            private static void Postfix(Pathing __instance, TraverseParms parms, ref PathingContext __result)
            {
                if (AppliesTo(parms.pawn))
                    __result = Context(__instance, __result == __instance.FenceBlocked);
            }
        }

        [HarmonyPatch(typeof(PathFinder.MapGridRequest), nameof(PathFinder.MapGridRequest.For))]
        private static class SeparateWaterJobCache
        {
            private static void Postfix(PathRequest request, ref PathFinder.MapGridRequest __result)
            {
                if (AppliesTo(request.TraverseParms.pawn))
                    __result.tuning.costWater = WaterGridCacheKey;
            }
        }

        [HarmonyPatch(typeof(PathFinderMapData), nameof(PathFinderMapData.ParameterizeGridJob))]
        private static class UseWaterCostGrid
        {
            private static void Postfix(PathFinderMapData __instance, PathRequest request, ref PathGridJob job)
            {
                if (job.tuning.costWater != WaterGridCacheKey)
                    return;

                TraverseParms parms = request.TraverseParms;
                WaterCostSources costs = NativeCosts.GetValue(__instance,
                    _ => throw new System.InvalidOperationException("Water path costs were not initialized."));
                job.pathGridDirect = (parms.fenceBlocked && !parms.canBashFences ? costs.FenceBlocked : costs.Normal).Data;

                job.tuning.costWater = 1;
            }
        }

        [HarmonyPatch(typeof(PathFinderMapData), MethodType.Constructor, new[] { typeof(Map) })]
        private static class RegisterWaterCostSources
        {
            private static void Postfix(PathFinderMapData __instance, Map map, List<IPathFinderDataSource> ___sources)
            {
                var normal = new CostSource(map, Context(map.pathing, false));
                var fenceBlocked = new CostSource(map, Context(map.pathing, true));
                ___sources.Add(normal);
                ___sources.Add(fenceBlocked);
                NativeCosts.Add(__instance, new WaterCostSources(normal, fenceBlocked));
            }
        }

        [HarmonyPatch(typeof(ConnectivitySource), "ComputeCellConnectivity")]
        private static class ConnectWaterCells
        {
            private static void Postfix(IntVec3 cell, Map ___map, ref CellConnection __result)
            {

                for (int i = 0; i < CellConnectionExtensions.OffsetFromBitIndex.Length; i++)
                {
                    CellConnection bit = CellConnectionExtensions.FlagFromBitIndex[i];
                    if ((__result & bit) == 0 &&
                        IsSurfaceWater(cell + CellConnectionExtensions.OffsetFromBitIndex[i], ___map))
                        __result |= bit;
                }
            }
        }

        [HarmonyPatch(typeof(Reachability), nameof(Reachability.CanReach),
            new[] { typeof(IntVec3), typeof(LocalTargetInfo), typeof(PathEndMode), typeof(TraverseParms) })]
        private static class CrossWaterWithoutLandRegions
        {
            private static readonly ConditionalWeakTable<Map, FloodFiller> FloodFillers = new();

            private static void Postfix(Map ___map, IntVec3 start, LocalTargetInfo dest, PathEndMode peMode,
                TraverseParms traverseParams, ref bool __result)
            {
                Pawn pawn = traverseParams.pawn;
                if (__result || !AppliesTo(pawn) || !pawn.Spawned || pawn.Map != ___map ||
                    !___map.terrainGrid.AnyWaterCells || !dest.IsValid ||
                    !start.InBounds(___map) || !dest.Cell.InBounds(___map) ||
                    (dest.HasThing && dest.Thing.MapHeld != ___map) ||
                    traverseParams.mode is not (TraverseMode.ByPawn or TraverseMode.PassDoors or TraverseMode.NoPassClosedDoors))
                    return;

                PathGrid grid = ___map.pathing.For(traverseParams).pathGrid;
                dest = (LocalTargetInfo)GenPath.ResolvePathMode(pawn, dest.ToTargetInfo(___map), ref peMode);
                if (!dest.Cell.InBounds(___map) || (peMode == PathEndMode.OnCell && !grid.WalkableFast(dest.Cell)))
                    return;
                Region[] regions = ___map.regionGrid.DirectGrid;
                bool found = false;

                bool AllowsCell(IntVec3 cell, bool isDestination)
                {
                    Region region = regions[___map.cellIndices[cell]];
                    if (region == null)
                        return true;
                    if (region.type != RegionType.ImpassableFreeAirExchange || !IsSurfaceWater(cell, ___map))
                        return region.Allows(traverseParams, isDestination);

                    if (traverseParams.maxDanger == Danger.Deadly)
                        return true;
                    Danger danger = region.DangerFor(pawn);
                    return danger <= traverseParams.maxDanger ||
                        pawn.GetRegion(RegionType.Set_All)?.DangerFor(pawn) >= danger ||
                        (!isDestination && danger < Danger.Deadly);
                }

                FloodFillers.GetValue(___map, map => new FloodFiller(map)).FloodFill(start,
                    cell => grid.WalkableFast(cell) && AllowsCell(cell, isDestination: false),
                    cell =>
                    {
                        if (!ReachabilityImmediate.CanReachImmediate(cell, dest, ___map, peMode, pawn))
                            return false;
                        found = AllowsCell(cell, isDestination: true);
                        return found;
                    });
                __result = found;
            }
        }

        [HarmonyPatch(typeof(RestUtility), nameof(RestUtility.FindBedFor),
            new[] { typeof(Pawn), typeof(Pawn), typeof(bool), typeof(bool), typeof(GuestStatus?) })]
        private static class FindBedAcrossWater
        {
            private static void Postfix(Pawn sleeper, Pawn traveler, bool checkSocialProperness,
                bool ignoreOtherReservations, GuestStatus? guestStatus, ref Building_Bed __result)
            {
                if (__result != null || sleeper == traveler || !AppliesTo(traveler) ||
                    !AppliesTo(sleeper) || !sleeper.Downed || !sleeper.Spawned ||
                    !traveler.Spawned || traveler.Map != sleeper.Map ||
                    !IsSurfaceWater(sleeper.Position, sleeper.Map) ||
                    !traveler.CanReach(sleeper, PathEndMode.OnCell, Danger.Deadly))
                    return;

                __result = FindReachableBed(sleeper, traveler, checkSocialProperness, ignoreOtherReservations, guestStatus);
            }

            private static Building_Bed FindReachableBed(Pawn patient, Pawn rescuer, bool checkSocial,
                bool ignoreReservations, GuestStatus? guestStatus)
            {
                Map map = patient.Map;
                var beds = map.listerThings.ThingsInGroup(ThingRequestGroup.Bed);
                var path = TraverseParms.For(rescuer, Danger.Some);
                bool medical = HealthAIUtility.ShouldSeekMedicalRest(patient);
                bool Valid(Thing thing)
                {

                    return thing is Building_Bed bed && bed.Medical == medical &&
                        patient.SafeTemperatureAtCell(bed.Position, map) &&
                        bed.Position.GetDangerFor(patient, map) != Danger.Deadly &&
                        RestUtility.IsValidBedFor(bed, patient, rescuer, checkSocial, false, ignoreReservations, guestStatus) &&
                        map.reachability.CanReach(patient.Position, bed, PathEndMode.OnCell, path);
                }

                var closest = GenClosest.ClosestThing_Global(patient.Position, beds, validator: Valid);
                if (closest == null && medical)
                {
                    medical = false;
                    closest = GenClosest.ClosestThing_Global(patient.Position, beds, validator: Valid);
                }
                return closest as Building_Bed;
            }
        }

        [HarmonyPatch(typeof(Pawn_PathFollower), nameof(Pawn_PathFollower.StartPath))]
        private static class CheckReachabilityWithPawn
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var target = AccessTools.Method(typeof(Reachability), nameof(Reachability.CanReach),
                    new[] { typeof(IntVec3), typeof(LocalTargetInfo), typeof(PathEndMode), typeof(TraverseParms) });
                var pawnField = AccessTools.Field(typeof(Pawn_PathFollower), "pawn");
                foreach (CodeInstruction instruction in instructions)
                {
                    if (!instruction.Calls(target))
                    {
                        yield return instruction;
                        continue;
                    }
                    yield return new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(instruction);
                    yield return new CodeInstruction(OpCodes.Ldfld, pawnField);
                    yield return CodeInstruction.Call(typeof(CheckReachabilityWithPawn), nameof(CanReach));
                }
            }

            private static bool CanReach(Reachability reachability, IntVec3 start, LocalTargetInfo dest,
                PathEndMode endMode, TraverseParms parms, Pawn pawn)
            {
                if (AppliesTo(pawn))
                    parms.pawn = pawn;
                return reachability.CanReach(start, dest, endMode, parms);
            }
        }

        [HarmonyPatch(typeof(Pawn_PathFollower), "CostToMoveIntoCell", new[] { typeof(Pawn), typeof(IntVec3) })]
        private static class WaterMovementSpeed
        {
            private static void Postfix(Pawn pawn, IntVec3 c, ref float __result)
            {
                if (AppliesTo(pawn) && IsSurfaceWater(c, pawn.Map))
                    __result = Mathf.Max(1f, __result / SpeedFactor);
            }
        }

        [HarmonyPatch(typeof(FloatMenuOptionProvider_DraftedMove), "GetSingleOption")]
        private static class SelectTheWaterCell
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var target = AccessTools.Method(typeof(CellFinder), nameof(CellFinder.StandableCellNear));
                foreach (CodeInstruction instruction in instructions)
                {
                    if (!instruction.Calls(target))
                    {
                        yield return instruction;
                        continue;
                    }
                    yield return new CodeInstruction(OpCodes.Ldarg_1).MoveLabelsFrom(instruction);
                    yield return CodeInstruction.Call(typeof(SelectTheWaterCell), nameof(ChooseCell));
                }
            }

            private static IntVec3 ChooseCell(IntVec3 root, Map map, float radius, System.Predicate<IntVec3> validator,
                FloatMenuContext context)
            {
                if (IsSurfaceWater(root, map) && context.ValidSelectedPawns.Any(pawn =>
                    AppliesTo(pawn) && root.StandableBy(map, pawn) && !root.IsForbidden(pawn)))
                    return root;
                return CellFinder.StandableCellNear(root, map, radius, validator);
            }
        }

        [HarmonyPatch(typeof(RCellFinder), "IsGoodDestinationFor")]
        private static class KeepWaterGotoDestination
        {
            private static void Postfix(IntVec3 c, Pawn pawn, bool careAboutDanger, ref bool __result)
            {
                if (!__result && AppliesTo(pawn) && IsSurfaceWater(c, pawn.Map) &&
                    c.StandableBy(pawn.Map, pawn) && !c.IsForbidden(pawn) &&
                    (!careAboutDanger || (!c.GetTerrain(pawn.Map).dangerous && c.GetDangerFor(pawn, pawn.Map) != Danger.Deadly)))
                    __result = true;
            }
        }
    }

    public sealed class MuelsyseWaterPathGrid : PathGrid
    {
        public MuelsyseWaterPathGrid(Map map, PathGridDef def) : base(map, def) { }

        public override int CalculatedCostAt(IntVec3 c, bool perceivedStatic, IntVec3 prevCell, int? baseCostOverride = null)
        {
            TerrainDef terrain = c.GetTerrain(map);
            if (terrain?.IsWater != true)
                return base.CalculatedCostAt(c, perceivedStatic, prevCell, baseCostOverride);
            if (terrain.passability != Traversability.Impassable)
                return base.CalculatedCostAt(c, perceivedStatic, prevCell, 0);

            int cost = 0;
            foreach (Thing thing in c.GetThingList(map))
            {
                ThingDef thingDef = thing.def;
                if (thingDef.passability == Traversability.Impassable ||
                    (!def.fencePassable && thingDef.building?.isFence == true))
                    return ImpassableCost;
                if (thingDef.pathCost >= 25 && thingDef.pathCostIgnoreRepeat && prevCell.IsValid &&
                    prevCell.GetThingList(map).Any(previous => previous.def.pathCost >= 25 && previous.def.pathCostIgnoreRepeat))
                    continue;
                cost = Mathf.Max(cost, thingDef.pathCost);
            }
            cost = Mathf.Max(cost, WeatherBuildupUtility.MovementTicksAddOn(map.snowGrid.GetCategory(c)));
            if (ModsConfig.OdysseyActive)
                cost = Mathf.Max(cost, WeatherBuildupUtility.MovementTicksAddOn(map.sandGrid.GetCategory(c)));
            if (prevCell.IsValid && c.GetEdifice(map) is Building_Door { FreePassage: false } &&
                prevCell.GetEdifice(map) is Building_Door { FreePassage: false })
                cost += 45;
            if (perceivedStatic)
            {
                foreach (IntVec3 offset in GenAdj.AdjacentCellsAndInside)
                {
                    IntVec3 cell = c + offset;
                    if (cell.InBounds(map) && cell.GetThingList(map).Any(thing => thing is Fire { parent: null }))
                        cost += offset == IntVec3.Zero ? 1000 : 150;
                }
            }
            return cost;
        }
    }
}
