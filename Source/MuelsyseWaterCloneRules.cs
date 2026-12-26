using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Muelsyse
{

    public static class MuelsyseWaterCloneRules
    {

        public const float FixedCarryingCapacity = 99.6f;

        internal static bool IsOwnCoat(Thing thing)
        {
            return thing != null
                && thing.def != null
                && thing.def.defName == MuelsyseWaterClone.ApparelDefName;
        }
    }

    [HarmonyPatch(typeof(StatWorker), nameof(StatWorker.FinalizeValue))]
    public static class Patch_StatWorker_FinalizeValue
    {
        [HarmonyPostfix]
        public static void Postfix(StatDef ___stat, StatRequest req, ref float val)
        {
            if (___stat != StatDefOf.MarketValue && ___stat != StatDefOf.CarryingCapacity)
            {
                return;
            }
            Pawn pawn = req.Thing as Pawn ?? req.Pawn;
            if (!MuelsyseWaterClone.IsWaterClone(pawn))
            {
                return;
            }
            val = ___stat == StatDefOf.MarketValue ? 0f : MuelsyseWaterCloneRules.FixedCarryingCapacity;
        }
    }

    [HarmonyPatch(typeof(MassUtility), nameof(MassUtility.Capacity))]
    public static class Patch_MassUtility_Capacity
    {
        private static bool Prefix(Pawn p, StringBuilder explanation, ref float __result)
        {
            if (!MuelsyseWaterClone.IsPersistent(p))
                return true;
            __result = MuelsyseWaterCloneRules.FixedCarryingCapacity;
            if (explanation != null)
            {
                if (explanation.Length > 0)
                    explanation.AppendLine();
                explanation.Append("  - ").Append(p.LabelShortCap).Append(": ").Append(__result.ToStringMassOffset());
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(MassUtility))]
    internal static class SwarmCaravanMass
    {

        [HarmonyPatch(nameof(MassUtility.CanEverCarryAnything))]
        [HarmonyPostfix]
        private static void ExcludeSwarm(Pawn p, ref bool __result)
        {
            if (__result && MuelsyseWaterClone.IsSwarm(p))
                __result = false;
        }

        [HarmonyPatch(nameof(MassUtility.GearMass))]
        [HarmonyPostfix]
        private static void ExcludeSwarmCoat(Pawn p, ref float __result)
        {
            if (__result <= 0f || !MuelsyseWaterClone.IsSwarm(p) || p.apparel == null)
                return;
            foreach (var item in p.apparel.WornApparel)
            {
                if (MuelsyseWaterCloneRules.IsOwnCoat(item))
                    __result = Math.Max(0f, __result - item.GetStatValue(StatDefOf.Mass, true, 1));
            }
        }

        [HarmonyPatch(nameof(MassUtility.UnboundedEncumbrancePercent))]
        [HarmonyPostfix]
        private static void HandleZeroCapacity(Pawn pawn, ref float __result)
        {

            if (!float.IsFinite(__result) && MuelsyseWaterClone.IsSwarm(pawn))
                __result = float.IsNaN(__result) ? 0f : float.MaxValue;
        }
    }

    [HarmonyPatch(typeof(Apparel), nameof(Apparel.PawnCanWear))]
    public static class Patch_Apparel_PawnCanWear
    {
        [HarmonyPostfix]
        public static void Postfix(Apparel __instance, Pawn pawn, ref bool __result)
        {
            __result &= MuelsyseGear.ApparelAllowed(pawn, __instance.def);
        }
    }

    [HarmonyPatch]
    public static class Patch_Pawn_ApparelTracker_TryDrop
    {

        public static System.Reflection.MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(Pawn_ApparelTracker), nameof(Pawn_ApparelTracker.TryDrop),
                new Type[] { typeof(Apparel), typeof(Apparel).MakeByRefType(), typeof(IntVec3), typeof(bool) });
        }

        [HarmonyPrefix]
        public static bool Prefix(Pawn_ApparelTracker __instance)
        {
            return !MuelsyseWaterClone.IsWaterClone(__instance.pawn);
        }
    }

    [HarmonyPatch(typeof(Pawn_ApparelTracker), nameof(Pawn_ApparelTracker.DropAll))]
    public static class Patch_Pawn_ApparelTracker_DropAll
    {
        [HarmonyPrefix]
        public static bool Prefix(Pawn_ApparelTracker __instance)
        {
            return !MuelsyseWaterClone.IsWaterClone(__instance.pawn);
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.DropAndForbidEverything))]
    internal static class Patch_Pawn_DropAndForbidEverything_CloneCoat
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            return instructions.MethodReplacer(
                AccessTools.Method(typeof(Pawn_ApparelTracker), nameof(Pawn_ApparelTracker.DestroyAll)),
                AccessTools.Method(typeof(Patch_Pawn_DropAndForbidEverything_CloneCoat), nameof(DestroyApparel)));
        }

        private static void DestroyApparel(Pawn_ApparelTracker tracker, DestroyMode mode)
        {
            if (!MuelsyseWaterClone.IsWaterClone(tracker.pawn) || tracker.pawn.Dead)
            {
                tracker.DestroyAll(mode);
            }
        }
    }

    [HarmonyPatch]
    public static class Patch_EquipmentUtility_CanEquip
    {
        public static System.Reflection.MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(EquipmentUtility), nameof(EquipmentUtility.CanEquip),
                new Type[] { typeof(Thing), typeof(Pawn), typeof(string).MakeByRefType(), typeof(bool) });
        }

        [HarmonyPrefix]
        public static bool Prefix(Thing thing, Pawn pawn, ref bool __result, ref string cantReason)
        {
            if (thing?.def.IsApparel == true && !MuelsyseGear.ApparelAllowed(pawn, thing.def))
            {
                cantReason = (MuelsyseIdentity.IsMuelsyse(pawn)
                    ? "Muelsyse_OwnOutfitOnly"
                    : "Muelsyse_ExclusiveOutfit").Translate();
            }
            else if (MuelsyseWaterClone.IsWaterClone(pawn))
            {
                cantReason = "Muelsyse_WaterClone_CannotEquip".Translate();
            }
            else if (!MuelsyseGear.WeaponAllowed(pawn, thing?.def))
            {
                cantReason = "Muelsyse_ExclusiveStaff".Translate();
            }
            else
            {
                return true;
            }
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(Pawn_EquipmentTracker), nameof(Pawn_EquipmentTracker.AddEquipment))]
    public static class Patch_Pawn_EquipmentTracker_AddEquipment
    {
        [HarmonyPrefix]
        public static bool Prefix(Pawn_EquipmentTracker __instance, ThingWithComps newEq)
        {
            return MuelsyseGear.WeaponAllowed(__instance.pawn, newEq?.def);
        }
    }

    [HarmonyPatch]
    public static class Patch_ITab_Pawn_Gear_IsVisible
    {

        public static MethodBase TargetMethod()
        {
            return AccessTools.PropertyGetter(typeof(ITab_Pawn_Gear), "IsVisible");
        }

        [HarmonyPrefix]
        public static bool Prefix(ref bool __result)
        {
            Pawn pawn = Find.Selector?.SingleSelectedThing as Pawn;
            if (MuelsyseWaterClone.IsWaterClone(pawn))
            {
                __result = false;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(GenLeaving), nameof(GenLeaving.DoLeavingsFor),
        new Type[] { typeof(Thing), typeof(Map), typeof(DestroyMode), typeof(CellRect), typeof(Predicate<IntVec3>), typeof(List<Thing>) })]
    public static class Patch_GenLeaving_DoLeavingsFor
    {
        [HarmonyPrefix]
        public static bool Prefix(Thing diedThing, DestroyMode mode)
        {

            if (mode == DestroyMode.Refund)
            {
                return true;
            }
            return !MuelsyseWaterClone.IsWaterClone(diedThing as Pawn);
        }
    }

    [HarmonyPatch(typeof(PawnUtility), nameof(PawnUtility.ShouldSendNotificationAbout))]
    public static class Patch_PawnUtility_ShouldSendNotificationAbout
    {
        [HarmonyPostfix]
        public static void Postfix(Pawn p, ref bool __result)
        {
            if (__result && MuelsyseWaterClone.IsWaterClone(p))
            {
                __result = false;
            }
        }
    }
}
