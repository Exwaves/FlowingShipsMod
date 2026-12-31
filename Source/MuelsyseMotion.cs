using System;
using System.Runtime.CompilerServices;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Muelsyse
{

    internal sealed class MuelsyseMotion
    {
        internal enum Group { None, Study, Guard, Idle, Craft, Garden, Build, Walk, Care, Chat, Drowsy }
        internal enum Pose
        {
            None, Study, StudyOne, StudyTwo, StudyRare,
            Guard, GuardOne, GuardTwo, GuardRare,
            IdleTwo, IdleRare, CraftOne, CraftTwo, CraftRare,
            GardenOne, GardenTwo, GardenRare, Build, BuildOne, BuildTwo, BuildRare,
            WalkOne, WalkRare, CareOne, CareTwo, CareRare,
            ChatOne, ChatTwo, ChatRare, DrowsyOne, DrowsyTwo, DrowsyRare,
            Study_Half, Study_Closed, Guard_Half, Guard_Closed, Build_Half, Build_Closed
        }

        private readonly record struct Sequence(Pose Base, Pose First, Pose Second, Pose Rare);
        private static readonly Sequence[] Actions =
        {
            default,
            new(Pose.Study, Pose.StudyOne, Pose.StudyTwo, Pose.StudyRare),
            new(Pose.Guard, Pose.GuardOne, Pose.GuardTwo, Pose.GuardRare),
            new(Pose.None, Pose.None, Pose.IdleTwo, Pose.IdleRare),
            new(Pose.None, Pose.CraftOne, Pose.CraftTwo, Pose.CraftRare),
            new(Pose.None, Pose.GardenOne, Pose.GardenTwo, Pose.GardenRare),
            new(Pose.Build, Pose.BuildOne, Pose.BuildTwo, Pose.BuildRare),
            new(Pose.None, Pose.WalkOne, Pose.None, Pose.WalkRare),
            new(Pose.None, Pose.CareOne, Pose.CareTwo, Pose.CareRare),
            new(Pose.None, Pose.ChatOne, Pose.ChatTwo, Pose.ChatRare),
            new(Pose.None, Pose.DrowsyOne, Pose.DrowsyTwo, Pose.DrowsyRare)
        };

        private Group group;
        private int lastTick, nextLook, nextRare, until;
        private bool second;
        private Pose action;
        internal Pose Current { get; private set; }

        internal void Reset()
        {
            Current = action = Pose.None;
            group = Group.None;
            until = lastTick = nextRare = nextLook = 0;
            second = false;
        }

        private static Group Activity(string job) => job switch
        {
            "Research" or "StudyItem" or "StudyInteract" or "AnalyzeItem" or "ApplyTechprint" or
            "OperateScanner" or "Hack" or "UseTelescope" or "Reading" => Group.Study,
            "Wait_Combat" or "ManTurret" or "Hunt" => Group.Guard,
            null or "Wait" or "Wait_Wander" or "GotoWander" or "GoForWalk" or "StandAndStare" or
            "Skygaze" or "ViewArt" or "Meditate" or "Pray" => Group.Idle,
            "DoBill" or "Repair" or "FixBrokenDownBuilding" or "Maintain" or "RearmTurret" or
            "PaintFloor" or "PaintBuilding" => Group.Craft,
            "Sow" or "Harvest" or "HarvestDesignated" or "PlantSeed" or "CutPlant" or
            "CutPlantDesignated" or "Replant" or "ExtractTree" or "Train" or "Tame" or
            "Milk" or "Shear" => Group.Garden,
            "Mine" or "FinishFrame" or "Deconstruct" or "DeconstructForBlueprint" or "BuildRoof" or
            "RemoveRoof" or "SmoothWall" or "SmoothFloor" or "OperateDeepDrill" or "RemoveFloor" or
            "RemoveFoundation" or "FillIn" => Group.Build,
            "Goto" or "HaulToCell" or "HaulToContainer" or "HaulToTransporter" or "HaulToPortal" or
            "UnloadInventory" or "Clean" or "ClearSnow" or "Refuel" or "RefuelAtomic" or "Follow" or
            "FollowClose" or "PrepareCaravan_GatherItems" => Group.Walk,
            "TendPatient" or "FeedPatient" or "Rescue" or "TakeDownedPawnToBedDrafted" or
            "TakeToBedToOperate" or "DeliverFood" or "VisitSickPawn" => Group.Care,
            "SocialRelax" or "StandAndBeSociallyActive" or "TradeWithPawn" or "UseCommsConsole" or
            "PrisonerAttemptRecruit" or "Play_Chess" or "Play_Poker" or "Play_GameOfUr" or
            "WatchTelevision" => Group.Chat,
            "LayDown" or "LayDownAwake" or "LayDownResting" => Group.Drowsy,
            _ => Group.None
        };

        private static Group Select(Pawn pawn, MuelsyseExpression face, out bool quiet)
        {
            quiet = false;
            if (face is not (MuelsyseExpression.Neutral or MuelsyseExpression.Alert or
                MuelsyseExpression.Thinking or MuelsyseExpression.Effort or MuelsyseExpression.Smile or
                MuelsyseExpression.Weary or MuelsyseExpression.Talk) || pawn.InMentalState ||
                pawn.stances?.curStance is Stance_Busy { verb: not null })
                return Group.None;

            Job job = pawn.CurJob;
            string name = job?.def?.defName;
            var kind = Activity(name);
            if (kind == Group.None) return kind;
            bool moving = pawn.pather?.MovingNow == true;
            bool medical = name == "DoBill" && job.bill is Bill_Medical;
            if (medical) kind = Group.Care;
            if (kind == Group.Care)
            {
                if (moving || (medical && pawn.jobs?.curDriver?.CurToilString != "DoRecipeWork"))
                    return Group.None;
                quiet = medical || name is "Rescue" or "TakeDownedPawnToBedDrafted" or "TakeToBedToOperate";
                return Group.Care;
            }
            if (kind == Group.Guard || (pawn.Drafted && kind is Group.Idle or Group.Walk))
            {
                quiet = moving || name == "Hunt";
                return Group.Guard;
            }
            if (moving)
                return kind == Group.Drowsy ? Group.None : Group.Walk;
            if (name == "DoBill" && pawn.jobs?.curDriver?.CurToilString != "DoRecipeWork")
                return Group.None;
            if (name == "Research" && pawn.jobs?.curDriver?.ActiveSkill != SkillDefOf.Intellectual)
                return Group.None;
            if (name == "Mine" && pawn.jobs?.curDriver?.ActiveSkill != SkillDefOf.Mining)
                return Group.None;
            if (kind == Group.Drowsy || pawn.needs?.rest?.CurLevelPercentage < 0.16f)
                return Group.Drowsy;
            if (face == MuelsyseExpression.Weary || pawn.needs?.mood?.CurLevelPercentage < 0.28f)
                return Group.None;
            quiet = name is "Meditate" or "Pray";
            return kind;
        }

        internal bool Tick(Pawn pawn, MuelsyseExpression face, int now, MuelsyseBlink blink)
        {
            var kind = Select(pawn, face, out bool quiet);
            return Advance(kind, pawn.thingIDNumber, now, blink.Phase, blink.Remaining(now),
                quiet, face == MuelsyseExpression.Talk);
        }

        private static uint Mix(int id, int tick)
        {
            uint x = unchecked((uint)Gen.HashCombineInt(id, tick));
            x ^= x >> 16;
            x = unchecked(x * 0x7feb352dU);
            return x ^ (x >> 15);
        }

        private bool Advance(Group kind, int id, int now, int lid, int remaining, bool quiet, bool speaking)
        {
            var before = Current;
            if (kind == Group.None)
            {
                if (group != Group.None) Reset();
                return before != Current;
            }
            if (kind != group || now < lastTick)
            {
                group = kind;
                uint seed = Mix(id, now);
                nextLook = now + 65 + (int)(seed % 70);
                nextRare = now + 660 + (int)((seed >> 8) % 541);
                second = (seed & 0x80000000U) != 0;
                until = 0;
                action = Pose.None;
            }
            lastTick = now;
            var set = Actions[(int)kind];
            if (until <= now || lid != 0 || speaking || (quiet && action == set.Rare))
                action = Pose.None;
            if (lid == 0 && !speaking && action == Pose.None && remaining >= 45)
            {
                if (!quiet && now >= nextRare)
                {
                    uint seed = Mix(id, now);
                    action = set.Rare;
                    until = now + (kind == Group.Drowsy ? 16 : 24) + (int)(seed % 14);
                    nextRare = now + 900 + (int)((seed >> 8) % 601);
                    nextLook = until + 75;
                }
                else if (now >= nextLook)
                {
                    uint seed = Mix(id, now);
                    action = second ? set.Second : set.First;
                    second = !second;
                    until = now + 21 + (int)(seed % 21);
                    nextLook = now + 108 + (int)((seed >> 8) % 106);
                }
            }
            Current = speaking ? Pose.None : lid != 0 ? (set.Base, lid) switch
            {
                (Pose.Study, 1) => Pose.Study_Half, (Pose.Study, _) => Pose.Study_Closed,
                (Pose.Guard, 1) => Pose.Guard_Half, (Pose.Guard, _) => Pose.Guard_Closed,
                (Pose.Build, 1) => Pose.Build_Half, (Pose.Build, _) => Pose.Build_Closed,
                _ => Pose.None
            } : action != Pose.None ? action : set.Base;
            return before != Current;
        }

        private sealed class Frames
        {
            private readonly Graphic[] south = new Graphic[Enum.GetValues<Pose>().Length];
            private readonly Graphic[] east = new Graphic[Enum.GetValues<Pose>().Length];

            internal Frames(Graphic head)
            {
                for (int i = 1; i < south.Length; i++)
                {
                    string prefix = "Muelsyse/Heads/Expressions/Motion/Muelsyse_" + (Pose)i;
                    south[i] = Load(prefix + "_south");
                    east[i] = Load(prefix + "_east");
                }

                Graphic Load(string path)
                {
                    if (ContentFinder<Texture2D>.Get(path, reportFailure: false) != null)
                        return GraphicDatabase.Get<Graphic_Single>(path, head.Shader, head.drawSize, head.color, head.colorTwo);
                    Log.WarningOnce("[Muelsyse] Missing motion frame " + path, GenText.StableStringHash(path));
                    return null;
                }
            }

            internal Graphic Get(Pose pose, bool horizontal) => (horizontal ? east : south)[(int)pose];
        }

        private static readonly ConditionalWeakTable<Graphic, Frames> Cache = new();
        private Frames frames;
        internal void Prepare(Graphic head) => frames = Cache.GetValue(head, static h => new Frames(h));
        internal Graphic Resolve(bool horizontal) => Current == Pose.None ? null : frames?.Get(Current, horizontal);
    }
}
