using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace Muelsyse
{

    public class Gene_Hydro : Gene_Resource, IGeneResourceDrain
    {
        public const float DailyLoss = 5f;
        public const float RainGainPerDay = 100f;
        public const float SwimGainPerDay = 200f;

        public const string DehydrationHediffDefName = "Muelsyse_Dehydration";

        public const float InitialMax = 100f;

        private const int RecheckIntervalTicks = 60;

        internal const int WarnBelow = 5;
        internal const int RearmAt = 10;
        internal const float EmptyThreshold = 0.001f;

        private int ticksSinceRecheck;
        private bool lowWaterWarned;

        internal readonly record struct Flow(bool Rain, bool Swimming, bool Walking)
        {
            internal float PerDay => -DailyLoss + (Rain ? RainGainPerDay : 0f) +
                (Swimming || Walking ? SwimGainPerDay : 0f);
        }

        internal Flow CurrentFlow
        {
            get
            {
                Map map = pawn.Spawned ? pawn.Map : null;
                bool swimming = pawn.Swimming;
                return new Flow(map?.weatherManager?.RainRate > 0f, swimming,
                    !swimming && map != null && pawn.pather?.MovingNow == true &&
                    MuelsyseWaterWalking.AppliesTo(pawn) && MuelsyseWaterWalking.IsSurfaceWater(pawn.Position, map));
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref lowWaterWarned, "muelsyseLowWaterWarned", false);
        }

        public Gene_Resource Resource => this;

        public Pawn Pawn => pawn;

        public bool CanOffset => Active && pawn != null && !pawn.Deathresting;

        public float ResourceLossPerDay => DailyLoss;

        public string DisplayLabel => Label + " (" + "Gene".Translate() + ")";

        public override float InitialResourceMax => InitialMax;

        public override float MinLevelForAlert => WarnBelow;

        public override float MaxLevelOffset => 0f;

        protected override Color BarColor => new ColorInt(46, 128, 186).ToColor;

        protected override Color BarHighlightColor => new ColorInt(96, 178, 224).ToColor;

        public override int PostProcessValue(float value) => Mathf.RoundToInt(value);

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);

            if (!Active || pawn == null)
            {
                return;
            }

            float perDay = CurrentFlow.PerDay;
            Value += perDay * delta / GenDate.TicksPerDay;

            ticksSinceRecheck += delta;
            if (ticksSinceRecheck >= RecheckIntervalTicks)
            {
                ticksSinceRecheck = 0;
                SyncDehydrationHediff();
                CheckLowWater(perDay);
            }
        }

        internal static string TimeRemaining(float amount, float dailyRate)
        {
            float hours = amount * GenDate.HoursPerDay / dailyRate;
            if (hours >= 2f * GenDate.HoursPerDay)
                return "Muelsyse_HydroDays".Translate((hours / GenDate.HoursPerDay).ToString("0.#")).Resolve();
            return hours < 1f ? "Muelsyse_HydroUnderHour".Translate().Resolve()
                : "Muelsyse_HydroHours".Translate(Mathf.RoundToInt(hours)).Resolve();
        }

        private void CheckLowWater(float perDay)
        {
            if (Value >= RearmAt)
                lowWaterWarned = false;

            if (lowWaterWarned || Value > WarnBelow || perDay >= 0f || pawn.Dead ||
                pawn.Faction != Faction.OfPlayer || MuelsyseMod.Settings?.warnLowWater == false ||
                (!pawn.SpawnedOrAnyParentSpawned && !pawn.IsInCaravan()))
                return;

            lowWaterWarned = true;
            string message = Value <= EmptyThreshold
                ? "Muelsyse_WaterDryMessage".Translate(pawn.LabelShortCap).Resolve()
                : "Muelsyse_WaterLowMessage".Translate(pawn.LabelShortCap, TimeRemaining(Value, -perDay)).Resolve();
            Messages.Message(message, pawn, MessageTypeDefOf.NeutralEvent, historical: false);
        }

        public bool TryConsume(float amount)
        {
            if (amount <= 0f)
            {
                return true;
            }
            if (Value < amount)
            {
                return false;
            }
            Value = Value - amount;
            SyncDehydrationHediff();
            return true;
        }

        private void SyncDehydrationHediff()
        {
            Pawn self = pawn;
            if (self == null || self.health == null || self.health.hediffSet == null)
            {
                return;
            }

            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail(DehydrationHediffDefName);
            if (def == null)
            {
                return;
            }

            bool shouldHave = Value <= EmptyThreshold;
            Hediff existing = self.health.hediffSet.GetFirstHediffOfDef(def);

            if (shouldHave)
            {
                if (existing == null)
                {
                    self.health.AddHediff(def, null, null, null);
                }
            }
            else if (existing != null)
            {
                self.health.RemoveHediff(existing);
            }
        }
    }
}
