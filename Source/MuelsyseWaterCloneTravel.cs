using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace Muelsyse
{
    [HarmonyPatch(typeof(Caravan), nameof(Caravan.Notify_MemberDied))]
    internal static class RemoveFlowingShapeCoat
    {
        private static void Prefix(Pawn member)
        {

            if (!MuelsyseWaterClone.IsWaterClone(member) || !member.Dead || member.apparel == null)
                return;

            var worn = member.apparel.WornApparel;
            for (int i = worn.Count - 1; i >= 0; i--)
            {
                if (MuelsyseWaterCloneRules.IsOwnCoat(worn[i]))
                    worn[i].Destroy(DestroyMode.Vanish);
            }
        }

        internal static void CleanLegacyCargo()
        {

            foreach (Caravan caravan in Find.WorldObjects.Caravans)
            {
                if (caravan.Faction != Faction.OfPlayer)
                    continue;
                bool changed = false;
                List<Pawn> carriers = null;
                foreach (Pawn pawn in caravan.PawnsListForReading)
                {
                    if (pawn.inventory?.innerContainer is not { } items)
                        continue;
                    for (int i = items.Count - 1; i >= 0; i--)
                    {
                        if (items[i] is Apparel { WornByCorpse: true } coat && MuelsyseWaterCloneRules.IsOwnCoat(coat))
                        {
                            coat.Destroy(DestroyMode.Vanish);
                            changed = true;
                        }
                    }
                    if (items.Count == 0 || !MuelsyseWaterClone.IsSwarm(pawn))
                        continue;

                    carriers ??= caravan.PawnsListForReading.Where(MassUtility.CanEverCarryAnything).ToList();
                    if (carriers.Count == 0)
                        continue;

                    for (int i = items.Count - 1; i >= 0; i--)
                    {
                        if (items[i] is not Pawn)
                            CaravanInventoryUtility.MoveInventoryToSomeoneElse(pawn, items[i], carriers, null, items[i].stackCount);
                    }
                    changed = true;
                }
                if (changed)
                    caravan.RecacheInventory();
            }
        }
    }

    [HarmonyPatch(typeof(MainTabWindow_Work), "Pawns", MethodType.Getter)]
    internal static class Patch_MainTabWindow_Work_FlowingShape
    {
        private static void Postfix(ref IEnumerable<Pawn> __result)
        {
            __result = IncludePersistentShapes(__result);
        }

        internal static IEnumerable<Pawn> IncludePersistentShapes(IEnumerable<Pawn> pawns)
        {
            if (Find.CurrentMap is { } map)
            {
                return pawns.Union(map.mapPawns.AllPawnsSpawned.Where(pawn =>
                    MuelsyseWaterClone.IsPersistent(pawn) && pawn.Faction == Faction.OfPlayer &&
                    pawn.HostFaction == null));
            }
            return pawns;
        }
    }

    [HarmonyPatch]
    internal static class Patch_FluffyWorkTab_FlowingShape
    {
        private static readonly MethodInfo PawnsGetter =
            AccessTools.TypeByName("WorkTab.MainTabWindow_WorkTab") is { } tabType
                ? AccessTools.PropertyGetter(tabType, "Pawns")
                : null;

        private static bool Prepare() => PawnsGetter != null;

        private static MethodBase TargetMethod() => PawnsGetter;

        private static void Postfix(ref IEnumerable<Pawn> __result)
        {
            __result = Patch_MainTabWindow_Work_FlowingShape.IncludePersistentShapes(__result);
        }
    }

    [HarmonyPatch]
    internal static class Patch_FluffyWorkTab_FlowingShapePriorities
    {
        private static readonly MethodInfo Humanlike =
            AccessTools.TypeByName("WorkTab.Pawn_Extensions") is { } extensionsType
                ? AccessTools.Method(extensionsType, "Humanlike", new[] { typeof(Pawn) })
                : null;

        private static bool Prepare() => Humanlike != null;

        private static MethodBase TargetMethod() => Humanlike;

        private static void Postfix(Pawn pawn, ref bool __result)
        {
            if (MuelsyseWaterClone.IsPersistent(pawn))
                __result = true;
        }
    }

    [HarmonyPatch]
    internal static class Patch_PawnColumnWorker_Guest_FlowingShape
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(PawnColumnWorker_Guest), "GetIconFor");
            yield return AccessTools.Method(typeof(PawnColumnWorker_Guest), "GetIconTip");
        }

        private static bool Prefix(Pawn pawn) => pawn?.guest != null || !MuelsyseWaterClone.IsPersistent(pawn);
    }

    [HarmonyPatch(typeof(CaravanUtility), nameof(CaravanUtility.IsOwner))]
    internal static class Patch_CaravanUtility_FlowingShapeOwner
    {
        private static void Postfix(Pawn pawn, Faction caravanFaction, ref bool __result)
        {
            if (MuelsyseWaterClone.IsPersistent(pawn) && caravanFaction?.IsPlayer == true &&
                pawn.Faction == caravanFaction && pawn.HostFaction == null && !pawn.IsSlave)
            {
                __result = pawn.mutant?.Def.canOwnCaravan ?? true;
            }
        }
    }

    [HarmonyPatch(typeof(CaravanUIUtility), nameof(CaravanUIUtility.AddPawnsSections))]
    internal static class Patch_CaravanUIUtility_FlowingShapeSection
    {
        private static void Postfix(TransferableOneWayWidget widget, List<TransferableOneWay> transferables)
        {
            widget.AddSection("Muelsyse_WaterClone_CaravanSection".Translate(),
                transferables.Where(item => item.AnyThing is Pawn pawn &&
                    MuelsyseWaterClone.IsWaterClone(pawn) && pawn.Faction == Faction.OfPlayer &&
                    pawn.HostFaction == null));
        }
    }

    [HarmonyPatch]
    internal static class Patch_Caravan_UseFlowingShapeOwners
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(LordToil_PrepareCaravan_GatherItems), nameof(LordToil_PrepareCaravan_GatherItems.UpdateAllDuties));
            yield return AccessTools.Method(typeof(LordToil_PrepareCaravan_GatherDownedPawns), nameof(LordToil_PrepareCaravan_GatherDownedPawns.UpdateAllDuties));
            yield return AccessTools.Method(typeof(CaravanFormingUtility), nameof(CaravanFormingUtility.AllItemsLoadedOntoCaravan));
            yield return AccessTools.Method(typeof(CaravanExitMapUtility), nameof(CaravanExitMapUtility.CanExitMapAndJoinOrCreateCaravanNow));
            yield return AccessTools.Method(typeof(CaravanExitMapUtility), nameof(CaravanExitMapUtility.ExitMapAndJoinOrCreateCaravan));
            yield return AccessTools.Method(typeof(Dialog_FormCaravan), "TryFindExitSpot",
                new[] { typeof(List<Pawn>), typeof(bool), typeof(Rot4), typeof(IntVec3).MakeByRefType() });
            foreach (Type type in typeof(Dialog_FormCaravan).GetNestedTypes(BindingFlags.NonPublic))
            {
                foreach (MethodInfo method in AccessTools.GetDeclaredMethods(type))
                {

                    if (method.Name.StartsWith("<CheckForErrors>b__", StringComparison.Ordinal) ||
                        method.Name.StartsWith("<TryFormAndSendCaravan>b__", StringComparison.Ordinal) ||
                        method.Name.StartsWith("<TryFindExitSpot>b__", StringComparison.Ordinal))
                    {
                        yield return method;
                    }
                }
            }
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
            instructions.MethodReplacer(AccessTools.PropertyGetter(typeof(Pawn), nameof(Pawn.IsColonist)),
                AccessTools.Method(typeof(Patch_Caravan_UseFlowingShapeOwners), nameof(CanLeadCaravan)));

        private static bool CanLeadCaravan(Pawn pawn) =>
            pawn.IsColonist || MuelsyseWaterClone.IsPersistent(pawn) && CaravanUtility.IsOwner(pawn, Faction.OfPlayer);
    }

    [HarmonyPatch]
    internal static class Patch_FormCaravanComp_FlowingShapeReform
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(FormCaravanComp), nameof(FormCaravanComp.CanReformNow));
            yield return AccessTools.EnumeratorMoveNext(AccessTools.Method(typeof(FormCaravanComp), nameof(FormCaravanComp.GetGizmos)));
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
            instructions.MethodReplacer(AccessTools.PropertyGetter(typeof(MapPawns), nameof(MapPawns.FreeColonistsSpawnedCount)),
                AccessTools.Method(typeof(Patch_FormCaravanComp_FlowingShapeReform), nameof(ReformOwnerCount)));

        private static int ReformOwnerCount(MapPawns mapPawns) =>
            mapPawns.FreeColonistsSpawnedCount + mapPawns.AllPawnsSpawned.Count(pawn =>
                MuelsyseWaterClone.IsPersistent(pawn) && CaravanUtility.IsOwner(pawn, Faction.OfPlayer));
    }

    [HarmonyPatch(typeof(MapPawns), "IsValidColonyPawn")]
    internal static class Patch_MapPawns_FlowingShapeMapRemoval
    {
        private static void Postfix(Pawn pawn, ref bool __result)
        {
            __result |= !pawn.Dead && MuelsyseWaterClone.IsPersistent(pawn) && CaravanUtility.IsOwner(pawn, Faction.OfPlayer);
        }
    }
}
