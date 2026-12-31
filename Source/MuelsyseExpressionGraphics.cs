using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace Muelsyse
{
    internal static class MuelsyseExpressionGraphics
    {
        private const string NeutralPath = "Muelsyse/Heads/Muelsyse_Head";
        private const string FrameDirectory = "Muelsyse/Heads/Expressions/";
        private static readonly ConditionalWeakTable<Graphic, Frames> FramesByHead = new();

        private sealed class Frames
        {
            public readonly Graphic[] South = new Graphic[CompMuelsyseExpressions.Library.Length];
            public readonly Graphic[] East = new Graphic[CompMuelsyseExpressions.Library.Length];

            public Frames(Graphic head)
            {
                for (int i = 1; i < South.Length; i++)
                {
                    string prefix = FrameDirectory + "Muelsyse_" + (MuelsyseExpression)i;
                    South[i] = LoadFrame(prefix + "_south", head);
                    East[i] = LoadFrame(prefix + "_east", head);
                    MuelsyseBlink.Prepare(South[i], (MuelsyseExpression)i, "south");
                    MuelsyseBlink.Prepare(East[i], (MuelsyseExpression)i, "east");
                }
            }

            private static Graphic LoadFrame(string path, Graphic head)
            {
                if (ContentFinder<Texture2D>.Get(path, reportFailure: false) == null)
                {
                    Log.WarningOnce("[Muelsyse] Missing expression texture: " + path, GenText.StableStringHash(path));
                    return null;
                }
                return GraphicDatabase.Get<Graphic_Single>(path, head.Shader, head.drawSize, head.color, head.colorTwo);
            }
        }

        [HarmonyPatch(typeof(PawnRenderNode_Head), nameof(PawnRenderNode_Head.GraphicFor))]
        private static class PrepareHeadFrames
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(Pawn pawn, Graphic __result)
            {
                if (MuelsyseIdentity.IsMuelsyse(pawn) && __result?.path == NeutralPath)
                {
                    FramesByHead.GetValue(__result, head => new Frames(head));
                    pawn.GetComp<CompMuelsyseExpressions>()?.Blink.Motion.Prepare(__result);
                }
            }
        }

        [HarmonyPatch(typeof(PawnRenderNodeWorker), "GetGraphic")]
        private static class SelectHeadFrame
        {
            private static void Postfix(PawnRenderNode node, PawnDrawParms parms, ref Graphic __result)
            {
                if (node is not PawnRenderNode_Head || __result?.path != NeutralPath ||
                    parms.dead || parms.Statue || parms.rotDrawMode != RotDrawMode.Fresh ||
                    (parms.facing != Rot4.South && !parms.facing.IsHorizontal) ||
                    parms.pawn?.GetComp<CompMuelsyseExpressions>() is not { } expressions ||
                    (expressions.Current == MuelsyseExpression.Neutral && expressions.Blink.Motion.Current == MuelsyseMotion.Pose.None) ||
                    !FramesByHead.TryGetValue(__result, out var frames))
                    return;

                Graphic[] direction = parms.facing.IsHorizontal ? frames.East : frames.South;
                __result = expressions.Blink.Motion.Resolve(parms.facing.IsHorizontal)
                    ?? expressions.Blink.Resolve(direction[(int)expressions.Current]) ?? __result;
            }
        }

        internal static void ExcludeFacialAnimationForCustomFaces()
        {
            Type faceComp = AccessTools.TypeByName("FacialAnimation.DrawFaceGraphicsComp");
            if (faceComp == null)
                return;

            foreach (string defName in new[] { MuelsyseIdentity.RaceDefName, MuelsyseWaterClone.RaceDefName })
            {
                ThingDef race = DefDatabase<ThingDef>.GetNamedSilentFail(defName);
                if (race?.comps != null)
                    race.comps = race.comps.FindAll(comp => comp.compClass?.Assembly != faceComp.Assembly);
            }
        }
    }
}
