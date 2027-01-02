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
        internal readonly MuelsyseBlink Blink = new();
        private int painUntil;
        private int focusUntil;
        private int nextThoughtCheck;
        private bool embarrassed;
        private Job lastJob;
        private int lastToilIndex;
        private GameComponent_MuelsyseUnique visualClock;
        private int toilStarted;
        private int conversationStarted = -1;
        private Pawn Pawn => (Pawn)parent;

        public MuelsyseExpression Current { get; private set; }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            ResetTransientState();
            visualClock = Verse.Current.Game.GetComponent<GameComponent_MuelsyseUnique>();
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

            int visualTick = visualClock.ExpressionTick;
            int previousPhase = Blink.Phase;

            var face = AutomaticExpression(GenTicks.TicksGame, visualTick);
            var displayed = Blink.Advance(face, Pawn.thingIDNumber, visualTick);
            bool changed = Blink.Motion.Tick(Pawn, face, visualTick, Blink);
            SetExpression(displayed, changed || previousPhase != Blink.Phase);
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

        private MuelsyseExpression AutomaticExpression(int now, int visualTick)
        {
            if (!Pawn.Awake())
                return MuelsyseExpression.Sleep;
            if (now < painUntil || Pawn.Downed || Pawn.health.hediffSet.PainTotal >= 0.35f)
                return MuelsyseExpression.Pain;
            if (WaterWork.Condensing(Pawn))
                return MuelsyseExpression.BlinkClosed;
            if (now < focusUntil || WarmingUpStaffOrAbility())
                return MuelsyseExpression.Focus;

            return ActivityExpression(now, visualTick);
        }

        private MuelsyseExpression ActivityExpression(int now, int visualTick)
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
                toilStarted = visualTick;
                conversationStarted = -1;
            }
            var interactions = Pawn.interactions;
            string jobName = job.def?.defName;
            bool talking = jobName is "SocialRelax" or "StandAndBeSociallyActive"
                && interactions?.LastInteractionDef?.defName is "Chitchat" or "DeepTalk" or "KindWords"
                && interactions.InteractedTooRecentlyToInteract();
            if (!talking)
                conversationStarted = -1;
            else if (conversationStarted < 0)
                conversationStarted = visualTick;
            SkillDef activeSkill = jobName is "Research" or "Mine" ? driver?.ActiveSkill : null;
            return MuelsyseExpressionActivity.Select(new ExpressionSituation(jobName, driver?.CurToilString, activeSkill,
                Pawn.pather?.MovingNow == true, tired, embarrassed, moodLevel, visualTick - toilStarted, talking,
                talking ? visualTick - conversationStarted : 0));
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

            Blink.Motion.Reset();
            Blink.Reset();
            painUntil = focusUntil = 0;
            nextThoughtCheck = toilStarted = 0;
            visualClock = null;
            conversationStarted = -1;
            lastJob = null;
            lastToilIndex = -1;
            embarrassed = false;
        }

        private void SetExpression(MuelsyseExpression expression, bool blinkChanged = false)
        {
            if (expression == Current && !blinkChanged)
                return;
            Current = expression;
            Refresh(Pawn);
        }

        private static void Refresh(Pawn pawn)
        {

            if (pawn.Drawer?.renderer?.renderTree?.TryGetNodeByTag(PawnRenderNodeTagDefOf.Head, out var node) == true)
                node.requestRecache = true;
            PortraitsCache.SetDirty(pawn);

            if (GlobalTextureAtlasManager.TryGetPawnFrameSet(pawn, out PawnTextureAtlasFrameSet frameSet,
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
