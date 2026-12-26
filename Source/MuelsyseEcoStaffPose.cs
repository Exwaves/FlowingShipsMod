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
            switch (facing.AsInt)
            {
                case 0: drawPos += NorthOffset; break;
                case 1: drawPos += EastOffset; break;
                case 2: drawPos += SouthOffset; break;
                case 3: drawPos += WestOffset; break;
            }
            Current = (weapon, facing.AsInt);
        }

        private static void Finalizer((Thing Weapon, int Facing) __state) => Current = __state;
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
            return carried.Facing switch
            {
                0 => Patch_PawnRenderUtility_DrawCarriedWeapon.NorthAngleOffset,
                1 or 3 => Patch_PawnRenderUtility_DrawCarriedWeapon.SideFacingAngleOffset,
                _ => def.equippedAngleOffset
            };
        }
    }
}
