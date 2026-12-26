using RimWorld;
using Verse;
using Verse.Sound;

namespace Muelsyse
{
    [DefOf]
    internal static class MuelsyseCloneAbilityDefOf
    {
        public static AbilityDef Muelsyse_ReflowRescue;

        static MuelsyseCloneAbilityDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(MuelsyseCloneAbilityDefOf));
    }

    public sealed class MuelsyseAbility_ReflowRescue : Ability
    {
        public MuelsyseAbility_ReflowRescue(Pawn pawn) : base(pawn) { }
        public MuelsyseAbility_ReflowRescue(Pawn pawn, AbilityDef def) : base(pawn, def) { }

        private static bool Wound(Hediff condition) =>
            condition is Hediff_Injury { Severity: > 0f } ||
            condition is Hediff_MissingPart { IsFreshNonSolidExtremity: true };

        private AcceptanceReport Check(out Pawn owner)
        {
            owner = null;
            if ((!MuelsyseWaterClone.IsPersistent(pawn) && !MuelsyseWaterClone.IsSwarm(pawn)) ||
                !pawn.Spawned || pawn.Dead || pawn.Downed || pawn.InMentalState ||
                pawn.Faction != Faction.OfPlayer || pawn.HostFaction != null)
                return "Muelsyse_ReflowUnavailable".Translate();

            int remaining = Current.Game.GetComponent<GameComponent_WaterCloneLifetime>().ReflowRemaining;
            if (remaining > 0) return "AbilityOnCooldown".Translate(remaining.ToStringTicksToPeriod());

            owner = Current.Game.GetComponent<GameComponent_MuelsyseUnique>().LivingCharacter;

            if (owner == null || !owner.SpawnedOrAnyParentSpawned || owner.MapHeld != pawn.Map)
                return "Muelsyse_ReflowNoTarget".Translate();

            if (!owner.health.hediffSet.hediffs.Exists(Wound))
                return "Muelsyse_ReflowNoWounds".Translate();
            return true;
        }

        public override AcceptanceReport CanCast => Check(out _);

        public override void QueueCastingJob(LocalTargetInfo target, LocalTargetInfo destination) =>
            Activate(target, destination);

        public override bool Activate(LocalTargetInfo target, LocalTargetInfo dest)
        {
            if (!Check(out Pawn owner)) return false;

            Map map = pawn.Map;
            if (pawn.carryTracker?.CarriedThing != null &&
                !pawn.carryTracker.TryDropCarriedThing(pawn.Position, ThingPlaceMode.Near, out _))
                return false;

            if (!base.Activate(owner, LocalTargetInfo.Invalid)) return false;
            Current.Game.GetComponent<GameComponent_WaterCloneLifetime>().BeginReflowCooldown(CooldownTicksRemaining);

            var health = owner.health;
            foreach (Hediff wound in health.hediffSet.hediffs.FindAll(Wound))
            {
                if (!health.hediffSet.hediffs.Contains(wound)) continue;
                if (wound is Hediff_MissingPart stump)
                {
                    stump.IsFresh = false;
                    health.Notify_HediffChanged(stump);
                }
                else
                    health.RemoveHediff(wound);
            }

            pawn.equipment?.DropAllEquipment(pawn.Position, forbid: false);
            pawn.inventory?.DropAllNearPawn(pawn.Position);
            pawn.Destroy(DestroyMode.Vanish);
            map.GetComponent<MuelsyseCloneSkillVfx>()?.PlayReflow(owner);
            MuelsyseSoundDefOf.Muelsyse_ReflowRescueCast.PlayOneShot(
                SoundInfo.InMap(new TargetInfo(owner.PositionHeld, map)));
            return true;
        }
    }
}
