using System;
using System.Runtime.CompilerServices;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace Muelsyse
{

    public static class MuelsyseCalibration
    {

        public const float PxPerUnit = 512f / 1.5f;

        public const string TargetDefName = "Muelsyse";

        public static readonly string[] TargetDefNames = { "Muelsyse", "Muelsyse_WaterClone" };

        public static bool IsTarget(Pawn pawn)
        {
            if (pawn == null || pawn.def == null)
            {
                return false;
            }
            string name = pawn.def.defName;
            for (int i = 0; i < TargetDefNames.Length; i++)
            {
                if (TargetDefNames[i] == name)
                {
                    return true;
                }
            }
            return false;
        }

        public static readonly string[] Parts = { "Body", "Head", "Apparel", "Hair", "BackHair" };
        public static readonly string[] Dirs = { "south", "east", "north" };

        public struct Entry
        {
            public readonly float scale;
            public readonly float dx;
            public readonly float dy;

            public Entry(float scale, float dx, float dy)
            {
                this.scale = scale;
                this.dx = dx;
                this.dy = dy;
            }

            public bool IsIdentity
            {
                get { return Mathf.Approximately(scale, 1f) && dx == 0f && dy == 0f; }
            }

            public override string ToString()
            {
                return scale.ToString("0.000") + " " + dx.ToString("0.0") + " " + dy.ToString("0.0");
            }
        }

        private static readonly Entry[,] Table = BuildTable();

        private static Entry[,] BuildTable()
        {
            Entry[,] t = new Entry[Parts.Length, Dirs.Length];

            t[0, 0] = new Entry(1.005f, 0f, 0f);
            t[0, 1] = new Entry(1.020f, -1f, 0f);
            t[0, 2] = new Entry(1.000f, 0f, 0f);

            t[1, 0] = new Entry(1.000f, 1f, 21f);
            t[1, 1] = new Entry(1.000f, 8f, 20f);
            t[1, 2] = new Entry(1.000f, 0f, 0f);

            t[2, 0] = new Entry(1.015f, -1f, 0f);
            t[2, 1] = new Entry(1.000f, 0f, 0f);
            t[2, 2] = new Entry(1.000f, 0f, 0f);

            t[3, 0] = new Entry(1.000f, 0f, 0f);
            t[3, 1] = new Entry(1.000f, 0f, 0f);
            t[3, 2] = new Entry(1.000f, 0f, 0f);

            t[4, 0] = new Entry(1.000f, 0f, 0f);
            t[4, 1] = new Entry(1.000f, 6f, 6f);
            t[4, 2] = new Entry(1.000f, 0f, 0f);
            return t;
        }

        public static Entry? Lookup(string part, string dir)
        {
            int p = Array.IndexOf(Parts, part);
            int d = Array.IndexOf(Dirs, dir);
            if (p < 0 || d < 0)
            {
                return null;
            }
            return Table[p, d];
        }

        public static string Describe()
        {
            List<string> lines = new List<string>();
            for (int p = 0; p < Parts.Length; p++)
            {
                for (int d = 0; d < Dirs.Length; d++)
                {
                    lines.Add(Parts[p] + "." + Dirs[d] + " = " + Table[p, d]);
                }
            }
            return string.Join("; ", lines.ToArray());
        }

        public static string DirOf(Rot4 facing)
        {
            if (facing == Rot4.North)
            {
                return "north";
            }
            if (facing == Rot4.East || facing == Rot4.West)
            {
                return "east";
            }
            return "south";
        }

        private static readonly ConditionalWeakTable<PawnRenderNode, string> partCache = new();

        public static void ClearCache()
        {
            partCache.Clear();
        }

        public static string PartOf(PawnRenderNode node)
        {
            if (node == null)
            {
                return null;
            }
            return partCache.GetValue(node, PartOfUncached);
        }

        private static string PartOfUncached(PawnRenderNode node)
        {
            Type t = node.GetType();
            if (t == typeof(PawnRenderNode_Body))
            {
                return "Body";
            }
            if (t == typeof(PawnRenderNode_Head))
            {
                return "Head";
            }
            if (t == typeof(PawnRenderNode_Apparel))
            {
                return "Apparel";
            }

            if (t.Name == "AlienPawnRenderNode_BodyAddon")
            {
                string label = node.Props != null ? node.Props.debugLabel : null;
                if (label != null && label.IndexOf("BackHair", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return "BackHair";
                }
                return "Hair";
            }
            return null;
        }
    }

    [HarmonyPatch(typeof(PawnRenderNode), "GetTransform")]
    public static class Patch_PawnRenderNode_GetTransform_Calibration
    {

        public static bool Enabled = true;

        public static void Postfix(PawnRenderNode __instance, PawnDrawParms parms,
            ref Vector3 offset, ref Vector3 scale)
        {
            if (!Enabled)
            {
                return;
            }
            try
            {
                Pawn pawn = parms.pawn;
                if (__instance == null || pawn == null || pawn.def == null)
                {
                    return;
                }
                if (!MuelsyseCalibration.IsTarget(pawn))
                {
                    return;
                }
                string part = MuelsyseCalibration.PartOf(__instance);
                if (part == null)
                {
                    return;
                }
                MuelsyseCalibration.Entry? found =
                    MuelsyseCalibration.Lookup(part, MuelsyseCalibration.DirOf(parms.facing));
                if (!found.HasValue)
                {
                    return;
                }
                MuelsyseCalibration.Entry e = found.Value;
                if (e.IsIdentity)
                {
                    return;
                }

                float signX = (parms.facing == Rot4.West) ? -1f : 1f;
                scale.x *= e.scale;
                scale.z *= e.scale;

                offset.x += signX * e.dx / MuelsyseCalibration.PxPerUnit;
                offset.z -= e.dy / MuelsyseCalibration.PxPerUnit;
            }
            catch (Exception ex)
            {
                Log.ErrorOnce("[Muelsyse] GetTransform calibration postfix: " + ex, 9812301);
            }
        }
    }
}
