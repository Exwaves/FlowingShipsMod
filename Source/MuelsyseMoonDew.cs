using UnityEngine;
using Verse;

namespace Muelsyse
{
    [StaticConstructorOnStartup]
    internal static class MuelsyseMoonDew
    {
        internal const int Frames = 192, LoopTicks = GenTicks.TicksPerRealSecond * 8;
        private const int Columns = 4, Rows = 4, PerSheet = Columns * Rows;
        private const int Width = 416, Height = 208, CropTop = 160, Inset = 6;
        private const float Unit = 3f / Width;
        private const float Center = .12f + (Width / 2 - CropTop - Height / 2) * Unit;
        private static readonly Material[] sheets = new Material[Frames / PerSheet];
        private static readonly Mesh[] windows = new Mesh[2 * PerSheet];
        private static readonly Vector3 size = new Vector3((Width - 2 * Inset) * Unit, 1f, (Height - 2 * Inset) * Unit);

        private static Mesh Window(int slot)
        {
            Mesh mesh = windows[slot];
            if (mesh is not null) return mesh;
            int pose = slot / 2;
            int x = pose % Columns * Width;
            int y = (2 * (pose / Columns) + (slot & 1)) * Height;
            const float w = Width * Columns, h = Height * Rows * 2;
            float left = (x + Inset) / w, right = (x + Width - Inset) / w;
            float top = 1f - (y + Inset) / h, bottom = 1f - (y + Height - Inset) / h;
            mesh = MeshMakerPlanes.NewPlaneMesh(1f);
            mesh.uv = new[] { new Vector2(left, bottom), new Vector2(left, top),
                new Vector2(right, top), new Vector2(right, bottom) };
            return windows[slot] = mesh;
        }

        internal static void Draw(Vector3 feet, int frame, MaterialPropertyBlock properties)
        {
            int page = frame / PerSheet;
            int slot = 2 * (frame % PerSheet);
            Material material = sheets[page] ??= MaterialPool.MatFrom(
                $"Muelsyse/VFX/MoonDew/Moon{page}", ShaderDatabase.TransparentPostLight);
            feet.z += Center;
            var matrix = Matrix4x4.TRS(feet, Quaternion.identity, size);
            for (int layer = 0; layer < 2; layer++)
            {
                matrix.m13 = (layer == 0 ? AltitudeLayer.MoteLow : AltitudeLayer.MoteOverheadLow).AltitudeFor();
                Graphics.DrawMesh(Window(slot + layer), matrix,
                    material, 0, null, 0, properties, castShadows: false, receiveShadows: false, useLightProbes: false);
            }
        }
    }
}
