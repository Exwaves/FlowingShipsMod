using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Muelsyse
{

    [HarmonyPatch(typeof(Hediff_Injury), nameof(Hediff_Injury.LabelBase), MethodType.Getter)]
    internal static class Patch_EcoStaffInjuryLabel
    {
        [HarmonyPostfix]
        private static void Postfix(Hediff_Injury __instance, ref string __result)
        {
            if (__instance.def?.defName == "Gunshot" && MuelsyseEcoStaff.TierOf(__instance.sourceDef) > 0)
                __result = "Muelsyse_EcoStaff_InjuryLabel".Translate();
        }
    }

    public static class MuelsyseEcoStaffDefs
    {
        public const string Tier1DefName = "Muelsyse_EcoStaff";
        public const string Tier2DefName = "Muelsyse_EcoStaffPlus";
        public const string Tier3DefName = "Muelsyse_EcoStaffUltra";

        public const int PlusSkillLevel = 18;

        public const int UltraSkillLevel = 20;

        public const string UpgradeMessageKey = "Muelsyse_EcoStaffUpgraded";
    }

    public static class MuelsyseEcoStaff
    {
        internal const QualityCategory ArrivalQuality = QualityCategory.Masterwork;

        public static int TierOf(ThingDef def)
        {
            if (def == null)
            {
                return 0;
            }
            if (def.defName == MuelsyseEcoStaffDefs.Tier1DefName)
            {
                return 1;
            }
            if (def.defName == MuelsyseEcoStaffDefs.Tier2DefName)
            {
                return 2;
            }
            if (def.defName == MuelsyseEcoStaffDefs.Tier3DefName)
            {
                return 3;
            }
            return 0;
        }

        public static string DefNameOfTier(int tier)
        {
            switch (tier)
            {
                case 2: return MuelsyseEcoStaffDefs.Tier2DefName;
                case 3: return MuelsyseEcoStaffDefs.Tier3DefName;
                default: return MuelsyseEcoStaffDefs.Tier1DefName;
            }
        }

        public static int DesiredTier(Pawn pawn)
        {
            if (pawn == null || pawn.skills == null)
            {
                return 1;
            }
            SkillRecord plants = pawn.skills.GetSkill(SkillDefOf.Plants);
            SkillRecord research = pawn.skills.GetSkill(SkillDefOf.Intellectual);
            if (plants == null || research == null)
            {
                return 1;
            }

            int lowest = Mathf.Min(plants.GetLevel(), research.GetLevel());
            if (lowest >= MuelsyseEcoStaffDefs.UltraSkillLevel)
            {
                return 3;
            }
            if (lowest >= MuelsyseEcoStaffDefs.PlusSkillLevel)
            {
                return 2;
            }
            return 1;
        }

        public static ThingWithComps Make(int tier) => Make(tier, QualityCategory.Normal);

        private static ThingWithComps Make(int tier, QualityCategory category)
        {
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(DefNameOfTier(tier));
            if (def == null)
            {
                Log.Warning("[Muelsyse] ThingDef " + DefNameOfTier(tier) + " is missing.");
                return null;
            }

            ThingWithComps staff = ThingMaker.MakeThing(def, null) as ThingWithComps;
            if (staff == null)
            {
                return null;
            }
            CompQuality quality = staff.GetComp<CompQuality>();
            if (quality != null)
            {
                quality.SetQuality(category, ArtGenerationContext.Colony);
            }
            return staff;
        }

        public static void GiveBestStaff(Pawn pawn)
        {
            if (pawn == null || pawn.equipment == null)
            {
                return;
            }
            ThingWithComps staff = Make(DesiredTier(pawn), ArrivalQuality);
            if (staff == null)
            {
                return;
            }
            TryEquip(pawn, staff);
        }

        public static bool GiveStaffIfUnarmed(Pawn pawn)
        {
            if (pawn == null || pawn.equipment == null)
            {
                return false;
            }
            if (pawn.equipment.Primary != null)
            {
                return false;
            }
            ThingWithComps staff = Make(DesiredTier(pawn), ArrivalQuality);
            if (staff == null)
            {
                return false;
            }
            return TryEquip(pawn, staff);
        }

        public static void Equip(Pawn pawn, ThingWithComps staff)
        {
            TryEquip(pawn, staff);
        }

        private static bool TryEquip(Pawn pawn, ThingWithComps staff)
        {
            Pawn_EquipmentTracker equipment = pawn?.equipment;
            if (equipment == null || staff == null || !MuelsyseGear.WeaponAllowed(pawn, staff.def))
            {
                return false;
            }
            ThingWithComps old = equipment.Primary;
            if (old == staff)
            {
                return true;
            }
            ThingOwner inventory = pawn.inventory?.GetDirectlyHeldThings();
            if (old != null && (inventory == null || !equipment.TryTransferEquipmentToContainer(old, inventory)))
            {
                DestroyUnheld(staff);
                return false;
            }
            try
            {
                equipment.AddEquipment(staff);
            }
            finally
            {
                if (equipment.Primary == staff)
                {
                    old?.Destroy();
                }
                else
                {
                    DestroyUnheld(staff);
                    if (old != null && equipment.Primary == null && inventory.Remove(old))
                    {
                        try
                        {
                            equipment.AddEquipment(old);
                        }
                        finally
                        {
                            if (!old.Destroyed && old.holdingOwner == null && !old.Spawned)
                            {
                                inventory.TryAdd(old, canMergeWithExistingStacks: false);
                            }
                        }
                    }
                }
            }
            return equipment.Primary == staff;
        }

        private static void DestroyUnheld(Thing staff)
        {
            if (!staff.Destroyed && !staff.Spawned && staff.holdingOwner == null)
            {
                staff.Destroy();
            }
        }

        public static bool TryUpgrade(Pawn pawn, bool announce)
        {
            if (pawn == null || pawn.equipment == null)
            {
                return false;
            }
            ThingWithComps current = pawn.equipment.Primary;
            int currentTier = TierOf(current?.def);
            if (currentTier == 0)
            {
                return false;
            }
            int desired = DesiredTier(pawn);
            if (desired <= currentTier)
            {
                return false;
            }

            ThingWithComps upgraded = Make(desired);
            if (upgraded == null)
            {
                return false;
            }
            upgraded.GetComp<CompCraftedEcoStaff>().Crafted = current.GetComp<CompCraftedEcoStaff>()?.Crafted == true;

            CompQuality oldQuality = current.GetComp<CompQuality>();
            if (oldQuality != null)
            {
                CompQuality newQuality = upgraded.GetComp<CompQuality>();
                if (newQuality != null && newQuality.Quality != oldQuality.Quality)
                {
                    newQuality.SetQuality(oldQuality.Quality, null);
                }
            }

            int max = upgraded.MaxHitPoints;
            if (max > 0 && current.MaxHitPoints > 0)
            {
                float fraction = (float)current.HitPoints / (float)current.MaxHitPoints;
                upgraded.HitPoints = Mathf.Clamp(Mathf.RoundToInt(max * fraction), 1, max);
            }

            if (!TryEquip(pawn, upgraded))
            {
                return false;
            }

            if (announce)
            {
                Messages.Message(
                    MuelsyseEcoStaffDefs.UpgradeMessageKey.Translate(pawn.Named("PAWN"), upgraded.LabelNoCount.Named("STAFF")),
                    pawn,
                    MessageTypeDefOf.PositiveEvent);
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(CompQuality), nameof(CompQuality.PostExposeData))]
    internal static class Patch_LegacyEcoStaffQuality
    {
        private static void Postfix(CompQuality __instance)
        {
            if (Scribe.mode == LoadSaveMode.PostLoadInit &&
                __instance.Quality == QualityCategory.Excellent &&
                MuelsyseEcoStaff.TierOf(__instance.parent.def) > 0 &&
                __instance.parent.GetComp<CompCraftedEcoStaff>()?.Crafted != true)
            {
                __instance.SetQuality(MuelsyseEcoStaff.ArrivalQuality, null);
            }
        }
    }

    public partial class GameComponent_MuelsyseEcoStaffUpgrade : GameComponent
    {
        private const int ScanIntervalTicks = 250;

        private readonly Game game;
        private readonly HashSet<Pawn> holders = new HashSet<Pawn>();
        private readonly List<Pawn> scratch = new List<Pawn>();
        private Dictionary<Pawn, MuelsyseStaffSkillState> skills = new Dictionary<Pawn, MuelsyseStaffSkillState>();
        private List<Pawn> savedPawns;
        private List<MuelsyseStaffSkillState> savedSkills;
        private bool hasSkillProvenance = true;

        public GameComponent_MuelsyseEcoStaffUpgrade(Game game)
        {
            this.game = game;
        }

        public override void ExposeData()
        {
            if (Scribe.mode == LoadSaveMode.Saving)
            {
                PruneSkills();
            }
            ExposeStaffReminder();
            Scribe_Values.Look(ref hasSkillProvenance, "hasStaffSkillProvenance", false);
            Scribe_Collections.Look(ref skills, "staffSkills", LookMode.Reference, LookMode.Deep,
                ref savedPawns, ref savedSkills);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                skills ??= new Dictionary<Pawn, MuelsyseStaffSkillState>();
            }
        }

        public override void GameComponentTick()
        {
            int tick = Find.TickManager.TicksGame;
            if (tick % ScanIntervalTicks == 0)
            {
                CheckUpgrade();
            }
            if (tick % GenDate.TicksPerHour != 0)
            {
                return;
            }
            scratch.AddRange(holders);
            foreach (Pawn pawn in scratch)
            {
                if (GameComponent_MuelsyseUnique.IsInGame(pawn))
                {
                    SyncSkills(pawn);
                }
                else
                {
                    holders.Remove(pawn);
                }
            }
            scratch.Clear();
            PruneSkills();
        }

        public override void StartedNewGame()
        {
            GiveStartingStaff();
            CheckUpgrade();
        }

        public override void LoadedGame()
        {
            var loadedPawns = new HashSet<Pawn>(GameComponent_MuelsyseUnique.GamePawns());
            foreach (Pawn pawn in loadedPawns)
            {
                if (!GameComponent_MuelsyseUnique.IsInGame(pawn))
                {
                    continue;
                }
                MuelsyseGear.Reconcile(pawn);
                if (droppedStaff == null && pawn.mindState?.droppedWeapon is Thing previous &&
                    MuelsyseEcoStaff.TierOf(pawn.equipment?.Primary?.def) == 0)
                    RememberDrop(pawn, previous);
                if (skills.ContainsKey(pawn) || MuelsyseEcoStaffSkills.GrantedByEquipment(pawn) != null)
                {
                    SyncSkills(pawn, adoptLegacy: !hasSkillProvenance);
                }
            }
            hasSkillProvenance = true;
            CheckUpgrade();
        }

        private static void GiveStartingStaff()
        {
            if (Current.Game == null)
            {
                return;
            }
            List<Pawn> colonists = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists;
            if (colonists == null)
            {
                return;
            }
            for (int i = 0; i < colonists.Count; i++)
            {
                Pawn pawn = colonists[i];
                if (pawn == null || pawn.Destroyed || !MuelsyseIdentity.IsMuelsyse(pawn))
                {
                    continue;
                }
                if (MuelsyseEcoStaff.GiveStaffIfUnarmed(pawn))
                {
                    Log.Message("[Muelsyse] gave the starting staff to " + pawn.LabelShortCap);
                }
            }
        }

        private void CheckUpgrade()
        {
            Pawn pawn = game.GetComponent<GameComponent_MuelsyseUnique>().LivingCharacter;
            if (pawn?.IsFreeColonist == true)
            {
                MuelsyseEcoStaff.TryUpgrade(pawn, announce: true);
            }
        }

        internal void SyncSkills(Pawn pawn, bool adoptLegacy = false)
        {
            if (pawn?.abilities == null || pawn.Dead || pawn.Destroyed)
            {
                return;
            }
            List<AbilityDef> granted = MuelsyseEcoStaffSkills.GrantedByEquipment(pawn);
            if (granted?.Count > 0)
            {
                holders.Add(pawn);
            }
            else
            {
                holders.Remove(pawn);
            }
            if (!skills.TryGetValue(pawn, out MuelsyseStaffSkillState state))
            {
                if (granted == null || granted.Count == 0)
                {
                    return;
                }
                state = new MuelsyseStaffSkillState();
                skills.Add(pawn, state);
            }

            int now = Find.TickManager.TicksGame;
            for (int i = state.Owned.Count - 1; i >= 0; i--)
            {
                AbilityDef def = state.Owned[i];
                if (granted?.Contains(def) == true)
                {
                    continue;
                }
                state.Owned.RemoveAt(i);
                Ability ability = pawn.abilities.GetAbility(def);
                if (ability != null && ability.sourcePrecept == null)
                {
                    if (ability.CooldownTicksRemaining > 0)
                    {
                        state.Cooldowns[def] = now + ability.CooldownTicksRemaining;
                    }
                    pawn.abilities.RemoveAbility(def);
                }
            }

            if (granted == null)
            {
                return;
            }
            foreach (AbilityDef def in granted)
            {
                if (def == null)
                {
                    continue;
                }
                Ability ability = pawn.abilities.GetAbility(def, includeTemporary: true);
                if (ability == null)
                {
                    pawn.abilities.GainAbility(def);
                    ability = pawn.abilities.GetAbility(def);
                    if (ability != null && !state.Owned.Contains(def))
                    {
                        state.Owned.Add(def);
                    }
                }
                else if (adoptLegacy && pawn.abilities.GetAbility(def) == ability && ability.sourcePrecept == null &&
                    !state.Owned.Contains(def))
                {

                    state.Owned.Add(def);
                }
                if (state.Owned.Contains(def) && ability != null && state.Cooldowns.Remove(def, out int deadline) &&
                    deadline - now > ability.CooldownTicksRemaining)
                {
                    ability.StartCooldown(deadline - now);
                }
            }
        }

        private void PruneSkills()
        {
            int now = Find.TickManager.TicksGame;
            foreach (var entry in skills)
            {
                if (!GameComponent_MuelsyseUnique.IsInGame(entry.Key) ||
                    (entry.Value.Owned.Count == 0 && !HasFutureCooldown(entry.Value, now)))
                {
                    scratch.Add(entry.Key);
                }
            }
            foreach (Pawn pawn in scratch)
            {
                skills.Remove(pawn);
            }
            scratch.Clear();
        }

        private static bool HasFutureCooldown(MuelsyseStaffSkillState state, int now)
        {
            foreach (int deadline in state.Cooldowns.Values)
            {
                if (deadline > now)
                {
                    return true;
                }
            }
            return false;
        }
    }

    [HarmonyPatch]
    internal static class Patch_StunHandler_CanBeStunnedByDamage
    {
        public static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(StunHandler), "CanBeStunnedByDamage", new[] { typeof(DamageDef) });
        }

        [HarmonyPostfix]
        public static void Postfix(StunHandler __instance, DamageDef def, ref bool __result)
        {
            if (__result || def == null || def.defName == null)
            {
                return;
            }
            if (!def.defName.StartsWith("Muelsyse_EcoBolt"))
            {
                return;
            }
            if (!(__instance.parent is Pawn pawn) || pawn.Downed || pawn.Dead)
            {
                return;
            }
            __result = true;
        }
    }
}
