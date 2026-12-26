using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Muelsyse
{
    public class MuelsyseAbility_CopySkills : Ability
    {
        public MuelsyseAbility_CopySkills(Pawn pawn) : base(pawn) { }
        public MuelsyseAbility_CopySkills(Pawn pawn, AbilityDef def) : base(pawn, def) { }

        internal static int CopiedLevel(Pawn source, SkillDef def) => source.skills.GetSkill(def).Level * 4 / 5;

        public override AcceptanceReport CanCast =>
            MuelsyseWaterClone.IsPersistent(pawn) && MuelsyseWaterClone.CanActForPlayer(pawn) && !pawn.Downed
                ? base.CanCast
                : AcceptanceReport.WasRejected;

        public override bool CanApplyOn(LocalTargetInfo target)
        {
            Pawn other = target.Pawn;
            return other != null && other != pawn && other.Spawned && !other.Dead &&
                other.Map == pawn.Map && other.skills != null && !other.IsPrisonerOfColony &&
                other.Faction != null &&
                (other.Faction == pawn.Faction ||
                    pawn.Faction != null && other.Faction.RelationKindWith(pawn.Faction) == FactionRelationKind.Ally);
        }

        public override bool Activate(LocalTargetInfo target, LocalTargetInfo dest)
        {
            if (!CanCast || !CanApplyOn(target) ||
                !pawn.CanReachImmediate(target, PathEndMode.Touch) || !base.Activate(target, dest))
            {
                return false;
            }

            foreach (SkillRecord skill in pawn.skills.skills)
            {
                skill.Level = CopiedLevel(target.Pawn, skill.def);
                skill.xpSinceLastLevel = 0f;
                skill.xpSinceMidnight = 0f;
            }
            pawn.Map?.GetComponent<MuelsyseCloneSkillVfx>()?.PlayCopy(pawn, target.Pawn);
            return true;
        }
    }

    public class MuelsyseVerb_CopySkills : Verb_CastAbility
    {
        private CopySkillsPreview preview;
        private bool validForPreview;

        private static bool PreviewEnabled => MuelsyseMod.Settings?.showCopyPreview != false;

        public override bool HidePawnTooltips => PreviewEnabled || base.HidePawnTooltips;

        public override bool ValidateTarget(LocalTargetInfo target, bool showMessages = true) =>
            validForPreview = base.ValidateTarget(target, showMessages);

        public override void OnGUI(LocalTargetInfo target)
        {
            validForPreview = false;
            base.OnGUI(target);
            if (validForPreview && PreviewEnabled && Event.current.type == EventType.Repaint && target.Pawn != null &&
                MuelsyseWaterClone.IsPersistent(ability.pawn))
                (preview ??= new CopySkillsPreview()).Show(ability.pawn, target.Pawn);
        }

        public override bool IsApplicableTo(LocalTargetInfo target, bool showMessages = false)
        {
            if (ability.CanApplyOn(target))
            {
                return true;
            }
            if (showMessages)
            {
                Messages.Message("Muelsyse_CopySkills_InvalidTarget".Translate(), MessageTypeDefOf.RejectInput,
                    historical: false);
            }
            return false;
        }
    }

    public class MuelsyseJobDriver_CopySkills : JobDriver
    {
        private const TargetIndex Recipient = TargetIndex.A;
        private const int InteractionTicks = 180;

        public override bool TryMakePreToilReservations(bool errorOnFailed) =>
            pawn.Reserve(job.GetTarget(Recipient), job, errorOnFailed: errorOnFailed);

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(Recipient);
            this.FailOn(() => !job.ability.CanCast || !job.ability.CanApplyOn(job.GetTarget(Recipient)));
            yield return Toils_Goto.GotoThing(Recipient, PathEndMode.Touch);
            yield return Toils_General.WaitWith(Recipient, InteractionTicks, useProgressBar: true,
                maintainPosture: true, maintainSleep: true, face: Recipient);
            yield return Toils_General.Do(() =>
            {
                if (!job.ability.Activate(job.GetTarget(Recipient), LocalTargetInfo.Invalid))
                {
                    EndJobWith(JobCondition.Incompletable);
                }
            });
        }
    }
}
