using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace Muelsyse
{

    [HarmonyPatch(typeof(Pawn_MindState), nameof(Pawn_MindState.MindStateTickInterval))]
    public static class Patch_Pawn_MindState_SoakingWet
    {
        [HarmonyPostfix]
        public static void Postfix(Pawn_MindState __instance)
        {
            Pawn pawn = __instance?.pawn;
            if (pawn == null || !MuelsyseIdentity.IsMuelsyse(pawn))
            {
                return;
            }

            MemoryThoughtHandler memories = pawn.needs?.mood?.thoughts?.memories;
            if (memories == null)
            {
                return;
            }

            if (memories.GetFirstMemoryOfDef(ThoughtDefOf.SoakingWet) != null)
            {
                memories.RemoveMemoriesOfDef(ThoughtDefOf.SoakingWet);
            }
        }
    }
}
