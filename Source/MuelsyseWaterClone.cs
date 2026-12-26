using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Muelsyse
{

    public static class MuelsyseWaterClone
    {
        public const string RaceDefName = "Muelsyse_WaterClone";
        public const string SwarmKindDefName = "Muelsyse_WaterCloneSwarm";
        public const string HeadTypeDefName = "Muelsyse_WaterHead";
        public const string ApparelDefName = "Muelsyse_WaterCloth";
        public const string DisplayNameKey = "Muelsyse_WaterClone_DisplayName";

        public const int FixedSkillLevel = 8;

        public static readonly Color WaterColor = Color.white;

        public static bool IsWaterClone(Pawn pawn)
        {
            return pawn != null && pawn.def != null && pawn.def.defName == RaceDefName;
        }

        public static bool IsPersistent(Pawn pawn) =>
            IsWaterClone(pawn) && pawn.kindDef?.defName == RaceDefName;

        internal static bool IsSwarm(Pawn pawn) =>
            IsWaterClone(pawn) && pawn.kindDef?.defName == SwarmKindDefName;

        internal static bool CanActForPlayer(Pawn pawn) =>
            pawn.Faction == Faction.OfPlayer && pawn.HostFaction == null && pawn.Spawned &&
            !pawn.Dead && !pawn.InMentalState &&
            (IsPersistent(pawn) ||
                Current.Game?.GetComponent<GameComponent_MuelsyseUnique>()?.LivingCharacter is { } owner &&
                owner.Map == pawn.Map && owner.Faction == pawn.Faction && owner.HostFaction == null);

        public static void EnsureBaseTrackers(Pawn pawn)
        {
            if (!IsWaterClone(pawn))
            {
                return;
            }
            EnsureStory(pawn);
            EnsureSkills(pawn);
            EnsureWorkSettings(pawn);
            EnsureAbilities(pawn);
        }

        public static void ApplyAtGeneration(Pawn pawn)
        {
            if (!IsWaterClone(pawn))
            {
                return;
            }
            EnsureStory(pawn);
            EnsureSkills(pawn);
            EnsureWorkSettings(pawn);
            EnsureAbilities(pawn);
            ApplyFixedSkills(pawn);
            ApplyAppearance(pawn);
            pawn.training = null;
        }

        public static void ApplyAtSpawn(Pawn pawn)
        {
            if (!IsWaterClone(pawn))
            {
                return;
            }
            EnsureStory(pawn);
            EnsureSkills(pawn);
            EnsureWorkSettings(pawn);
            EnsureAbilities(pawn);
            if (!IsPersistent(pawn))
            {
                ApplyFixedSkills(pawn);
            }
            EnsureCloneAbilities(pawn);
            ApplyAppearance(pawn);
            if (!IsPersistent(pawn) || !pawn.workSettings.EverWork)
            {
                ApplyWorkPriorities(pawn);
            }
            ApplyApparel(pawn);
            pawn.training = null;
            if (pawn.Drawer != null && pawn.Drawer.renderer != null)
            {
                pawn.Drawer.renderer.SetAllGraphicsDirty();
            }
        }

        private static void EnsureStory(Pawn pawn)
        {
            if (pawn.story == null)
            {
                pawn.story = new Pawn_StoryTracker(pawn);
            }
        }

        private static void EnsureSkills(Pawn pawn)
        {
            if (pawn.skills == null)
            {
                pawn.skills = new Pawn_SkillTracker(pawn);
            }
        }

        private static void EnsureWorkSettings(Pawn pawn)
        {
            if (pawn.workSettings == null)
            {
                pawn.workSettings = new Pawn_WorkSettings(pawn);
            }
        }

        private static void EnsureAbilities(Pawn pawn)
        {
            if (pawn.abilities == null)
            {
                pawn.abilities = new Pawn_AbilityTracker(pawn);
            }
        }

        internal static void EnsureCloneAbilities(Pawn pawn)
        {
            if (!IsPersistent(pawn) && !IsSwarm(pawn)) return;
            EnsureAbilities(pawn);
            if (IsPersistent(pawn))
                pawn.abilities.GainAbility(DefDatabase<AbilityDef>.GetNamed("Muelsyse_CopySkills"));
            var def = MuelsyseCloneAbilityDefOf.Muelsyse_ReflowRescue;
            pawn.abilities.GainAbility(def);
            Current.Game?.GetComponent<GameComponent_WaterCloneLifetime>()?.SyncReflow(pawn.abilities.GetAbility(def));
        }

        private static void ApplyAppearance(Pawn pawn)
        {
            HeadTypeDef head = DefDatabase<HeadTypeDef>.GetNamedSilentFail(HeadTypeDefName);
            if (head != null)
            {
                pawn.story.headType = head;
            }
            pawn.story.bodyType = BodyTypeDefOf.Thin;
            pawn.story.hairDef = HairDefOf.Bald;
            pawn.story.skinColorOverride = WaterColor;
            pawn.story.SkinColorBase = WaterColor;
            UpdateDefaultName(pawn);
        }

        internal static void UpdateDefaultName(Pawn pawn)
        {
            string translated = DisplayNameKey.Translate();
            if (pawn.Name == null ||
                (pawn.Name is NameSingle old && old.Name != translated &&
                    old.Name is "水分身" or "water clone" or "流形" or "flowing shape"))
            {
                pawn.Name = new NameSingle(translated);
            }
        }

        private static void ApplyFixedSkills(Pawn pawn)
        {
            if (pawn.skills == null || pawn.skills.skills == null)
            {
                return;
            }
            List<SkillRecord> list = pawn.skills.skills;
            for (int i = 0; i < list.Count; i++)
            {
                SkillRecord record = list[i];
                if (record == null)
                {
                    continue;
                }
                record.levelInt = FixedSkillLevel;
                record.passion = Passion.None;
                record.xpSinceLastLevel = 0f;
                record.xpSinceMidnight = 0f;
            }
        }

        public static void ApplyWorkPriorities(Pawn pawn)
        {
            if (pawn.workSettings == null)
            {
                return;
            }
            pawn.workSettings.EnableAndInitializeIfNotAlreadyInitialized();
            WorkTypeDef research = WorkTypeDefOf.Research;
            WorkTypeDef darkStudy = DefDatabase<WorkTypeDef>.GetNamedSilentFail("DarkStudy");
            foreach (WorkTypeDef workType in DefDatabase<WorkTypeDef>.AllDefsListForReading)
            {
                if (workType == null || pawn.WorkTypeIsDisabled(workType))
                {
                    continue;
                }
                int priority = workType == research || workType == darkStudy ? 0 : Pawn_WorkSettings.DefaultPriority;
                if (pawn.workSettings.GetPriority(workType) != priority)
                {
                    pawn.workSettings.SetPriority(workType, priority);
                }
            }
        }

        public static void ApplyApparel(Pawn pawn)
        {
            if (pawn.apparel == null)
            {
                return;
            }
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(ApparelDefName);
            if (def == null)
            {
                return;
            }
            List<Apparel> worn = pawn.apparel.WornApparel;
            bool hasIt = false;
            for (int i = 0; i < worn.Count; i++)
            {
                if (worn[i] != null && worn[i].def == def)
                {
                    hasIt = true;
                    break;
                }
            }
            if (!hasIt)
            {
                Apparel apparel = ThingMaker.MakeThing(def) as Apparel;
                if (apparel != null)
                {
                    pawn.apparel.Wear(apparel, dropReplacedApparel: false);
                }
            }
        }

        public static int RemainingLifetimeSeconds(Pawn pawn)
        {
            return Current.Game?.GetComponent<GameComponent_WaterCloneLifetime>()?.RemainingSeconds(pawn) ?? -1;
        }

        public static void FinalizeSummoned(Pawn pawn)
        {
            if (pawn == null)
            {
                return;
            }
            if (pawn.apparel != null)
            {
                List<Apparel> worn = pawn.apparel.WornApparel;
                for (int i = worn.Count - 1; i >= 0; i--)
                {
                    if (!MuelsyseWaterCloneRules.IsOwnCoat(worn[i]))
                    {
                        worn[i].Destroy(DestroyMode.Vanish);
                    }
                }
            }
            pawn.equipment?.DestroyAllEquipment(DestroyMode.Vanish);
            pawn.inventory?.DestroyAll();
            if (pawn.Spawned)
            {
                ApplyApparel(pawn);
            }
        }
    }
}
