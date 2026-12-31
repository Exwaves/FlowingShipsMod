using RimWorld;
using System.Runtime.CompilerServices;
using UnityEngine;
using Verse;

namespace Muelsyse
{

    internal sealed class MuelsyseBlink
    {
        private const int Half = 3;
        private const int Closed = 6;
        private const int Duration = 2 * Half + Closed;
        private int next;
        internal readonly MuelsyseMotion Motion = new();
        internal int Remaining(int now) => next - now;
        private int lastTick;
        private int repeatAt;
        private bool second;
        internal int Phase { get; private set; }

        internal void Reset()
        {
            next = repeatAt = lastTick = Phase = 0;
            second = false;
        }

        internal static bool HasVariants(MuelsyseExpression face) => face is
            MuelsyseExpression.Thinking or MuelsyseExpression.Alert or
            MuelsyseExpression.Effort or MuelsyseExpression.Weary or
            MuelsyseExpression.Smile or MuelsyseExpression.Talk or MuelsyseExpression.Blush;

        internal MuelsyseExpression Advance(MuelsyseExpression face, int id, int now)
        {
            if (face != MuelsyseExpression.Neutral && !HasVariants(face))
            {
                Reset();
                return face;
            }
            if (now < lastTick)
                Reset();
            lastTick = now;
            if (next == 0 || now - next >= Duration)
            {
                if (second && now <= repeatAt)
                {
                    next = repeatAt;
                    second = false;
                }
                else
                {
                    uint hash = unchecked((uint)Gen.HashCombineInt(id, now));

                    hash ^= hash >> 16;
                    hash = unchecked(hash * 0x7feb352dU);
                    hash ^= hash >> 15;
                    next = now + 180 + (int)(hash % 151);
                    second = (hash >> 24) < 18;
                    repeatAt = next + Duration + 7;
                }
            }
            int elapsed = now - next;
            Phase = elapsed < 0 ? 0 : elapsed >= Half && elapsed < Half + Closed ? 2 : 1;
            if (face != MuelsyseExpression.Neutral || Phase == 0)
                return face;
            return Phase == 1 ? MuelsyseExpression.BlinkHalf : MuelsyseExpression.BlinkClosed;
        }

        private sealed record Pair(Graphic HalfOpen, Graphic Shut);
        private static readonly ConditionalWeakTable<Graphic, Pair> Variants = new();

        internal static void Prepare(Graphic original, MuelsyseExpression face, string side)
        {
            if (original == null || !HasVariants(face) || Variants.TryGetValue(original, out _))
                return;
            string prefix = "Muelsyse/Heads/Expressions/Blinks/Muelsyse_" + face;
            Graphic Load(string phase)
            {
                string path = prefix + phase + side;
                if (ContentFinder<Texture2D>.Get(path, reportFailure: false) == null)
                {
                    Log.WarningOnce("[Muelsyse] Missing blink frame " + path, GenText.StableStringHash(path));
                    return original;
                }
                return GraphicDatabase.Get<Graphic_Single>(path, original.Shader, original.drawSize, original.color, original.colorTwo);
            }
            Variants.GetValue(original, _ => new Pair(Load("_Half_"), Load("_Closed_")));
        }

        internal Graphic Resolve(Graphic original)
        {
            if (Phase == 0 || original == null || !Variants.TryGetValue(original, out var frames))
                return original;
            return Phase == 1 ? frames.HalfOpen : frames.Shut;
        }
    }
}
