using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.Sound;

namespace Muelsyse
{

    public class MuelsyseCompProperties_EcoCoupling : CompProperties_AbilityEffect
    {
        public MuelsyseCompProperties_EcoCoupling()
        {
            compClass = typeof(MuelsyseCompAbilityEffect_EcoCoupling);
        }
    }

    public class MuelsyseCompAbilityEffect_EcoCoupling : CompAbilityEffect
    {

        public const string HediffDefName = "Muelsyse_EcoCoupling";

        public new MuelsyseCompProperties_EcoCoupling Props
            => (MuelsyseCompProperties_EcoCoupling)props;

        public override bool CanApplyOn(LocalTargetInfo target, LocalTargetInfo dest)
        {
            return true;
        }

        public override bool GizmoDisabled(out string reason)
        {
            if (!HasWaterClone(parent.pawn))
            {
                reason = "Muelsyse_NoWaterClones".Translate();
                return true;
            }
            reason = null;
            return false;
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            if (caster?.Map == null)
            {
                return;
            }
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail(HediffDefName);
            if (def == null)
            {
                Log.ErrorOnce("[Muelsyse] missing HediffDef " + HediffDefName, 0x4D43_01);
                return;
            }
            List<Pawn> clones = WaterClones(caster);
            int affected = 0;
            for (int i = 0; i < clones.Count; i++)
            {
                Pawn clone = clones[i];
                if (clone?.health == null || clone.Dead)
                {
                    continue;
                }

                Hediff existing = clone.health.hediffSet.GetFirstHediffOfDef(def);
                if (existing != null)
                {
                    clone.health.RemoveHediff(existing);
                }
                Hediff hediff = HediffMaker.MakeHediff(def, clone);
                clone.health.AddHediff(hediff);
                affected++;
            }
            if (affected > 0)
            {
                CompMuelsyseExpressions.NotifyCast(caster);
                MuelsyseSoundDefOf.Muelsyse_EcoCouplingCast.PlayOneShot(
                    SoundInfo.InMap(new TargetInfo(caster.Position, caster.Map)));
                MoteMaker.ThrowText(caster.DrawPos, caster.Map,
                                    "Muelsyse_EcoCoupling_Applied".Translate(affected), 3.5f);
            }
        }

        public static List<Pawn> WaterClones(Pawn caster)
        {
            List<Pawn> result = new List<Pawn>();
            if (caster?.Map == null)
            {
                return result;
            }
            Current.Game.GetComponent<GameComponent_WaterCloneLifetime>().GetSpawnedClonesOn(caster.Map, result);
            return result;
        }

        internal static bool HasWaterClone(Pawn caster)
        {
            return caster?.Map != null &&
                Current.Game.GetComponent<GameComponent_WaterCloneLifetime>().HasSpawnedCloneOn(caster.Map);
        }
    }

    public class MuelsyseCompProperties_NonEntropyAdaptation : CompProperties_AbilityEffect
    {
        public MuelsyseCompProperties_NonEntropyAdaptation()
        {
            compClass = typeof(MuelsyseCompAbilityEffect_NonEntropyAdaptation);
        }
    }

    public class MuelsyseCompAbilityEffect_NonEntropyAdaptation : CompAbilityEffect
    {

        public const int Radius = 2;

        public const int StunTicks = GenDate.TicksPerHour;

        public new MuelsyseCompProperties_NonEntropyAdaptation Props
            => (MuelsyseCompProperties_NonEntropyAdaptation)props;

        public override bool CanApplyOn(LocalTargetInfo target, LocalTargetInfo dest)
        {
            return true;
        }

        public override bool GizmoDisabled(out string reason)
        {
            if (!MuelsyseCompAbilityEffect_EcoCoupling.HasWaterClone(parent.pawn))
            {
                reason = "Muelsyse_NoWaterClones".Translate();
                return true;
            }
            reason = null;
            return false;
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            Map map = caster?.Map;
            if (map == null)
            {
                return;
            }
            List<Pawn> clones = MuelsyseCompAbilityEffect_EcoCoupling.WaterClones(caster);
            HashSet<Pawn> stunned = new HashSet<Pawn>();
            HashSet<Fire> fires = new HashSet<Fire>();
            int healed = 0;
            for (int i = 0; i < clones.Count; i++)
            {
                Pawn clone = clones[i];
                if (clone?.health == null || clone.Dead)
                {
                    continue;
                }

                HealthUtility.HealNonPermanentInjuriesAndRestoreLegs(clone);
                healed++;
                if (!clone.Spawned)
                {
                    continue;
                }
                map.GetComponent<MuelsyseCloneSkillVfx>()?.PlaySurge(clone);
                CellRect rect = CellRect.CenteredOn(clone.Position, Radius);
                foreach (IntVec3 cell in rect.Cells)
                {
                    if (!cell.InBounds(map))
                    {
                        continue;
                    }
                    List<Thing> things = cell.GetThingList(map);
                    for (int j = 0; j < things.Count; j++)
                    {
                        Thing thing = things[j];
                        if (thing is Fire { parent: null } groundFire)
                        {
                            fires.Add(groundFire);
                        }
                        if (thing.GetAttachment(ThingDefOf.Fire) is Fire attachedFire)
                        {
                            fires.Add(attachedFire);
                        }
                        if (!(thing is Pawn enemy) || enemy == clone || enemy == caster)
                        {
                            continue;
                        }
                        if (enemy.Dead || enemy.Downed || !enemy.HostileTo(caster))
                        {
                            continue;
                        }
                        if (!stunned.Add(enemy))
                        {
                            continue;
                        }

                        enemy.stances.stunner.StunFor(StunTicks, caster, addBattleLog: false);
                        if (enemy.stances.stunner.Stunned)
                            map.GetComponent<MuelsyseCloneSkillVfx>()?.PlayStun(enemy);
                    }
                }
            }

            foreach (Fire fire in fires)
            {
                fire.Destroy();
            }
            if (healed > 0 || stunned.Count > 0 || fires.Count > 0)
                CompMuelsyseExpressions.NotifyCast(caster);
            if (healed > 0 || stunned.Count > 0)
            {
                MuelsyseSoundDefOf.Muelsyse_NonEntropyAdaptationCast.PlayOneShot(
                    SoundInfo.InMap(new TargetInfo(caster.Position, map)));
                MoteMaker.ThrowText(caster.DrawPos, map,
                                    "Muelsyse_NonEntropy_Applied".Translate(healed, stunned.Count), 3.5f);
            }
        }
    }

    public class HediffCompProperties_EcoCouplingHidden : HediffCompProperties
    {
        public HediffCompProperties_EcoCouplingHidden()
        {
            compClass = typeof(HediffComp_EcoCouplingHidden);
        }
    }

    public class HediffComp_EcoCouplingHidden : HediffComp
    {

        public override bool CompDisallowVisible()
        {
            return true;
        }
    }

    public class HediffCompProperties_EcoCouplingHeal : HediffCompProperties
    {
        public int healIntervalTicks = 200;

        public HediffCompProperties_EcoCouplingHeal()
        {
            compClass = typeof(HediffComp_EcoCouplingHeal);
        }
    }

    public class HediffComp_EcoCouplingHeal : HediffComp
    {
        private int ticksSinceHeal;

        public HediffCompProperties_EcoCouplingHeal Props
            => (HediffCompProperties_EcoCouplingHeal)props;

        public override void CompPostPostAdd(DamageInfo? dinfo) => Notify_Spawned();

        public override void Notify_Spawned()
        {
            Pawn.Map?.GetComponent<MuelsyseCloneSkillVfx>()?.Track(Pawn);
        }

        public override void CompPostPostRemoved()
        {
            Pawn.Map?.GetComponent<MuelsyseCloneSkillVfx>()?.Untrack(Pawn);
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            Pawn pawn = parent?.pawn;
            if (pawn?.health == null || pawn.Dead || !pawn.Spawned)
            {
                return;
            }
            ticksSinceHeal++;
            if (ticksSinceHeal < Props.healIntervalTicks)
            {
                return;
            }
            ticksSinceHeal = 0;
            if (HealOneInjury(pawn))
            {
                pawn.Map.GetComponent<MuelsyseCloneSkillVfx>()?.PlayHealing(pawn);
            }
        }

        public static bool HealOneInjury(Pawn pawn)
        {
            List<Hediff_Injury> injuries = new List<Hediff_Injury>();
            pawn.health.hediffSet.GetHediffs<Hediff_Injury>(
                ref injuries, h => h.Severity > 0f && !h.IsPermanent());
            if (injuries.Count == 0)
            {
                return false;
            }
            Hediff_Injury worst = injuries[0];
            for (int i = 1; i < injuries.Count; i++)
            {
                if (injuries[i].Severity > worst.Severity)
                {
                    worst = injuries[i];
                }
            }

            worst.Heal(9999f);
            return true;
        }

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref ticksSinceHeal, "ticksSinceHeal", 0);
        }
    }
}
