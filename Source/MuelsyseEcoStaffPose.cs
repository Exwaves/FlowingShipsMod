using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace Muelsyse
{
    public static class MuelsyseEcoStaffPoseDebug
    {
        public static bool Enabled;
        public static Vector3 Offset = Vector3.zero;
    }

    [HarmonyPatch(typeof(PawnRenderUtility), nameof(PawnRenderUtility.DrawCarriedWeapon),
        new[] { typeof(ThingWithComps), typeof(Vector3), typeof(Rot4), typeof(float) })]
    internal static class Patch_PawnRenderUtility_DrawCarriedWeapon
    {
        internal const float SideFacingAngleOffset = -12.9f;
        internal const float NorthAngleOffset = -42.2f;
        internal const float AimAngleOffset = 90f;

        private static readonly Vector3 SouthOffset = new Vector3(-0.262f, 0f, 0.156f);
        private static readonly Vector3 NorthOffset = new Vector3(0.2787f, 0f, 0.156f);
        private static readonly Vector3 EastOffset = new Vector3(-0.0454f, 0f, 0.1808f);
        private static readonly Vector3 WestOffset = new Vector3(0.0454f, 0f, 0.1808f);

        [ThreadStatic]
        internal static (Thing Weapon, int Facing) Current;

        private static void Prefix(ThingWithComps weapon, ref Vector3 drawPos, Rot4 facing,
            out (Thing Weapon, int Facing) __state)
        {
            __state = Current;
            Current = default;
            if (MuelsyseEcoStaff.TierOf(weapon?.def) == 0)
            {
                return;
            }
            if (MuelsyseEcoStaffPoseDebug.Enabled)
            {
                drawPos += MuelsyseEcoStaffPoseDebug.Offset;
                return;
            }
            drawPos += GripAdjustment(facing);
            Current = (weapon, facing.AsInt);
        }

        internal static float GripAngle(int facing, ThingDef def) => facing switch
        {
            0 => NorthAngleOffset,
            1 or 3 => SideFacingAngleOffset,
            _ => def.equippedAngleOffset
        };

        internal static Vector3 GripAdjustment(Rot4 facing) => facing.AsInt switch
        {
            0 => NorthOffset,
            1 => EastOffset,
            2 => SouthOffset,
            3 => WestOffset,
            _ => Vector3.zero
        };

        private static void Finalizer((Thing Weapon, int Facing) __state) => Current = __state;
    }

    [HarmonyPatch(typeof(PawnRenderUtility), nameof(PawnRenderUtility.DrawEquipmentAndApparelExtras))]
    internal static class MuelsyseStaffStandby
    {
        [HarmonyPriority(Priority.First)]
        [HarmonyBefore("com.SYS.rimworld.mod")]
        private static bool Prefix(Pawn pawn, Vector3 drawPos, Rot4 facing, PawnRenderFlags flags)
        {
            if (!pawn.Drafted || pawn.equipment?.Primary is not { } staff ||
                MuelsyseEcoStaff.TierOf(staff.def) == 0 || !MuelsyseIdentity.IsMuelsyse(pawn) ||
                MuelsyseEcoStaffPoseDebug.Enabled || !pawn.Spawned || pawn.Dead || pawn.Downed ||
                (flags & (PawnRenderFlags.Portrait | PawnRenderFlags.Statue)) != 0 ||
                pawn.CurJob?.def?.neverShowWeapon != false || !PawnRenderUtility.CarryWeaponOpenly(pawn) ||
                pawn.stances?.curStance is Stance_Busy { neverAimWeapon: false } busy && busy.focusTarg.IsValid)
                return true;

            if ((flags & PawnRenderFlags.Cache) != 0)
                return false;

            DrawStaff(staff, drawPos, facing, pawn.ageTracker.CurLifeStage.equipmentDrawDistanceFactor);

            if (pawn.apparel != null)
            {
                foreach (var item in pawn.apparel.WornApparel)
                    item.DrawWornExtras();
            }
            return false;
        }

        private static void DrawStaff(ThingWithComps staff, Vector3 origin, Rot4 facing, float distance)
        {

            bool west = facing == Rot4.West;
            Vector3 anchor = facing.AsInt switch
            {
                0 => new Vector3(0f, 0f, -0.11f),
                1 => new Vector3(0.22f, 0f, -0.22f),
                3 => new Vector3(-0.22f, 0f, -0.22f),
                _ => new Vector3(0f, 0f, -0.22f)
            };
            Vector3 center = origin + Patch_PawnRenderUtility_DrawCarriedWeapon.GripAdjustment(facing)
                + anchor * distance;

            float offset = Patch_PawnRenderUtility_DrawCarriedWeapon.GripAngle(facing.AsInt, staff.def);
            float angle = (53f + offset) * (west ? -1f : 1f);
            var graphic = staff.Graphic;
            var scale = new Vector3(graphic.drawSize.x, 0f, graphic.drawSize.y);
            var matrix = Matrix4x4.TRS(center, Quaternion.AngleAxis(angle, Vector3.up), scale);
            GenDraw.DrawMeshNowOrLater(west ? MeshPool.plane10Flip : MeshPool.plane10, matrix, graphic.MatSingleFor(staff), drawNow: false);
        }
    }

    [HarmonyPatch(typeof(PawnRenderUtility), nameof(PawnRenderUtility.DrawEquipmentAiming),
        new[] { typeof(Thing), typeof(Vector3), typeof(float) })]
    internal static class Patch_PawnRenderUtility_DrawEquipmentAiming
    {

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            var offsetField = AccessTools.Field(typeof(ThingDef), nameof(ThingDef.equippedAngleOffset));
            var getOffset = AccessTools.Method(typeof(Patch_PawnRenderUtility_DrawEquipmentAiming), nameof(EffectiveOffset));
            if (code.FindAll(instruction => instruction.LoadsField(offsetField)).Count != 3)
            {
                Log.Warning("[Muelsyse] Could not adapt the held staff angle to this equipment renderer.");
                return code;
            }

            var result = new List<CodeInstruction>(code.Count + 3);
            foreach (CodeInstruction instruction in code)
            {
                if (instruction.LoadsField(offsetField))
                {

                    instruction.opcode = OpCodes.Ldarg_0;
                    instruction.operand = null;
                    result.Add(instruction);
                    result.Add(new CodeInstruction(OpCodes.Call, getOffset));
                }
                else
                {
                    result.Add(instruction);
                }
            }
            return result;
        }

        private static float EffectiveOffset(ThingDef def, Thing weapon)
        {
            if (MuelsyseEcoStaff.TierOf(def) == 0)
            {
                return def.equippedAngleOffset;
            }
            var carried = Patch_PawnRenderUtility_DrawCarriedWeapon.Current;
            if (carried.Weapon != weapon)
            {
                return Patch_PawnRenderUtility_DrawCarriedWeapon.AimAngleOffset;
            }
            return Patch_PawnRenderUtility_DrawCarriedWeapon.GripAngle(carried.Facing, def);
        }
    }
}
