using System;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace Muelsyse
{
    public class MuelsyseCompProperties_SpawnWaterClone : CompProperties_AbilityEffect
    {
        public PawnKindDef pawnKindDef;
        public float waterCost = 25f;
        public int maxClones = 3;

        public int spawnCount = 1;

        public int lifetimeTicks = 0;

        public MuelsyseCompProperties_SpawnWaterClone()
        {
            compClass = typeof(MuelsyseCompAbilityEffect_SpawnWaterClone);
        }
    }

    public class MuelsyseCompAbilityEffect_SpawnWaterClone : CompAbilityEffect
    {
        public new MuelsyseCompProperties_SpawnWaterClone Props
        {
            get { return (MuelsyseCompProperties_SpawnWaterClone)props; }
        }

        public override bool CanApplyOn(LocalTargetInfo target, LocalTargetInfo dest)
        {
            return ValidTarget(target, parent.pawn.Map) && !GizmoDisabled(out _);
        }

        internal bool InAbilityActivation { get; set; }
        internal bool SummonSucceeded { get; set; }

        private Gene_Hydro HydroGene
        {
            get
            {
                Pawn caster = parent.pawn;
                if (caster == null || caster.genes == null)
                {
                    return null;
                }
                Gene_Hydro gene = caster.genes.GetFirstGeneOfType<Gene_Hydro>();
                return gene?.CanOffset == true ? gene : null;
            }
        }

        private int LiveCloneCount()
        {
            return Current.Game?.GetComponent<GameComponent_WaterCloneLifetime>().ActiveCount(Props.pawnKindDef) ?? 0;
        }

        public override bool GizmoDisabled(out string reason)
        {
            reason = null;
            Gene_Hydro gene = HydroGene;
            if (gene == null)
            {
                reason = "Muelsyse_Summon_NoGene".Translate();
                return true;
            }
            if (gene.Value < Props.waterCost)
            {
                reason = "Muelsyse_Summon_NoWater".Translate(Mathf.RoundToInt(Props.waterCost));
                return true;
            }
            if (Props.maxClones > 0 && LiveCloneCount() >= Props.maxClones)
            {
                reason = "Muelsyse_Summon_MaxClones".Translate(Props.maxClones);
                return true;
            }
            return false;
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            bool succeeded = TrySummon(target);
            if (succeeded)
                CompMuelsyseExpressions.NotifyCast(parent.pawn);
            if (InAbilityActivation)
            {
                SummonSucceeded |= succeeded;
            }
        }

        internal bool TrySummon(LocalTargetInfo target)
        {
            Pawn caster = parent.pawn;
            Map map = caster?.Map;
            if (!ValidTarget(target, map) || Props.pawnKindDef == null)
            {
                return false;
            }
            int count = Math.Max(1, Props.spawnCount);
            if (Props.maxClones > 0)
            {
                count = Math.Min(count, Props.maxClones - LiveCloneCount());
            }
            Gene_Hydro gene = HydroGene;
            if (count <= 0 || gene == null || !gene.TryConsume(Props.waterCost))
            {
                return false;
            }

            int spawnedCount = 0;
            IntVec3 cell = target.Cell;
            var lifetime = Current.Game.GetComponent<GameComponent_WaterCloneLifetime>();
            try
            {
                for (int i = 0; i < count && cell.IsValid; i++)
                {
                    PawnGenerationRequest request = new PawnGenerationRequest(
                        Props.pawnKindDef,
                        faction: Faction.OfPlayer,
                        context: PawnGenerationContext.NonPlayer,
                        tile: map.Tile,
                        forceGenerateNewPawn: true,
                        canGeneratePawnRelations: false,
                        dontGiveWeapon: true,
                        forceNoGear: true);
                    Pawn clone = null;
                    try
                    {
                        clone = PawnGenerator.GeneratePawn(request);
                        if (clone != null)
                        {
                            MuelsyseWaterClone.FinalizeSummoned(clone);
                            GenSpawn.Spawn(clone, cell, map, WipeMode.Vanish);
                        }
                    }
                    catch (Exception error)
                    {
                        Log.Error("[Muelsyse] Could not place a flowing shape at " + cell + ": " + error);
                    }
                    if (clone?.Spawned == true)
                    {
                        spawnedCount++;
                        SummonSucceeded |= InAbilityActivation;
                        lifetime.Observe(clone);
                        if (Props.lifetimeTicks > 0)
                        {
                            lifetime.Track(clone, Props.lifetimeTicks);
                        }
                        if (spawnedCount == 1)
                        {
                            MuelsyseSoundDefOf.Muelsyse_FlowingShapeSummon.PlayOneShot(
                                SoundInfo.InMap(new TargetInfo(clone.Position, map)));
                        }
                        clone.Map.GetComponent<MuelsyseCloneSkillVfx>().PlayTransition(clone.DrawPos, formingPawn: clone);
                        MoteMaker.ThrowText(clone.DrawPos, map, Props.pawnKindDef.label ??
                            MuelsyseWaterClone.DisplayNameKey.Translate().ToString(), 3.5f);
                    }
                    if (i + 1 < count)
                    {
                        cell = PickAdditionalCell(caster, map);
                    }
                }
            }
            finally
            {
                if (spawnedCount == 0)
                {
                    gene.Value += Props.waterCost;
                }
            }
            return spawnedCount > 0;
        }

        private static bool ValidTarget(LocalTargetInfo target, Map map)
        {
            IntVec3 cell = target.Cell;
            return map != null && target.IsValid && (!target.HasThing || target.Thing.Map == map) &&
                cell.InBounds(map) && cell.Standable(map) && !cell.Fogged(map);
        }

        private static IntVec3 PickAdditionalCell(Pawn caster, Map map)
        {
            Predicate<IntVec3> valid = cell => cell.Standable(map) && !cell.Fogged(map) && cell.GetFirstPawn(map) == null;
            return CellFinder.TryRandomClosewalkCellNear(caster.Position, map, 4, out IntVec3 found, valid) ||
                CellFinder.TryRandomClosewalkCellNear(caster.Position, map, 6, out found, valid)
                ? found : IntVec3.Invalid;
        }
    }

    [HarmonyPatch(typeof(Ability), nameof(Ability.Activate), new[] { typeof(LocalTargetInfo), typeof(LocalTargetInfo) })]
    internal static class Patch_Ability_Activate_WaterClone
    {
        private static bool Prefix(Ability __instance, LocalTargetInfo target, ref bool __result,
            out MuelsyseCompAbilityEffect_SpawnWaterClone __state)
        {
            var summon = __instance.CompOfType<MuelsyseCompAbilityEffect_SpawnWaterClone>();
            __state = null;
            if (summon == null)
            {
                return true;
            }
            if (__instance.OnCooldown || summon.InAbilityActivation ||
                !summon.CanApplyOn(target, LocalTargetInfo.Invalid))
            {
                __result = false;
                return false;
            }
            __state = summon;
            summon.InAbilityActivation = true;
            summon.SummonSucceeded = false;
            return true;
        }

        private static void Postfix(Ability __instance, ref bool __result, bool __runOriginal,
            MuelsyseCompAbilityEffect_SpawnWaterClone __state)
        {
            if (__runOriginal && __state?.SummonSucceeded == false)
            {
                __instance.ResetCooldown();
                __result = false;
            }
        }

        private static void Finalizer(Ability __instance, bool __runOriginal, Exception __exception,
            MuelsyseCompAbilityEffect_SpawnWaterClone __state)
        {
            if (__state == null)
            {
                return;
            }
            if (__runOriginal && __exception != null && !__state.SummonSucceeded)
            {
                __instance.ResetCooldown();
            }
            __state.InAbilityActivation = false;
        }
    }
}
