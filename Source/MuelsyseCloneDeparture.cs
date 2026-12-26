using HarmonyLib;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace Muelsyse
{
    internal readonly record struct CloneSplashTarget(Map Map, Vector3 Position)
    {
        internal static CloneSplashTarget Capture(Pawn pawn)
        {
            if (!MuelsyseWaterClone.IsWaterClone(pawn) || pawn.Dead || pawn.Destroyed ||
                !pawn.SpawnedOrAnyParentSpawned || pawn.MapHeld == null)
                return default;

            return new CloneSplashTarget(pawn.MapHeld, pawn.Spawned
                ? pawn.DrawPos : pawn.PositionHeld.ToVector3Shifted());
        }

        internal void Play()
        {
            if (Map == null)
            {
                return;
            }
            Map.GetComponent<MuelsyseCloneSkillVfx>()?.PlayTransition(Position);
            MuelsyseSoundDefOf.Muelsyse_FlowingShapeDeparture.PlayOneShot(
                SoundInfo.InMap(new TargetInfo(Position.ToIntVec3(), Map)));
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    internal static class Patch_Pawn_Kill_WaterClone
    {
        private static void Prefix(Pawn __instance, out CloneSplashTarget __state)
        {
            __state = CloneSplashTarget.Capture(__instance);
        }

        private static void Postfix(Pawn __instance, CloneSplashTarget __state)
        {

            if (__instance.Dead || __instance.Destroyed)
                __state.Play();
        }
    }
}
