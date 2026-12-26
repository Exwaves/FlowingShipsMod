using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace Muelsyse
{

    public static class MuelsyseIdentity
    {
        public const string RaceDefName = "Muelsyse";
        public const string DisplayName = "缪尔赛思";

        public const string ChildhoodDefName = "Muelsyse_Childhood";
        public const string AdulthoodDefName = "Muelsyse_Adulthood";

        private static readonly string[] AllowedTraits =
        {
            "TooSmart",
            "Kind",
            "Muelsyse_AsWater"
        };

        private static readonly (string skill, int level, Passion passion)[] SkillTable =
        {
            ("Intellectual", 11, Passion.Major),
            ("Plants",        7, Passion.Major),

            ("Construction",  0, Passion.None),
            ("Social",        6, Passion.Minor),
            ("Shooting",      8, Passion.Minor),
            ("Medicine",      8, Passion.Minor),
            ("Artistic",      5, Passion.Minor),
            ("Cooking",       4, Passion.None),
            ("Animals",       3, Passion.None),
            ("Crafting",      3, Passion.None),
            ("Melee",         0, Passion.None),
            ("Mining",        0, Passion.None)
        };

        public static bool IsMuelsyse(Pawn pawn)
        {
            return pawn != null && pawn.def != null && pawn.def.defName == RaceDefName;
        }

        internal static void ClearArrivalState(Pawn pawn)
        {
            if (!IsMuelsyse(pawn) || pawn.Dead)
            {
                return;
            }
            pawn.relations?.ClearAllRelations();
            pawn.health?.Reset();
            pawn.Drawer?.renderer?.SetAllGraphicsDirty();
        }

        public static void Apply(Pawn pawn)
        {
            if (!IsMuelsyse(pawn) || pawn.story == null || pawn.skills == null)
            {
                return;
            }

            ApplyBackstory(pawn);
            ApplyName(pawn);
            ApplyTraits(pawn);

            MuelsyseGenes.Apply(pawn);
            ApplySkills(pawn);
            MuelsyseHediffCleanup.StripSterilized(pawn);

            pawn.Notify_DisabledWorkTypesChanged();
            pawn.skills.Notify_SkillDisablesChanged();
            pawn.skills.DirtyAptitudes();
            pawn.Drawer?.renderer?.SetAllGraphicsDirty();
        }

        private static void ApplyBackstory(Pawn pawn)
        {
            BackstoryDef child = DefDatabase<BackstoryDef>.GetNamedSilentFail(ChildhoodDefName);
            BackstoryDef adult = DefDatabase<BackstoryDef>.GetNamedSilentFail(AdulthoodDefName);

            if (child != null && pawn.story.Childhood != child)
            {
                pawn.story.Childhood = child;
            }
            if (adult != null && pawn.story.Adulthood != adult)
            {
                pawn.story.Adulthood = adult;
            }
        }

        private static void ApplyName(Pawn pawn)
        {

            NameSingle current = pawn.Name as NameSingle;
            if (current == null || current.Name != DisplayName)
            {
                pawn.Name = new NameSingle(DisplayName);
            }
        }

        private static void ApplyTraits(Pawn pawn)
        {

            for (int i = pawn.story.traits.allTraits.Count - 1; i >= 0; i--)
            {
                Trait existing = pawn.story.traits.allTraits[i];
                if (existing.sourceGene != null)
                {
                    continue;
                }
                if (!AllowedTraits.Contains(existing.def.defName))
                {
                    pawn.story.traits.RemoveTrait(existing, unsuppressConflicts: true);
                }
            }

            foreach (string traitName in AllowedTraits)
            {
                TraitDef def = DefDatabase<TraitDef>.GetNamedSilentFail(traitName);
                if (def == null)
                {
                    Log.Warning("[Muelsyse] missing TraitDef: " + traitName);
                    continue;
                }
                if (pawn.story.traits.allTraits.Any(t => t.def == def))
                {
                    continue;
                }
                pawn.story.traits.GainTrait(new Trait(def, 0, forced: true));
            }
        }

        private static void ApplySkills(Pawn pawn)
        {
            foreach ((string skillName, int level, Passion passion) in SkillTable)
            {
                SkillDef def = DefDatabase<SkillDef>.GetNamedSilentFail(skillName);
                if (def == null)
                {
                    Log.Warning("[Muelsyse] missing SkillDef: " + skillName);
                    continue;
                }
                SkillRecord record = pawn.skills.GetSkill(def);
                if (record == null)
                {
                    continue;
                }
                record.levelInt = level;
                record.passion = passion;
                record.xpSinceLastLevel = 0f;
                record.xpSinceMidnight = 0f;
            }
        }
    }
}
