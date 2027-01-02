using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace Muelsyse
{

    [HarmonyPatch(typeof(PawnGenerator), nameof(PawnGenerator.GeneratePawn), new[] { typeof(PawnGenerationRequest) })]
    public static class Patch_PawnGenerator_GeneratePawn
    {
        [HarmonyPrefix]
        public static void Prefix(ref PawnGenerationRequest request)
        {
            if (request.KindDef?.race?.defName == MuelsyseIdentity.RaceDefName)
            {
                request.CanGeneratePawnRelations = false;
                request.AllowAddictions = false;
                request.AllowPregnant = false;
            }
        }

        [HarmonyPostfix]
        public static void Postfix(ref Pawn __result)
        {
            if (!MuelsyseIdentity.IsMuelsyse(__result))
            {
                return;
            }
            MuelsyseIdentity.Apply(__result);
            if (__result.becameWorldPawnTickAbs < 0)
                MuelsyseIdentity.ClearArrivalState(__result);
        }
    }

    [HarmonyPatch]
    internal static class MuelsyseResurrectionGuard
    {
        private static bool Conflicts(Thing target, bool showMessages)
        {
            if (target is not Corpse corpse || !MuelsyseIdentity.IsMuelsyse(corpse.InnerPawn) ||
                Current.Game?.GetComponent<GameComponent_MuelsyseUnique>()?.LivingCharacter == null)
                return false;

            if (showMessages)
                Messages.Message("Muelsyse_ResurrectDuplicate".Translate(), MessageTypeDefOf.RejectInput, false);
            return true;
        }

        [HarmonyPatch(typeof(CompTargetable_SingleCorpse), nameof(CompTargetable_SingleCorpse.ValidateTarget))]
        [HarmonyPostfix]
        private static void Validate(CompTargetable_SingleCorpse __instance, LocalTargetInfo target,
            bool showMessages, ref bool __result)
        {
            if (__result && __instance.parent.TryGetComp<CompTargetEffect_Resurrect>() != null &&
                Conflicts(target.Thing, showMessages))
                __result = false;
        }

        [HarmonyPatch(typeof(JobDriver_Resurrect), "Resurrect")]
        [HarmonyPrefix]
        private static bool BeforeConsumption(JobDriver_Resurrect __instance) =>
            !Conflicts(__instance.job.targetA.Thing, showMessages: true);
    }

    public class GameComponent_MuelsyseUnique : GameComponent
    {
        private const int ReconcileInterval = GenDate.TicksPerHour;

        private readonly HashSet<Pawn> known = new HashSet<Pawn>();
        private readonly List<Pawn> pendingRemoval = new List<Pawn>();
        private Pawn keeper;
        private bool needsUniquenessCheck;

        public GameComponent_MuelsyseUnique(Game game)
        {
        }

        private double expressionTicks;
        internal int ExpressionTick => (int)expressionTicks;
        internal double VisualTicks => expressionTicks;

        public override void GameComponentUpdate()
        {
            if (Current.ProgramState != ProgramState.Playing || Find.TickManager.Paused)
                return;

            expressionTicks += System.Math.Min(3.0, UnityEngine.Time.unscaledDeltaTime * GenTicks.TicksPerRealSecond);
        }

        public override void GameComponentTick()
        {
            if (Find.TickManager.TicksGame % ReconcileInterval == 0)
            {
                Reconcile();
            }
            if (needsUniquenessCheck)
            {
                Scan();
            }
        }

        public override void StartedNewGame()
        {
            if (Find.GameInitData?.startingAndOptionalPawns is { } starters)
            {
                foreach (Pawn pawn in starters)
                {
                    if (pawn.Spawned)
                        MuelsyseIdentity.ClearArrivalState(pawn);
                }
            }
            Reconcile();
            Scan();
        }

        public override void LoadedGame()
        {
            Reconcile();
            Scan();
        }

        internal static bool IsInGame(Pawn pawn)
        {
            return pawn != null && !pawn.Dead && !pawn.Destroyed && !pawn.Discarded &&
                (pawn.Spawned || pawn.holdingOwner != null || pawn.BeingTransportedOnGravship ||
                    Find.WorldPawns?.Contains(pawn) == true);
        }

        internal static void Observe(Pawn pawn)
        {
            if (Current.Game == null)
            {
                return;
            }
            if (MuelsyseIdentity.IsMuelsyse(pawn))
            {
                var component = Current.Game.GetComponent<GameComponent_MuelsyseUnique>();
                if (component.known.Add(pawn))
                {
                    component.needsUniquenessCheck = true;
                }
            }
            else if (MuelsyseWaterClone.IsWaterClone(pawn))
            {
                Current.Game.GetComponent<GameComponent_WaterCloneLifetime>().Observe(pawn);
            }
        }

        internal Pawn LivingCharacter
        {
            get
            {
                if (IsInGame(keeper))
                {
                    return keeper;
                }
                foreach (Pawn pawn in known)
                {
                    if (IsInGame(pawn))
                    {
                        return pawn;
                    }
                }
                return null;
            }
        }

        private void Reconcile()
        {
            if (Find.WorldPawns == null)
            {
                return;
            }
            known.RemoveWhere(pawn => pawn.Dead || pawn.Destroyed || pawn.Discarded);
            Current.Game.GetComponent<GameComponent_WaterCloneLifetime>().PruneClones();
            foreach (Pawn pawn in GamePawns())
            {
                if ((MuelsyseIdentity.IsMuelsyse(pawn) || MuelsyseWaterClone.IsWaterClone(pawn)) && IsInGame(pawn))
                {
                    Observe(pawn);
                }
            }
            needsUniquenessCheck = known.Count > 0;
        }

        internal static IEnumerable<Pawn> GamePawns()
        {
            foreach (Pawn pawn in PawnsFinder.AllMapsAndWorld_Alive)
            {
                yield return pawn;
            }
            foreach (Pawn pawn in PawnsFinder.AllCaravansAndTravellingTransporters_Alive)
            {
                yield return pawn;
            }
        }

        private void Scan()
        {
            needsUniquenessCheck = false;
            if (!IsInGame(keeper))
            {
                keeper = null;
            }
            foreach (Pawn pawn in known)
            {
                if (IsInGame(pawn) && (keeper == null ||
                    (!keeper.IsFreeColonist && pawn.IsFreeColonist)))
                {
                    keeper = pawn;
                }
            }
            foreach (Pawn pawn in known)
            {
                if (pawn != keeper && IsInGame(pawn))
                {
                    pendingRemoval.Add(pawn);
                }
            }
            try
            {
                foreach (Pawn pawn in pendingRemoval)
                {
                    Log.Message("[Muelsyse] removing duplicate pawn " + pawn + " (" + pawn.Faction + ")");
                    Remove(pawn);
                    known.Remove(pawn);
                }
            }
            finally
            {
                pendingRemoval.Clear();
            }
        }

        private static void Remove(Pawn pawn)
        {
            if (pawn.Spawned)
            {
                pawn.DeSpawn(DestroyMode.Vanish);
            }
            if (Find.WorldPawns != null && Find.WorldPawns.Contains(pawn))
            {
                Find.WorldPawns.RemoveAndDiscardPawnViaGC(pawn);
            }
            if (!pawn.Destroyed)
            {
                pawn.Destroy(DestroyMode.Vanish);
            }
        }
    }

    [HarmonyPatch(typeof(WorldPawns), nameof(WorldPawns.PassToWorld))]
    internal static class Patch_WorldPawns_PassToWorld
    {
        private static void Postfix(WorldPawns __instance, Pawn pawn)
        {
            if ((MuelsyseIdentity.IsMuelsyse(pawn) || MuelsyseWaterClone.IsWaterClone(pawn)) &&
                __instance.Contains(pawn) && !pawn.Dead)
            {
                GameComponent_MuelsyseUnique.Observe(pawn);
            }
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Destroy))]
    internal static class Patch_Pawn_Destroy_WaterClone
    {
        private static void Prefix(Pawn __instance, out CloneSplashTarget __state)
        {
            __state = CloneSplashTarget.Capture(__instance);
        }

        private static void Postfix(Pawn __instance, CloneSplashTarget __state)
        {
            if (MuelsyseWaterClone.IsWaterClone(__instance) && __instance.Destroyed)
            {
                Current.Game?.GetComponent<GameComponent_WaterCloneLifetime>().Forget(__instance);
                __state.Play();
            }
        }
    }
}
