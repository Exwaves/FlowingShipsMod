using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace Muelsyse
{

    public static class MuelsyseVisitorDefs
    {
        public const string PawnKindDefName = "Muelsyse";

        public const string StaffDefName = MuelsyseEcoStaffDefs.Tier1DefName;
        public const string IncidentDefName = "Muelsyse_Visitor";
        public const string LetterDefName = "Muelsyse_VisitorLetter";
        public const string BreachStrategyDefName = "ImmediateAttackBreaching";

        public const string TitleKey = "Muelsyse_VisitorTitle";
        public const string TextKey = "Muelsyse_VisitorText";
        public const string AcceptKey = "Muelsyse_VisitorAccept";
        public const string RejectKey = "Muelsyse_VisitorReject";
        public const string JoinedKey = "Muelsyse_VisitorJoined";
        public const string MissingKey = "Muelsyse_VisitorMissing";

        public const float MinMapAgeDays = 15f;

        public const float MinRainRate = 0.1f;

        public static readonly int[] RaidDelayTicks = { 60000, 180000, 300000 };

        public static readonly float[] RaidPointMultipliers = { 0.8f, 1.2f, 2.0f };
    }

    public class GameComponent_MuelsyseVisitor : GameComponent
    {

        private enum Invitation { Unknown, Available, SoloStart, Declined }
        private Invitation invitation;
        private int pendingLetterId = -1;

        public bool hasMuelsyseJoined;
        private bool Unresolved => invitation == Invitation.Available && !hasMuelsyseJoined;
        internal bool CanOffer => Unresolved && pendingLetterId < 0;
        internal bool CanAnswer(ChoiceLetter_MuelsyseVisitor letter) =>
            Unresolved && pendingLetterId == letter.ID && !letter.ArchivedOnly;

        public GameComponent_MuelsyseVisitor(Game game)
        {
        }

        public static GameComponent_MuelsyseVisitor Get()
        {
            if (Current.Game == null)
            {
                return null;
            }
            return Current.Game.GetComponent<GameComponent_MuelsyseVisitor>();
        }

        public static bool HasJoined
        {
            get
            {
                GameComponent_MuelsyseVisitor comp = Get();
                return comp != null && comp.hasMuelsyseJoined;
            }
        }

        public static void MarkJoined()
        {
            GameComponent_MuelsyseVisitor comp = Get();
            if (comp != null)
            {
                comp.hasMuelsyseJoined = true;
                comp.pendingLetterId = -1;
            }
        }

        internal void Remember(ChoiceLetter_MuelsyseVisitor letter)
        {
            pendingLetterId = letter.ID;
        }

        internal void Decline(ChoiceLetter_MuelsyseVisitor letter)
        {
            if (!CanAnswer(letter))
                return;
            invitation = Invitation.Declined;
            pendingLetterId = -1;
            Find.LetterStack.RemoveLetter(letter);
        }

        internal static bool IsSoloStart()
        {

            foreach (ScenPart part in Find.Scenario.AllParts)
            {
                if (part is ScenPart_ConfigPage_ConfigureStartingPawns_KindDefs { kindCounts: { Count: 1 } kinds }
                    && kinds[0] is { count: 1 } start && start.kindDef?.defName == MuelsyseVisitorDefs.PawnKindDefName)
                    return true;
            }
            return false;
        }

        public override void StartedNewGame()
        {
            invitation = IsSoloStart() ? Invitation.SoloStart : Invitation.Available;
        }

        public override void LoadedGame()
        {
            List<Letter> letters = Find.LetterStack.LettersListForReading;
            if (invitation == Invitation.Unknown)
            {

                invitation = IsSoloStart() ? Invitation.SoloStart : Invitation.Available;
                if (CanOffer && !letters.Exists(l => l is ChoiceLetter_MuelsyseVisitor) && HasPriorOffer())
                    invitation = Invitation.Declined;
            }

            ChoiceLetter_MuelsyseVisitor active = null;
            for (int i = letters.Count - 1; i >= 0; i--)
            {
                if (letters[i] is not ChoiceLetter_MuelsyseVisitor offer)
                    continue;
                if (Unresolved && active == null && (pendingLetterId < 0 || pendingLetterId == offer.ID))
                    active = offer;
                else
                    Find.LetterStack.RemoveLetter(offer);
            }

            if (Unresolved && active == null && pendingLetterId >= 0)
            {
                active = Find.Archive.ArchivablesListForReading.Find(a =>
                    a is ChoiceLetter_MuelsyseVisitor l && l.ID == pendingLetterId) as ChoiceLetter_MuelsyseVisitor;
                if (active != null)
                    Find.LetterStack.ReceiveLetter(active, playSound: false);
            }
            if (active != null)
            {
                Remember(active);

                active.Label = active.title = MuelsyseVisitorDefs.TitleKey.Translate();
                active.Text = MuelsyseVisitorDefs.TextKey.Translate();
            }
        }

        private static bool HasPriorOffer()
        {
            if (Find.Archive.ArchivablesListForReading.Exists(a => a is ChoiceLetter_MuelsyseVisitor))
                return true;
            IncidentDef def = DefDatabase<IncidentDef>.GetNamedSilentFail(MuelsyseVisitorDefs.IncidentDefName);
            return def != null && Find.Maps.Exists(m => m.storyState?.lastFireTicks?.ContainsKey(def) == true);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref hasMuelsyseJoined, "hasMuelsyseJoined", false);
            Scribe_Values.Look(ref invitation, "muelsyseInvitation", Invitation.Unknown);
            Scribe_Values.Look(ref pendingLetterId, "muelsysePendingLetterId", -1);
        }
    }

    public class ChoiceLetter_MuelsyseVisitor : ChoiceLetter
    {
        public Map map;

        public override bool CanDismissWithRightClick => false;

        public override void OpenLetter()
        {
            var node = new DiaNode(Text);
            node.options.AddRange(Choices);
            Find.WindowStack.Add(new Dialog_MuelsyseStory(node, true, radioMode));
        }

        public Map MapToUse
        {
            get
            {
                if (MuelsyseVisitorUtility.IsActiveHome(map))
                {
                    return map;
                }
                if (lookTargets != null && lookTargets.IsValid())
                {
                    Map fromTarget = lookTargets.PrimaryTarget.Map;
                    if (MuelsyseVisitorUtility.IsActiveHome(fromTarget))
                    {
                        return fromTarget;
                    }
                }
                Map home = Find.AnyPlayerHomeMap;
                return MuelsyseVisitorUtility.IsActiveHome(home) ? home : null;
            }
        }

        public override IEnumerable<DiaOption> Choices
        {
            get
            {
                if (GameComponent_MuelsyseVisitor.Get()?.CanAnswer(this) != true)
                {
                    yield return Option_Close;
                    yield break;
                }

                DiaOption accept = new DiaOption(MuelsyseVisitorDefs.AcceptKey.Translate());
                accept.action = () => MuelsyseVisitorUtility.TakeIn(MapToUse, this);
                if (MapToUse == null)
                    accept.Disable("Muelsyse_VisitorNoHome".Translate());
                accept.resolveTree = true;
                yield return accept;

                DiaOption reject = new DiaOption(MuelsyseVisitorDefs.RejectKey.Translate());
                reject.action = () => GameComponent_MuelsyseVisitor.Get()?.Decline(this);
                reject.resolveTree = true;
                yield return reject;
                yield return Option_Postpone;
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();

            if (Scribe.mode == LoadSaveMode.Saving && map != null && !Find.Maps.Contains(map))
                map = null;
            Scribe_References.Look(ref map, "muelsyseVisitorMap");
        }
    }

    public class IncidentWorker_MuelsyseVisitor : IncidentWorker
    {
        protected override bool CanFireNowSub(IncidentParms parms)
        {
            return MuelsyseVisitorUtility.CanVisit(parms.target as Map);
        }

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = parms.target as Map;
            if (map == null || !MuelsyseVisitorUtility.CanVisit(map))
            {
                return false;
            }

            if (def == null || def.letterDef == null)
            {
                Log.Error("[Muelsyse] IncidentDef " + MuelsyseVisitorDefs.IncidentDefName + " has no letterDef.");
                return false;
            }

            TaggedString title = MuelsyseVisitorDefs.TitleKey.Translate();
            TaggedString body = MuelsyseVisitorDefs.TextKey.Translate();

            ChoiceLetter_MuelsyseVisitor letter =
                LetterMaker.MakeLetter(title, body, def.letterDef, new LookTargets(map.Center, map))
                as ChoiceLetter_MuelsyseVisitor;

            if (letter == null)
            {
                Log.Error("[Muelsyse] " + def.letterDef.defName + " is not backed by ChoiceLetter_MuelsyseVisitor.");
                return false;
            }

            letter.title = title;
            letter.map = map;
            Find.LetterStack.ReceiveLetter(letter);
            if (letter.ArchivedOnly)
                return false;
            GameComponent_MuelsyseVisitor.Get().Remember(letter);
            return true;
        }
    }

    public static class MuelsyseVisitorUtility
    {
        private const string LogPrefix = "[Muelsyse] ";

        private static bool HasLivingCharacter =>
            Current.Game?.GetComponent<GameComponent_MuelsyseUnique>()?.LivingCharacter != null;

        internal static bool IsActiveHome(Map map) => map != null && Find.Maps.Contains(map) && map.IsPlayerHome;

        public static bool CanVisit(Map map)
        {
            if (!IsActiveHome(map))
            {
                return false;
            }
            if (map.AgeInDays <= MuelsyseVisitorDefs.MinMapAgeDays)
            {
                return false;
            }
            if (GameComponent_MuelsyseVisitor.Get()?.CanOffer != true || HasLivingCharacter)
            {
                return false;
            }
            if (!IsClean(map))
            {
                return false;
            }
            if (!IsRaining(map))
            {
                return false;
            }
            foreach (Letter letter in Find.LetterStack.LettersListForReading)
            {
                if (letter is ChoiceLetter_MuelsyseVisitor)
                {
                    return false;
                }
            }
            return true;
        }

        public static bool IsClean(Map map)
        {
            if (map == null || !ModsConfig.BiotechActive || map.pollutionGrid == null)
            {
                return true;
            }
            return map.pollutionGrid.TotalPollution <= 0;
        }

        public static bool IsRaining(Map map)
        {
            if (map == null || map.weatherManager == null)
            {
                return false;
            }
            if (map.weatherManager.RainRate > MuelsyseVisitorDefs.MinRainRate)
            {
                return true;
            }
            WeatherDef cur = map.weatherManager.curWeather;
            return cur != null && cur.rainRate > MuelsyseVisitorDefs.MinRainRate;
        }

        public static void TakeIn(Map map, ChoiceLetter letter)
        {
            if (letter is not ChoiceLetter_MuelsyseVisitor offer ||
                GameComponent_MuelsyseVisitor.Get()?.CanAnswer(offer) != true || HasLivingCharacter)
                return;

            if (!IsActiveHome(map))
            {
                map = offer.MapToUse;
            }
            if (map == null)
            {
                Messages.Message("Muelsyse_VisitorNoHome".Translate(), MessageTypeDefOf.RejectInput, false);
                return;
            }

            PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(MuelsyseVisitorDefs.PawnKindDefName);
            if (kind == null)
            {
                Warn(MuelsyseVisitorDefs.MissingKey.Translate(MuelsyseVisitorDefs.PawnKindDefName.Named("DEF")));
                return;
            }

            Pawn pawn = SpawnVisitor(kind, map);
            if (pawn == null)
            {
                Warn(MuelsyseVisitorDefs.MissingKey.Translate());
                return;
            }

            GameComponent_MuelsyseVisitor.MarkJoined();
            Find.LetterStack.RemoveLetter(letter);
            QueueRaids(map);

            Messages.Message(
                MuelsyseVisitorDefs.JoinedKey.Translate(pawn.Named("PAWN")),
                pawn,
                MessageTypeDefOf.PositiveEvent);
        }

        private static Pawn SpawnVisitor(PawnKindDef kind, Map map)
        {
            bool found = CellFinder.TryFindRandomEdgeCellWith(
                cell => cell.Standable(map) && !cell.Fogged(map) && map.reachability.CanReachColony(cell),
                map, CellFinder.EdgeRoadChance_Neutral, out IntVec3 arrival);
            if (!found)
            {
                found = CellFinder.TryFindRandomEdgeCellWith(
                    cell => cell.Standable(map), map, CellFinder.EdgeRoadChance_Neutral, out arrival);
            }
            if (!found || !arrival.InBounds(map))
            {
                return null;
            }

            PawnGenerationRequest request = new PawnGenerationRequest(
                kind,
                Faction.OfPlayer,
                PawnGenerationContext.NonPlayer,
                map.Tile,
                forceGenerateNewPawn: true,
                canGeneratePawnRelations: false,
                allowAddictions: false,
                allowPregnant: false);

            Pawn pawn = PawnGenerator.GeneratePawn(request);
            if (pawn == null)
            {
                return null;
            }

            GenSpawn.Spawn(pawn, arrival, map);
            if (!pawn.Spawned)
            {
                return null;
            }
            MuelsyseIdentity.ClearArrivalState(pawn);
            GiveStaff(pawn);
            return pawn;
        }

        private static void GiveStaff(Pawn pawn)
        {
            if (pawn == null || pawn.equipment == null)
            {
                return;
            }
            MuelsyseEcoStaff.GiveBestStaff(pawn);
            if (pawn.equipment.Primary == null)
            {
                Log.Warning(LogPrefix + "ThingDef " + MuelsyseVisitorDefs.StaffDefName + " is missing; spawning her unarmed.");
            }
        }

        private static void QueueRaids(Map map)
        {
            if (map == null)
            {
                return;
            }
            if (Find.Storyteller == null || Find.Storyteller.incidentQueue == null || Find.TickManager == null)
            {
                return;
            }

            Faction mechs = Faction.OfMechanoids;
            if (mechs == null)
            {
                Log.Warning(LogPrefix + "no mechanoid faction; skipping the retaliatory raids.");
                return;
            }

            RaidStrategyDef assault = DefDatabase<RaidStrategyDef>.GetNamedSilentFail("ImmediateAttack");
            RaidStrategyDef breach = DefDatabase<RaidStrategyDef>.GetNamedSilentFail(MuelsyseVisitorDefs.BreachStrategyDefName);

            float basePoints = StorytellerUtility.DefaultThreatPointsNow(map);
            int now = Find.TickManager.TicksGame;

            for (int i = 0; i < MuelsyseVisitorDefs.RaidDelayTicks.Length; i++)
            {

                RaidStrategyDef strategy = (i == 1) ? breach : assault;

                IncidentParms parms = new IncidentParms();
                parms.target = map;
                parms.faction = mechs;
                parms.points = basePoints * MuelsyseVisitorDefs.RaidPointMultipliers[i];
                parms.raidStrategy = strategy;
                parms.raidArrivalMode = PawnsArrivalModeDefOf.EdgeWalkIn;
                parms.forced = true;
                parms.sendLetter = true;
                parms.canTimeoutOrFlee = true;

                int fireTick = now + MuelsyseVisitorDefs.RaidDelayTicks[i];
                bool queued = Find.Storyteller.incidentQueue.Add(IncidentDefOf.RaidEnemy, fireTick, parms);
                if (!queued)
                {
                    Log.Warning(LogPrefix + "could not queue raid wave " + (i + 1) + ".");
                }
            }
        }

        private static void Warn(TaggedString message)
        {
            Log.Warning(LogPrefix + message);
            Messages.Message(message, MessageTypeDefOf.NegativeEvent);
        }
    }
}
