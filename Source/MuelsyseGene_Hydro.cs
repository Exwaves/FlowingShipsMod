using System;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace Muelsyse
{
    public class Gene_Hydro : Gene_Resource, IGeneResourceDrain
    {
        public const float InitialMax = 100f;
        public const float StableLevel = 70f;
        public const float DailyLoss = 5f;
        public const float RainGainPerDay = 100f;
        public const float SwimGainPerDay = 200f;
        public const float DewGainPerHour = 5f;
        public const float ReturnPerSwarm = 5f;
        public const string DehydrationHediffDefName = "Muelsyse_Dehydration";

        internal const int WarnBelow = 5, RearmAt = 10;
        internal const float EmptyThreshold = 0.00001f;
        private int ticksSinceRecheck;
        private bool lowWaterWarned;
        private bool reachedTarget;
        private double remainder;
        private const int EvaporationInterval = GenDate.TicksPerDay / (int)DailyLoss;
        private int dryTicks;
        internal float UnspentExcess => Mathf.Max(0f, Value - StableLevel - dryTicks / (float)EvaporationInterval);

        internal readonly record struct Flow(bool Rain, bool Swimming, bool Walking, bool Condensing, bool Evaporating)
        {
            internal float PerDay => Evaporating ? -DailyLoss :
                (Rain ? RainGainPerDay : 0f) + (Swimming || Walking ? SwimGainPerDay :
                Condensing ? DewGainPerHour * GenDate.HoursPerDay : 0f);
        }

        internal Flow CurrentFlow
        {
            get
            {
                Map map = pawn.Spawned ? pawn.Map : null;
                bool rain = map?.weatherManager?.RainRate > 0f;
                bool swim = map != null && pawn.Swimming;
                bool walk = !swim && map != null && pawn.pather?.MovingNow == true &&
                    MuelsyseWaterWalking.AppliesTo(pawn) && MuelsyseWaterWalking.IsSurfaceWater(pawn.Position, map);
                bool dew = !swim && !walk && map != null && WaterWork.Condensing(pawn);
                return new Flow(rain, swim, walk, dew, Value > StableLevel && !rain && !swim && !walk && !dew);
            }
        }

        internal int AutoTarget => Mathf.Clamp(Mathf.RoundToInt(targetValue), 0, 100);
        internal bool WantsWater => AutoTarget > 0 && Value < AutoTarget &&
            (!reachedTarget || AutoTarget <= StableLevel || Value <= AutoTarget - 5f);

        public override void Reset()
        {
            base.Reset();
            dryTicks = 0;
            targetValue = 0f;
            reachedTarget = false;
            remainder = 0d;
        }

        public override void SetTargetValuePct(float val)
        {
            float next = 5f * Mathf.Round(Mathf.Clamp01(val) * 20f);
            if (next == targetValue) return;
            targetValue = next;
            reachedTarget = Value >= next;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref dryTicks, "muelsyseDryTicks", 0);
            Scribe_Values.Look(ref lowWaterWarned, "muelsyseLowWaterWarned", false);
            bool enabled = AutoTarget > 0;
            Scribe_Values.Look(ref enabled, "muelsyseAutoWater", false);
            Scribe_Values.Look(ref reachedTarget, "muelsyseWaterTopped", false);
            if (Scribe.mode == LoadSaveMode.LoadingVars && !enabled) targetValue = 0f;
        }

        public Gene_Resource Resource => this;
        public Pawn Pawn => pawn;
        public bool CanOffset => Active && pawn != null && !pawn.Deathresting;
        public float ResourceLossPerDay => CurrentFlow.Evaporating ? DailyLoss : 0f;
        public string DisplayLabel => Label + " (" + "Gene".Translate() + ")";
        public override float InitialResourceMax => InitialMax;
        public override float MinLevelForAlert => WarnBelow;
        public override float MaxLevelOffset => 0f;
        protected override Color BarColor => new ColorInt(46, 128, 186).ToColor;
        protected override Color BarHighlightColor => new ColorInt(96, 178, 224).ToColor;
        public override int PostProcessValue(float value) => Mathf.FloorToInt(value);
        public override float Value
        {
            get => base.Value;
            set
            {
                base.Value = value;
                if (base.Value <= StableLevel) dryTicks = 0;
                remainder = 0d;
                if (value < targetValue) reachedTarget = false;
            }
        }

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!Active || pawn == null) return;
            Flow flow = CurrentFlow;
            float rate = flow.PerDay;
            bool empty = Value <= EmptyThreshold;
            if (rate < 0f)
            {
                long elapsed = (long)dryTicks + delta;
                if (elapsed >= (Value - StableLevel) * EvaporationInterval)
                {
                    base.Value = StableLevel;
                    dryTicks = 0;
                    remainder = 0d;
                }
                else
                {
                    base.Value -= elapsed / EvaporationInterval;
                    dryTicks = (int)(elapsed % EvaporationInterval);
                }
            }
            else if (rate > 0f)
            {
                double amount = Value + remainder + (double)rate * delta / GenDate.TicksPerDay;
                float cap = Max;
                if (!flow.Rain && (flow.Condensing || flow.Swimming))
                {
                    float goal = WaterWork.Goal(pawn.CurJob, this);
                    if (goal > 0f && goal >= Value) cap = goal;
                }
                amount = Math.Min(cap, amount);
                base.Value = (float)amount;
                remainder = amount - base.Value;
            }
            else dryTicks = 0;
            if (targetValue > 0f && Value >= targetValue) reachedTarget = true;
            ticksSinceRecheck += delta;
            if (ticksSinceRecheck >= 60 || empty != (Value <= EmptyThreshold))
            {
                ticksSinceRecheck = 0;
                SyncDehydrationHediff();
                CheckLowWater(rate);
            }
        }

        internal void ReturnWater()
        {
            Value = Mathf.Min(Max, Value + ReturnPerSwarm);
            SyncDehydrationHediff();
        }

        private int nextSearch;
        internal bool TryStartSearch()
        {
            int now = GenTicks.TicksGame;
            if (now < nextSearch) return false;
            nextSearch = now + 250;
            return true;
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

            if (lowWaterWarned || Value > WarnBelow || perDay > 0f || pawn.Dead ||
                pawn.Faction != Faction.OfPlayer || MuelsyseMod.Settings?.warnLowWater == false ||
                (!pawn.SpawnedOrAnyParentSpawned && !pawn.IsInCaravan()))
                return;

            lowWaterWarned = true;
            string message = Value <= EmptyThreshold
                ? "Muelsyse_WaterDryMessage".Translate(pawn.LabelShortCap).Resolve()
                : "Muelsyse_WaterLowMessage".Translate(pawn.LabelShortCap, Value.ToString("0.#")).Resolve();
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
