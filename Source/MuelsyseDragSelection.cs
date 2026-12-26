using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Muelsyse
{
    [HarmonyPatch]
    internal static class Patch_Selector_DragBoxPlayerPawns
    {
        private static MethodBase TargetMethod()
        {

            return AccessTools.GetDeclaredMethods(typeof(Selector)).SingleOrDefault(method =>
                method.IsStatic && method.ReturnType == typeof(bool) &&
                method.Name.StartsWith("<SelectInsideDragBox>g__IsColonist|", StringComparison.Ordinal) &&
                method.GetParameters() is { Length: 1 } parameters &&
                parameters[0].ParameterType == typeof(Thing));
        }

        private static void Postfix(Thing __0, ref bool __result)
        {
            if (!__result && __0 is Pawn pawn && pawn.Faction == Faction.OfPlayer &&
                MuelsyseWaterClone.IsWaterClone(pawn))
            {
                __result = true;
            }
        }
    }
}
