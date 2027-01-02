using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace Muelsyse
{
    public class GameComponent_WaterCloneLifetime : GameComponent
    {
        private Dictionary<Pawn, int> expiresAt = new Dictionary<Pawn, int>();
        private readonly List<Pawn> toRemove = new List<Pawn>();
        private readonly HashSet<Pawn> liveClones = new HashSet<Pawn>();
        private List<Pawn> savedPawns;
        private List<int> savedDeadlines;

        private int reflowReadyTick;
        internal int ReflowRemaining => Math.Max(0, reflowReadyTick - GenTicks.TicksGame);

        internal void BeginReflowCooldown(int duration)
        {
            reflowReadyTick = GenTicks.TicksGame + duration;
            foreach (Pawn clone in liveClones)
                SyncReflow(clone.abilities?.GetAbility(MuelsyseCloneAbilityDefOf.Muelsyse_ReflowRescue));
        }

        internal void SyncReflow(Ability ability)
        {
            if (ability == null) return;
            int left = ReflowRemaining;
            if (left == 0) ability.ResetCooldown();
            else if (ability.CooldownTicksRemaining != left) ability.StartCooldown(left);
        }

        public GameComponent_WaterCloneLifetime(Game game) { }

        public override void ExposeData()
        {
            Scribe_Values.Look(ref reflowReadyTick, "muelsyseReflowReadyTick", 0);
            Scribe_Collections.Look(ref expiresAt, "expiresAt", LookMode.Reference, LookMode.Value,
                ref savedPawns, ref savedDeadlines);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                expiresAt ??= new Dictionary<Pawn, int>();
            }
        }

        public override void LoadedGame()
        {
            RemoveFlowingShapeCoat.CleanLegacyCargo();
            HediffDef legacy = DefDatabase<HediffDef>.GetNamed("Muelsyse_WaterCloneLifetime");
            foreach (Pawn pawn in GameComponent_MuelsyseUnique.GamePawns())
            {
                if (!MuelsyseWaterClone.IsWaterClone(pawn) || !GameComponent_MuelsyseUnique.IsInGame(pawn))
                {
                    continue;
                }
                Observe(pawn);
                MuelsyseWaterCloneHealth.RemoveExistingDiseases(pawn);
                MuelsyseWaterClone.UpdateDefaultName(pawn);
                MuelsyseWaterClone.EnsureCloneAbilities(pawn);
                if (!MuelsyseWaterClone.IsSwarm(pawn))
                {
                    continue;
                }
                Hediff marker = pawn.health.hediffSet.GetFirstHediffOfDef(legacy);
                if (!expiresAt.ContainsKey(pawn))
                {

                    int remaining = marker?.TryGetComp<HediffComp_Disappears>()?.ticksToDisappear ?? 0;
                    Track(pawn, Math.Max(0, remaining));
                }
                if (marker != null)
                {
                    pawn.health.RemoveHediff(marker);
                }
            }
        }

        internal void Track(Pawn pawn, int duration)
        {
            Observe(pawn);
            expiresAt[pawn] = Find.TickManager.TicksGame + duration;
        }

        internal void Observe(Pawn pawn) => liveClones.Add(pawn);

        internal void Forget(Pawn pawn)
        {
            liveClones.Remove(pawn);
            expiresAt.Remove(pawn);
        }

        internal void PruneClones() => liveClones.RemoveWhere(pawn => !GameComponent_MuelsyseUnique.IsInGame(pawn));

        internal int RemainingSeconds(Pawn pawn)
        {
            return pawn != null && expiresAt.TryGetValue(pawn, out int deadline)
                ? Math.Max(0, deadline - Find.TickManager.TicksGame) / 60
                : -1;
        }

        internal int ActiveCount(PawnKindDef kind)
        {
            int count = 0;
            foreach (Pawn pawn in liveClones)
            {
                if (pawn.kindDef == kind && GameComponent_MuelsyseUnique.IsInGame(pawn))
                {
                    count++;
                }
            }
            return count;
        }

        internal bool HasSpawnedCloneOn(Map map)
        {
            foreach (Pawn pawn in liveClones)
            {
                if (!pawn.Dead && pawn.Map == map && pawn.Spawned)
                {
                    return true;
                }
            }
            return false;
        }

        internal void GetSpawnedClonesOn(Map map, List<Pawn> result)
        {
            foreach (Pawn pawn in liveClones)
            {
                if (!pawn.Dead && pawn.Map == map && pawn.Spawned)
                {
                    result.Add(pawn);
                }
            }
        }

        public override void GameComponentTick()
        {
            if (expiresAt.Count == 0)
            {
                return;
            }
            int tick = Find.TickManager.TicksGame;
            foreach (var entry in expiresAt)
            {
                if (entry.Key.Dead || entry.Key.Destroyed || entry.Key.Discarded || tick >= entry.Value)
                {
                    toRemove.Add(entry.Key);
                }
            }
            try
            {
                foreach (Pawn pawn in toRemove)
                {
                    if (!pawn.Dead && !pawn.Destroyed && !pawn.Discarded &&
                        expiresAt.TryGetValue(pawn, out int deadline) && tick >= deadline)
                    {
                        Map origin = pawn.SpawnedOrAnyParentSpawned ? pawn.MapHeld : null;
                        bool swarm = MuelsyseWaterClone.IsSwarm(pawn);
                        pawn.Kill(null);
                        if (swarm && origin != null && (pawn.Dead || pawn.Destroyed || pawn.Discarded))
                        {
                            Pawn owner = Current.Game.GetComponent<GameComponent_MuelsyseUnique>().LivingCharacter;
                            if (owner?.SpawnedOrAnyParentSpawned == true && owner.MapHeld == origin &&
                                owner.genes?.GetFirstGeneOfType<Gene_Hydro>() is { Active: true } hydro)
                                hydro.ReturnWater();
                        }
                    }
                    if (pawn.Dead || pawn.Destroyed || pawn.Discarded)
                    {
                        Forget(pawn);
                    }
                }
            }
            finally
            {
                toRemove.Clear();
            }
        }
    }

    public class HediffComp_WaterCloneLifetime : HediffComp
    {
        public override bool CompDisallowVisible()
        {
            return true;
        }
    }

    public class HediffCompProperties_WaterCloneLifetime : HediffCompProperties
    {
        public HediffCompProperties_WaterCloneLifetime()
        {
            compClass = typeof(HediffComp_WaterCloneLifetime);
        }
    }
}
