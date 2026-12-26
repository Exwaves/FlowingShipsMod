using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Muelsyse
{
    public enum MuelsyseExpression
    {
        Neutral,
        BlinkHalf,
        BlinkClosed,
        Sleep,
        Pain,
        Focus,
        Alert,
        Battle,
        Effort,
        Thinking,
        Bite,
        Chew,
        Smile,
        Talk,
        Blush,
        Weary
    }

    public class CompProperties_MuelsyseExpressions : CompProperties
    {
        public CompProperties_MuelsyseExpressions()
        {
            compClass = typeof(CompMuelsyseExpressions);
        }
    }

    public class CompMuelsyseExpressions : ThingComp
    {
        private const int BlinkHalfTicks = 3;
        private const int BlinkClosedTicks = 6;
        private const int BlinkDuration = 2 * BlinkHalfTicks + BlinkClosedTicks;
        private const int PainTicks = 90;
        private const int FocusTicks = 60;
        private const int ThoughtCheckInterval = 60;

        internal static readonly MuelsyseExpression[] Library = Enum.GetValues<MuelsyseExpression>();
        private static readonly Rot4[] ExpressionFacings = { Rot4.South, Rot4.East, Rot4.West };
        private static readonly HashSet<string> EmbarrassingThoughts = new(StringComparer.Ordinal)
        {
            "Naked",
            "GroinUncovered_Disapproved_Male", "GroinUncovered_Disapproved_Female",
            "GroinOrChestUncovered_Disapproved_Male", "GroinOrChestUncovered_Disapproved_Female",
            "GroinChestOrHairUncovered_Disapproved_Male", "GroinChestOrHairUncovered_Disapproved_Female",
            "GroinChestHairOrFaceUncovered_Disapproved_Male", "GroinChestHairOrFaceUncovered_Disapproved_Female"
        };

        private readonly List<Thought> currentThoughts = new();
        private int nextBlinkTick;
        private int painUntil;
        private int focusUntil;
        private int nextThoughtCheck;
        private bool embarrassed;
        private Job lastJob;
        private int lastToilIndex;
        private int toilStarted;
        private Pawn Pawn => (Pawn)parent;

        public MuelsyseExpression Current { get; private set; }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            ResetTransientState();
            CompTick();
        }

        public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
        {
            ResetTransientState();
            SetExpression(MuelsyseExpression.Neutral);
        }

        public override void CompTick()
        {
            if (!Pawn.Spawned || Pawn.Dead)
                return;

            SetExpression(AutomaticExpression(GenTicks.TicksGame));
        }

        public override void PostPostApplyDamage(DamageInfo dinfo, float totalDamageDealt)
        {
            if (Pawn.Spawned && !Pawn.Dead && totalDamageDealt > 0f)
                painUntil = GenTicks.TicksGame + PainTicks;
        }

        internal static void NotifyCast(Pawn caster)
        {
            if (MuelsyseIdentity.IsMuelsyse(caster) &&
                caster.GetComp<CompMuelsyseExpressions>() is { } expressions)
            {
                expressions.focusUntil = GenTicks.TicksGame + FocusTicks;
                expressions.CompTick();
            }
        }

        private MuelsyseExpression AutomaticExpression(int now)
        {
            if (!Pawn.Awake())
                return HoldExpression(MuelsyseExpression.Sleep);
            if (now < painUntil || Pawn.Downed || Pawn.health.hediffSet.PainTotal >= 0.35f)
                return HoldExpression(MuelsyseExpression.Pain);
            if (now < focusUntil || WarmingUpStaffOrAbility())
                return HoldExpression(MuelsyseExpression.Focus);

            MuelsyseExpression activity = ActivityExpression(now);
            if (activity != MuelsyseExpression.Neutral)
                return HoldExpression(activity);

            if (nextBlinkTick == 0 || now >= nextBlinkTick + BlinkDuration)
            {

                uint hash = unchecked((uint)Gen.HashCombineInt(Pawn.thingIDNumber, now));
                nextBlinkTick = now + 160 + (int)(hash % 151);
            }
            int elapsed = now - nextBlinkTick;
            if (elapsed < 0)
                return MuelsyseExpression.Neutral;
            return elapsed >= BlinkHalfTicks && elapsed < BlinkHalfTicks + BlinkClosedTicks
                ? MuelsyseExpression.BlinkClosed
                : MuelsyseExpression.BlinkHalf;
        }

        private MuelsyseExpression ActivityExpression(int now)
        {
            var mood = Pawn.needs?.mood;
            if (now >= nextThoughtCheck)
            {
                nextThoughtCheck = now + ThoughtCheckInterval;
                mood?.thoughts?.GetAllMoodThoughts(currentThoughts);
                embarrassed = currentThoughts.Exists(thought => EmbarrassingThoughts.Contains(thought.def.defName));
                currentThoughts.Clear();
            }

            Job job = Pawn.CurJob;
            float moodLevel = mood?.CurLevelPercentage ?? 0.5f;
            bool tired = Pawn.needs?.rest?.CurLevelPercentage < 0.16f;
            if (job == null || job.def == JobDefOf.Wait)
            {
                lastJob = null;
                return MuelsyseExpressionActivity.Idle(embarrassed,
                    tired || moodLevel < MuelsyseExpressionActivity.LowMoodThreshold);
            }

            JobDriver driver = Pawn.jobs?.curDriver;
            int toilIndex = driver?.CurToilIndex ?? -1;
            if (job != lastJob || toilIndex != lastToilIndex)
            {
                lastJob = job;
                lastToilIndex = toilIndex;
                toilStarted = now;
            }
            var interactions = Pawn.interactions;
            string jobName = job.def?.defName;
            bool talking = jobName is "SocialRelax" or "StandAndBeSociallyActive"
                && interactions?.LastInteractionDef?.defName is "Chitchat" or "DeepTalk" or "KindWords"
                && interactions.InteractedTooRecentlyToInteract();
            SkillDef activeSkill = jobName is "Research" or "Mine" ? driver?.ActiveSkill : null;
            return MuelsyseExpressionActivity.Select(new ExpressionSituation(jobName, driver?.CurToilString, activeSkill,
                Pawn.pather?.MovingNow == true, tired, embarrassed, moodLevel, now - toilStarted, talking, now));
        }

        private MuelsyseExpression HoldExpression(MuelsyseExpression expression)
        {
            nextBlinkTick = 0;
            return expression;
        }

        private bool WarmingUpStaffOrAbility()
        {
            if (Pawn.stances?.curStance is not Stance_Warmup warmup || warmup.verb == null)
                return false;
            if (warmup.verb is Verb_CastAbility cast)
            {
                return cast.Ability?.def?.defName is "Muelsyse_SummonWaterClone" or "Muelsyse_SummonWaterCloneBurst"
                    or "Muelsyse_EcoCoupling" or "Muelsyse_NonEntropyAdaptation";
            }
            return MuelsyseEcoStaff.TierOf(warmup.verb.EquipmentSource?.def) > 0;
        }

        private void ResetTransientState()
        {

            nextBlinkTick = painUntil = focusUntil = 0;
            nextThoughtCheck = toilStarted = 0;
            lastJob = null;
            lastToilIndex = -1;
            embarrassed = false;
        }

        private void SetExpression(MuelsyseExpression expression)
        {
            if (expression == Current)
                return;
            Current = expression;

            if (Pawn.Drawer?.renderer?.renderTree?.TryGetNodeByTag(PawnRenderNodeTagDefOf.Head, out var node) == true)
                node.requestRecache = true;
            PortraitsCache.SetDirty(Pawn);

            if (GlobalTextureAtlasManager.TryGetPawnFrameSet(Pawn, out PawnTextureAtlasFrameSet frameSet,
                out _, allowCreatingNew: false))
            {
                foreach (Rot4 facing in ExpressionFacings)
                {
                    frameSet.isDirty[frameSet.GetIndex(facing, PawnDrawMode.BodyAndHead)] = true;
                    frameSet.isDirty[frameSet.GetIndex(facing, PawnDrawMode.HeadOnly)] = true;
                }
            }
        }

    }
}
