using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace Muelsyse
{

    [StaticConstructorOnStartup]
    public sealed class MuelsyseCloneSkillVfx : MapComponent
    {
        private const int HealLifetime = MuelsyseEcoCouplingVfx.HealFrames * MuelsyseEcoCouplingVfx.FrameTicks;
        private const int TransitionLifetime = 42;
        private const int FrameTicks = 2, WaveFrames = 54, StunFrames = 16, ReflowFrames = 39;
        private const int SurgeLifetime = WaveFrames * FrameTicks, StunLifetime = 48 * FrameTicks;
        private const int MaxSurges = 32;
        private static readonly Material[] waveFrames = new Material[WaveFrames];
        private static readonly Material[] stunFrames = new Material[StunFrames];
        private static readonly Material[] reflowBack = new Material[ReflowFrames];
        private static readonly Material[] reflowFront = new Material[ReflowFrames];
        private const int RevealAfterTicks = 17, CopyLifetime = 54, ReflowLifetime = ReflowFrames * FrameTicks;
        private const int MaxTransitions = 32, MaxAccents = 64;
        private const string TextureFolder = "Muelsyse/VFX/CloneSkills/";
        private const AltitudeLayer Floor = AltitudeLayer.MoteLow;
        private const AltitudeLayer Air = AltitudeLayer.MoteOverheadLow;
        private const AltitudeLayer Top = AltitudeLayer.MoteOverhead;
        private const float Tau = 2f * Mathf.PI;

        private readonly HashSet<Pawn> coupled = new();
        private readonly Dictionary<Pawn, int> healing = new();
        private readonly List<Pawn> expiredHealing = new();
        private readonly List<Surge> surges = new();
        private readonly List<Transition> transitions = new();
        private readonly List<Accent> accents = new();
        private readonly Predicate<Pawn> absent;
        private readonly record struct Surge(IntVec3 Cell, int StartTick, float Rotation, int Neighbors);
        private readonly record struct Transition(Vector3 Position, int StartTick, Pawn FormingPawn);
        private enum Kind { Stun, Copy, Reflow }
        private readonly record struct Accent(Kind Style, Pawn Target, Pawn Source, int StartTick)
        {
            public int Lifetime => Style switch
            {
                Kind.Stun => StunLifetime,
                Kind.Reflow => ReflowLifetime,
                _ => CopyLifetime
            };
        }

        private Pawn condenser;
        private GameComponent_MuelsyseUnique visualClock;
        private double condenseStarted;

        internal void BeginCondensing(Pawn pawn)
        {
            condenser = pawn;
            visualClock = Current.Game.GetComponent<GameComponent_MuelsyseUnique>();
            int elapsed = Math.Max(0, GenTicks.TicksGame - pawn.CurJob.startTick);
            condenseStarted = visualClock.VisualTicks - elapsed;
        }

        internal void EndCondensing(Pawn pawn)
        {
            if (condenser == pawn) condenser = null;
        }

        private void DrawCondensing(Vector3 feet)
        {
            double age = visualClock.VisualTicks - condenseStarted;
            int frame = (int)((age % MuelsyseMoonDew.LoopTicks) * MuelsyseMoonDew.Frames / MuelsyseMoonDew.LoopTicks);
            MaterialPropertyBlock fade = null;
            if (age < 24.0)
            {
                fade = properties ??= new MaterialPropertyBlock();
                fade.SetColor(ShaderPropertyIDs.Color, new Color(1f, 1f, 1f, Ramp((float)age / 24f)));
            }
            MuelsyseMoonDew.Draw(feet, frame, fade);
        }

        private MaterialPropertyBlock properties;
        private Material pearl;
        private Material spiral, wake, glimmer, fracture, mirror;

        public MuelsyseCloneSkillVfx(Map map) : base(map) => absent = pawn => !Present(pawn);
        internal void Track(Pawn pawn) => coupled.Add(pawn);
        internal void Untrack(Pawn pawn) => coupled.Remove(pawn);
        internal void PlayHealing(Pawn pawn) => healing[pawn] = GenTicks.TicksGame;
        internal void PlayStun(Pawn pawn) => Start(Kind.Stun, pawn);
        internal void PlayCopy(Pawn pawn, Pawn source) => Start(Kind.Copy, pawn, source);
        internal void PlayReflow(Pawn pawn) => Start(Kind.Reflow, pawn);
        private void Start(Kind style, Pawn target, Pawn source = null)
        {
            if (accents.Count >= MaxAccents) accents.RemoveAt(0);
            accents.Add(new Accent(style, target, source, GenTicks.TicksGame));
        }
        internal void PlaySurge(Pawn pawn)
        {

            int now = GenTicks.TicksGame;
            int neighbors = 0;
            if (surges.Count >= MaxSurges) surges.RemoveAt(0);
            for (int i = surges.Count - 1; i >= 0 && surges[i].StartTick == now; --i)
            {
                var pulse = surges[i];
                if (pawn.Position.DistanceToSquared(pulse.Cell) > 25) continue;
                surges[i] = pulse with { Neighbors = pulse.Neighbors + 1 };
                neighbors++;
            }
            float rotation = neighbors switch { 0 => 0f, 1 => 13f, 2 => -11f, 3 => 22f, _ => -19f };
            surges.Add(new Surge(pawn.Position, now, rotation, neighbors));
        }

        internal void PlayTransition(Vector3 position, Pawn formingPawn = null)
        {
            if (transitions.Count >= MaxTransitions) transitions.RemoveAt(0);
            transitions.Add(new Transition(position, GenTicks.TicksGame, formingPawn));
        }

        internal bool IsForming(Pawn pawn)
        {
            if (transitions.Count == 0) return false;
            int tick = GenTicks.TicksGame;
            foreach (Transition tr in transitions)
                if (tr.FormingPawn == pawn && tick - tr.StartTick < RevealAfterTicks) return true;
            return false;
        }

        private bool Present(Pawn pawn) => pawn != null && pawn.Spawned && !pawn.Dead && pawn.Map == map;
        private bool Visible(IntVec3 c, CellRect view) => view.Contains(c) && c.InBounds(map) && !c.Fogged(map);
        private bool Visible(Pawn pawn, CellRect view) => Present(pawn) && Visible(pawn.Position, view);
        private bool Empty => coupled.Count == 0 && healing.Count == 0 && surges.Count == 0 &&
                              transitions.Count == 0 && accents.Count == 0;
        public override void MapComponentTick()
        {
            if (Empty) return;
            if (coupled.Count != 0) coupled.RemoveWhere(absent);
            int now = GenTicks.TicksGame;
            expiredHealing.Clear();
            foreach (var pair in healing)
                if (now - pair.Value >= HealLifetime || !Present(pair.Key)) expiredHealing.Add(pair.Key);
            foreach (Pawn pawn in expiredHealing) healing.Remove(pawn);
            int n = 0;
            while (n < surges.Count && now - surges[n].StartTick >= SurgeLifetime) n++;
            if (n > 0) surges.RemoveRange(0, n);
            for (int i = transitions.Count - 1; i >= 0; --i)
            {
                var tr = transitions[i];
                if (now - tr.StartTick >= TransitionLifetime || tr.FormingPawn != null && !Present(tr.FormingPawn))
                    transitions.RemoveAt(i);
            }
            for (int i = accents.Count - 1; i >= 0; --i)
            {
                var a = accents[i];
                if (now - a.StartTick >= a.Lifetime || !Present(a)) accents.RemoveAt(i);
            }
        }

        private bool Present(Accent a) => a.Style == Kind.Reflow
            ? !a.Target.Dead && a.Target.SpawnedOrAnyParentSpawned && a.Target.MapHeld == map
            : Present(a.Target);

        public override void MapComponentDraw()
        {
            if (map != Find.CurrentMap) return;
            if (condenser != null)
            {
                if (!Present(condenser) || !WaterWork.Condensing(condenser)) condenser = null;
                else if (Visible(condenser.Position, Find.CameraDriver.CurrentViewRect.ExpandedBy(2)))
                    DrawCondensing(condenser.DrawPos);
            }
            if (Empty) return;
            properties ??= new MaterialPropertyBlock();
            int tick = GenTicks.TicksGame;
            CellRect view = Find.CameraDriver.CurrentViewRect.ExpandedBy(4);
            foreach (Pawn pawn in coupled)
            {
                if (!Visible(pawn, view)) continue;
                Vector3 feet = pawn.DrawPos;
                float scale = CouplingScale(pawn, feet, view);
                int frame = MuelsyseEcoCouplingVfx.Phase(pawn.thingIDNumber, tick);
                MuelsyseEcoCouplingVfx.Draw(feet, scale, frame, properties);
            }

            foreach (var pair in healing)
            {
                int age = tick - pair.Value;
                if ((uint)age >= HealLifetime || !Visible(pair.Key, view)) continue;
                Vector3 feet = pair.Key.DrawPos;
                MuelsyseEcoCouplingVfx.Draw(feet, CouplingScale(pair.Key, feet, view),
                    MuelsyseEcoCouplingVfx.LoopFrames + age / MuelsyseEcoCouplingVfx.FrameTicks, properties);
            }
            if (accents.Count == 0 && surges.Count == 0 && transitions.Count == 0) return;
            EnsureMaterials();
            foreach (var a in accents)
            {
                int age = tick - a.StartTick;
                if (age < 0 || age >= a.Lifetime || !Present(a) || !Visible(a.Target.PositionHeld, view)) continue;
                var at = a.Target.Spawned ? a.Target.DrawPos : a.Target.PositionHeld.ToVector3Shifted();
                switch (a.Style)
                {
                    case Kind.Reflow:
                        DrawReflow(at, age, a.Target.Downed);
                        break;
                    case Kind.Stun:
                        if (a.Target.stances?.stunner?.Stunned == true) DrawStun(at, age);
                        break;
                    case Kind.Copy:
                        if (Visible(a.Source, view) && a.Source.Position.DistanceToSquared(a.Target.Position) <= 16)
                            DrawCopy(a.Source.DrawPos, at, age);
                        break;
                }
            }
            foreach (var s in surges)
            {
                int age = tick - s.StartTick;
                if (age >= 0 && age < SurgeLifetime && Visible(s.Cell, view))
                    DrawSurge(s, age);
            }
            foreach (var tr in transitions)
            {
                int age = tick - tr.StartTick;
                if (age < 0 || age >= TransitionLifetime || !Visible(tr.Position.ToIntVec3(), view)) continue;

                float seed = tr.Position.x * 1.73f + tr.Position.z * 2.13f + tr.StartTick % 43;
                if (tr.FormingPawn == null) DrawDeparture(tr.Position, age, seed);
                else if (Visible(tr.FormingPawn, view)) DrawArrival(tr.Position, age, seed);
            }
        }

        private static float Ramp(float x) => Mathf.Clamp01(x);
        private static float Ease(float x) { float y = 1f - Ramp(x); return 1f - y * y * y; }
        private static float Bell(float t) => Mathf.Sin(Mathf.PI * Ramp(t));
        private static Vector3 At(Vector3 p, float dx, float dz) => new Vector3(p.x + dx, p.y, p.z + dz);
        private static Vector3 Radial(Vector3 p, float angle, float r, float depth, float dz = 0f)
            => At(p, r * Mathf.Cos(angle), dz + r * depth * Mathf.Sin(angle));

        private void DrawArrival(Vector3 p, int age, float seed)
        {
            float t = Ramp(age / (float)RevealAfterTicks);
            float outT = Ramp((age - RevealAfterTicks + 1) / (float)(TransitionLifetime - RevealAfterTicks + 1));
            float fade = (1f - outT) * (1f - outT);
            float size = 2.42f - 1.58f * t + 1.72f * Ease(outT);
            Draw(wake, p, Floor, size, size * .61f, 0, (.55f + .43f * t) * fade);
            if (age <= RevealAfterTicks)
            {
                for (int i = 0; i < 6; i++)
                {
                    float a = seed + Tau * i / 6f + 2.1f * t;
                    float w = .24f - .11f * t;
                    var tip = Radial(p, a, (1f - t) * 1.04f, .65f, .1f + .42f * t);
                    Draw(pearl, tip, Air, w, 1.5f * w, 126f - a * Mathf.Rad2Deg, .98f);
                }
                Draw(pearl, At(p, 0, .15f + .38f * t), Air, .19f + .53f * t, .25f + .77f * t, 0, t);
            }
            float rise = Ease((age - 4) / 15f);
            Draw(spiral, At(p, 0, .07f + .40f * rise + outT * .52f), Air,
                1.2f + .64f * outT, .15f + 1.56f * rise, -14 + 22 * t, rise * fade);
            if (age < 12) return;
            var center = At(p, 0, .42f);
            float crest = Bell((age - 12) / 14f);
            Draw(glimmer, center, Top, 1.36f, 1.94f, 12, .89f * crest);
            Scatter(center, seed, outT, 5, .85f, .21f);
        }

        private void DrawDeparture(Vector3 p, int age, float seed)
        {
            float t = age / (float)TransitionLifetime, r = Ease(t), fade = (1f - t) * (1f - t);
            float size = .62f + 2.24f * r;
            Scatter(At(p, 0, .31f), seed + .24f, t, 5, 1.29f, .23f);
            Draw(wake, p, Floor, size, .58f * size, 0, 1f - t);
            Draw(glimmer, At(p, 0, .37f), Air, 1.75f, 2.12f, -15, Ramp(1 - age / 15f));
            Draw(fracture, At(p, 0, .24f), Air, size, .92f * size, seed * 10, .98f * Ramp(1 - age / 19f));
            for (int i = 0; i < 9; i++)
            {
                float a = seed + i * Tau / 9f;
                float speed = .64f + .17f * (i % 4);
                float lift = (1f - t) * (.21f + t * (1.24f + i % 3 * .9f));
                float w = (.21f + i % 3 * .052f) * (1 - .68f * t);
                Draw(pearl, Radial(p, a, speed * r, .5f, lift), Air, w, w * 1.53f,
                    90f - a * Mathf.Rad2Deg + 132 * t, Ramp((1 - t) * 1.65f));
            }
        }

        private void DrawReflow(Vector3 feet, int age, bool downed)
        {

            int frame = age / FrameTicks;
            Draw(Frame(reflowBack, "Reflow/Back", frame), At(feet, 0, .22f), Floor, 5f, 5f, 0, 1f);
            Draw(Frame(reflowFront, "Reflow/Front", frame), At(feet, 0, downed ? .07f : .22f), Top, 5f, 5f, 0, 1f);
        }

        private float CouplingScale(Pawn pawn, Vector3 feet, CellRect view)
        {
            if (coupled.Count <= 1) return 1f;
            const float full = 1.8f * 1.8f;
            float nearest = full;
            foreach (Pawn other in coupled)
            {
                if (other == pawn || !Visible(other, view) ||
                    other.Position.DistanceToSquared(pawn.Position) > 16) continue;
                Vector3 pos = other.DrawPos;
                float x = feet.x - pos.x, z = feet.z - pos.z;
                nearest = Mathf.Min(nearest, x * x + z * z);
                if (nearest <= 1f) return .83f;
            }
            return Mathf.SmoothStep(.83f, 1f, (nearest - 1f) / (full - 1f));
        }

        private static Material Frame(Material[] cache, string prefix, int index) =>
            cache[index] ??= MaterialPool.MatFrom($"Muelsyse/VFX/{prefix}{index:D2}",
                ShaderDatabase.TransparentPostLight);

        private void DrawSurge(Surge pulse, int age)
        {

            float alpha = pulse.Neighbors switch { 0 => 1f, 1 => .84f, 2 => .74f, _ => .65f };
            Draw(Frame(waveFrames, "Breaker/A", age / FrameTicks), pulse.Cell.ToVector3Shifted(), Floor,
                6.4f, 6.4f, pulse.Rotation, alpha);
        }

        private void Scatter(Vector3 p, float angle, float t, int count, float distance, float size)
        {
            if (t <= 0 || t >= 1) return;
            for (int i = 0; i < count; i++)
            {
                float a = angle + Tau * i / count + .13f * t;
                float w = size * (1 - .65f * t);
                var spark = Radial(p, a, distance * (.76f + .22f * (i % 2)) * Ease(t), .87f, .26f * Bell(t));
                Draw(glimmer, spark, Air, w, w * 1.6f, 20 - 48 * t, Bell(t));
            }
        }

        private void DrawStun(Vector3 p, int age)
        {
            int frame = age / FrameTicks;
            float alpha = Ramp((frame + 1) / 2f) * Ramp((StunLifetime / FrameTicks - frame) / 11f);
            var head = At(p, 0f, .93f + .048f * Mathf.Sin(frame * .28f));
            Draw(Frame(stunFrames, "Breaker/Stun", frame % StunFrames), head, Top, .88f, .42f, 0f, alpha);
        }

        private void DrawCopy(Vector3 from, Vector3 to, int age)
        {
            float t = age / (float)CopyLifetime;
            from = At(from, 0, .29f); to = At(to, 0, .29f);
            Draw(mirror, from, Air, 1.04f, 1.04f, 70 * t, Ramp((27 - age) / 16f));
            for (int i = 0; i < 5; i++)
            {
                float u = Ramp((age - 3 * i) / 25f);
                float height = Bell(u) * (.48f + (i % 2) * .21f);
                var pos = At(Vector3.Lerp(from, to, u), 0, height);
                Draw(i % 2 == 0 ? pearl : glimmer, pos, Top, .23f, .31f, 110 * u, Bell(u));
            }
            float bloom = Ease((age - 14) / 20f), size = .35f + bloom * 1.45f;
            Draw(mirror, to, Air, size, size, -120 * (1 - bloom), bloom * Ramp((CopyLifetime - age) / 16f));
            Draw(glimmer, to, Top, 1.2f, 1.6f, 10, Bell((age - 20) / 22f));
        }

        private void EnsureMaterials()
        {
            if (pearl != null) return;

            static Material Load(string name, bool luminous = true) => MaterialPool.MatFrom(
                TextureFolder + name, luminous ? ShaderDatabase.TransparentPostLight : ShaderDatabase.Transparent);
            pearl = Load("Pearl"); spiral = Load("Helix"); wake = Load("Wake", false); fracture = Load("Break");
            glimmer = Load("Glimmer"); mirror = Load("Mirror");
        }

        private void Draw(Material material, Vector3 position, AltitudeLayer layer, float width,
            float height, float rotation, float opacity)
        {
            if (opacity <= .005f) return;
            position.y = layer.AltitudeFor();
            properties.SetColor(ShaderPropertyIDs.Color, new Color(1f, 1f, 1f, opacity));
            GenDraw.DrawQuad(material, position, Quaternion.AngleAxis(rotation, Vector3.up),
                new Vector3(width, 1f, height), properties);
        }
    }
}
