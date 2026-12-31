using UnityEngine;
using Verse;

namespace Muelsyse
{

    [StaticConstructorOnStartup]
    internal static class MuelsyseEcoCouplingVfx
    {
        internal const int LoopFrames = 120, HealFrames = 17, FrameTicks = 2;
        private const int PosesPerSheet = 20, Columns = 5, CellWidth = 352, CellHeight = 256;
        private const int Inset = 8;
        private const float Pixel = 3f / 512f;
        private static readonly Material[] sheets = new Material[7];
        private static readonly Mesh[] windows = new Mesh[2 * PosesPerSheet];

        internal static int Phase(int id, int tick) =>
            (int)(((uint)tick / FrameTicks + (uint)id % LoopFrames * 47) % LoopFrames);

        private static Mesh Window(int slot)
        {
            if (windows[slot] != null) return windows[slot];
            int pose = slot / 2;
            int x = pose % Columns * CellWidth;
            int y = (2 * (pose / Columns) + (slot & 1)) * CellHeight;
            const float width = Columns * CellWidth, height = 2 * (PosesPerSheet / Columns) * CellHeight;
            float left = (x + Inset) / width, right = (x + CellWidth - Inset) / width;
            float top = 1f - (y + Inset) / height, bottom = 1f - (y + CellHeight - Inset) / height;
            Mesh quad = MeshMakerPlanes.NewPlaneMesh(1f);
            quad.uv = new[] { new Vector2(left, bottom), new Vector2(left, top),
                new Vector2(right, top), new Vector2(right, bottom) };
            windows[slot] = quad;
            return quad;
        }

        internal static void Draw(Vector3 feet, float scale, int frame, MaterialPropertyBlock properties)
        {
            int page = frame / PosesPerSheet;
            int slot = 2 * (frame % PosesPerSheet);
            Material material = sheets[page] ??= MaterialPool.MatFrom(
                $"Muelsyse/VFX/StarDew/Dew{page}", ShaderDatabase.TransparentPostLight);

            float unit = scale * Pixel;
            float pivot = feet.z + .18f - .68f * (1f - scale);
            Vector3 size = new Vector3((CellWidth - 2 * Inset) * unit, 1f, (CellHeight - 2 * Inset) * unit);
            properties.SetColor(ShaderPropertyIDs.Color, Color.white);
            for (int layer = 0; layer < 2; layer++)
            {

                int cropTop = layer == 0 && frame < LoopFrames ? 188 : 208;
                feet.z = pivot + (256 - cropTop - CellHeight / 2) * unit;
                feet.y = (layer == 0 ? AltitudeLayer.MoteLow : AltitudeLayer.MoteOverheadLow).AltitudeFor();
                Graphics.DrawMesh(Window(slot + layer), Matrix4x4.TRS(feet, Quaternion.identity, size),
                    material, 0, null, 0, properties, castShadows: true, receiveShadows: true, useLightProbes: false);
            }
        }
    }
}
