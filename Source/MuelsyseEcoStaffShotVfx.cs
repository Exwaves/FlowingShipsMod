using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Muelsyse
{
    [HarmonyPatch(typeof(EquipmentUtility), nameof(EquipmentUtility.Recoil))]
    internal static class Patch_EcoStaffRecoil
    {
        private const int ShakeTicks = 12;

        private static void Postfix(ThingDef weaponDef, Verb_LaunchProjectile shootVerb, float aimAngle,
            ref Vector3 drawOffset, ref float angleOffset)
        {
            if (shootVerb == null || MuelsyseEcoStaff.TierOf(weaponDef) == 0 || Current.Game == null)
                return;

            int age = GenTicks.TicksGame - shootVerb.LastShotTick;
            if (age < 0 || age >= ShakeTicks)
                return;

            float remaining = 1f - age / (float)ShakeTicks;
            float envelope = remaining * remaining;
            float sway = Mathf.Cos(age * 1.32f) * envelope;
            drawOffset += new Vector3(0.028f * sway, 0f, -0.039f * envelope).RotatedBy(aimAngle);
            angleOffset += 3.1f * sway;
        }
    }

    [StaticConstructorOnStartup]
    public sealed class Graphic_EcoBoltStarOrbit : Graphic_Single
    {
        private const float CoreOffset = 0.275f;
        private static readonly Material[] flight = new Material[16];

        internal static int Tier(ThingDef def) => def?.defName switch
        {
            "Muelsyse_EcoBoltTierOne" => 1,
            "Muelsyse_EcoBoltTierTwo" => 2,
            "Muelsyse_EcoBoltTierThree" => 3,
            _ => 0
        };

        internal static Material Frame(Material[] frames, string kind, int index) =>
            frames[index] ??= MaterialPool.MatFrom($"Muelsyse/VFX/StarOrbit/{kind}{index:D2}",
                ShaderDatabase.TransparentPostLight);

        public override void DrawWorker(Vector3 loc, Rot4 rot, ThingDef thingDef, Thing thing, float extraRotation)
        {
            int tier = Tier(thingDef);
            if (tier == 0 || thing is not Projectile shot || !shot.Spawned)
            {
                base.DrawWorker(loc, rot, thingDef, thing, extraRotation);
                return;
            }
            Map map = shot.Map;
            if (map != Find.CurrentMap || !shot.Position.InBounds(map) || shot.Position.Fogged(map))
                return;

            int age = Mathf.Max(0, GenTicks.TicksGame - shot.TickSpawned);
            float width = 2.48f + .16f * (tier - 1);
            var heading = Quaternion.AngleAxis(extraRotation - 90f, Vector3.up);
            var center = loc - heading * Vector3.right * (CoreOffset * width);
            center.y = AltitudeLayer.MoteOverhead.AltitudeFor();
            GenDraw.DrawQuad(Frame(flight, "Flight", age % flight.Length), center, heading,
                new Vector3(width, 1f, width * .5f));
        }
    }

    [HarmonyPatch(typeof(Bullet), "Impact", new[] { typeof(Thing), typeof(bool) })]
    internal static class Patch_EcoBoltImpact
    {

        private static void Prefix(Bullet __instance, Thing hitThing, bool blockedByShield,
            out (Map Map, Vector3 Position, int Tier, bool Hit, float Angle) __state)
        {
            __state = default;
            int tier = Graphic_EcoBoltStarOrbit.Tier(__instance.def);
            if (tier == 0) return;
            bool hit = hitThing != null || blockedByShield;
            __state = (__instance.Map, __instance.ExactPosition, tier, hit,
                hit ? __instance.ExactRotation.eulerAngles.y - 90f : 0f);
        }

        private static void Postfix(bool __runOriginal,
            (Map Map, Vector3 Position, int Tier, bool Hit, float Angle) __state)
        {
            if (__runOriginal && __state.Map != null)
                __state.Map.GetComponent<MuelsyseEcoStaffShotVfx>().Play(
                    __state.Position, __state.Hit, __state.Tier, __state.Angle);
        }
    }

    [StaticConstructorOnStartup]
    public sealed class MuelsyseEcoStaffShotVfx : MapComponent
    {
        private const int Capacity = 48;
        private static readonly Material[] hits = new Material[30];
        private static readonly Material[] splashes = new Material[26];
        private readonly List<Burst> active = new();
        private MaterialPropertyBlock properties;

        private readonly record struct Burst(Vector3 Position, int Started, bool Hit, float Width, float Angle)
        {
            public int Lifetime => Hit ? hits.Length : splashes.Length;
        }

        public MuelsyseEcoStaffShotVfx(Map map) : base(map) { }

        internal void Play(Vector3 position, bool hit, int tier, float angle)
        {
            if (active.Count >= Capacity)
                active.RemoveAt(0);
            active.Add(new Burst(position, GenTicks.TicksGame, hit, 2.6f + .1f * (tier - 1), angle));
        }

        public override void MapComponentTick()
        {
            if (active.Count == 0) return;
            int now = GenTicks.TicksGame;

            for (int i = active.Count - 1; i >= 0; i--)
                if (now - active[i].Started >= active[i].Lifetime)
                    active.RemoveAt(i);
        }

        public override void MapComponentDraw()
        {
            if (active.Count == 0 || map != Find.CurrentMap) return;
            properties ??= new MaterialPropertyBlock();
            int now = GenTicks.TicksGame;
            CellRect view = Find.CameraDriver.CurrentViewRect.ExpandedBy(2);
            foreach (Burst burst in active)
            {
                var pos = burst.Position;
                var cell = pos.ToIntVec3();
                int age = now - burst.Started;
                if (age < 0 || age >= burst.Lifetime || !view.Contains(cell) || !cell.InBounds(map) || cell.Fogged(map))
                    continue;

                var material = burst.Hit
                    ? Graphic_EcoBoltStarOrbit.Frame(hits, "Hit", age)
                    : Graphic_EcoBoltStarOrbit.Frame(splashes, "Ground", age);

                float opacity = burst.Hit ? Mathf.Lerp(.98f, .70f, (age - 3) / 8f) : 1f;
                pos.y = (burst.Hit ? AltitudeLayer.MoteOverhead : AltitudeLayer.MoteLow).AltitudeFor();
                properties.SetColor(ShaderPropertyIDs.Color, new Color(1f, 1f, 1f, opacity));
                GenDraw.DrawQuad(material, pos, Quaternion.AngleAxis(burst.Angle, Vector3.up),
                    new Vector3(burst.Width, 1f, burst.Width), properties);
            }
        }
    }
}
