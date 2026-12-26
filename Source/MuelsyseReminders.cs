using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace Muelsyse
{
    public sealed class MuelsyseSettings : ModSettings
    {
        public bool warnLowWater = true;
        public bool showLostStaff = true;
        public bool showCopyPreview = true;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref warnLowWater, "warnLowWater", true);
            Scribe_Values.Look(ref showLostStaff, "showLostStaff", true);
            Scribe_Values.Look(ref showCopyPreview, "showCopyPreview", true);
        }
    }

    public sealed class MuelsyseMod : Mod
    {
        internal static MuelsyseSettings Settings { get; private set; }

        public MuelsyseMod(ModContentPack content) : base(content)
        {
            Settings = GetSettings<MuelsyseSettings>();
        }

        public override string SettingsCategory() => "Muelsyse_SettingsTitle".Translate();

        public override void DoSettingsWindowContents(Rect inRect)
        {
            var listing = new Listing_Standard();
            listing.Begin(inRect);
            listing.Label("Muelsyse_SettingsReminders".Translate());
            listing.GapLine();
            listing.CheckboxLabeled("Muelsyse_SettingsWater".Translate(), ref Settings.warnLowWater);
            listing.Label("Muelsyse_SettingsWaterDesc".Translate(Gene_Hydro.WarnBelow, Gene_Hydro.RearmAt));
            listing.Gap();
            listing.CheckboxLabeled("Muelsyse_SettingsStaff".Translate(), ref Settings.showLostStaff);
            listing.Label("Muelsyse_SettingsStaffDesc".Translate());
            listing.Gap();
            listing.CheckboxLabeled("Muelsyse_SettingsCopyPreview".Translate(), ref Settings.showCopyPreview);
            listing.Label("Muelsyse_SettingsCopyPreviewDesc".Translate());
            listing.End();
        }
    }

    public partial class GameComponent_MuelsyseEcoStaffUpgrade
    {
        private Thing droppedStaff;
        private int droppedBy = -1;
        private bool staffReminderDismissed;

        internal void RememberDrop(Pawn pawn, Thing item)
        {
            if (pawn?.Faction != Faction.OfPlayer || !MuelsyseIdentity.IsMuelsyse(pawn) ||
                MuelsyseEcoStaff.TierOf(item?.def) == 0)
                return;
            droppedStaff = item;
            droppedBy = pawn.thingIDNumber;
            staffReminderDismissed = false;
        }

        internal void ForgetDrop()
        {
            droppedStaff = null;
            droppedBy = -1;
            staffReminderDismissed = false;
        }

        private void ExposeStaffReminder()
        {
            if (Scribe.mode == LoadSaveMode.Saving && droppedStaff != null &&
                (droppedStaff.Destroyed || droppedStaff.MapHeld == null || !Find.Maps.Contains(droppedStaff.MapHeld)))
                ForgetDrop();

            Scribe_References.Look(ref droppedStaff, "muelsyseDroppedStaff");
            Scribe_Values.Look(ref droppedBy, "muelsyseDroppedBy", -1);
            Scribe_Values.Look(ref staffReminderDismissed, "muelsyseStaffReminderDismissed", false);
        }

        internal Thing StaffToLocate
        {
            get
            {
                if (staffReminderDismissed || droppedStaff == null || droppedStaff.Destroyed ||
                    !droppedStaff.Spawned || !Find.Maps.Contains(droppedStaff.Map))
                    return null;
                Pawn pawn = game.GetComponent<GameComponent_MuelsyseUnique>()?.LivingCharacter;
                if (pawn == null || pawn.thingIDNumber != droppedBy || !pawn.Spawned ||
                    !pawn.IsFreeColonist || pawn.Faction != Faction.OfPlayer || pawn.Downed ||
                    pawn.InMentalState || MuelsyseEcoStaff.TierOf(pawn.equipment?.Primary?.def) != 0 ||
                    (pawn.CurJobDef == JobDefOf.Equip && pawn.CurJob.targetA.Thing == droppedStaff))
                    return null;
                return droppedStaff;
            }
        }

        internal void DismissStaffReminder() => staffReminderDismissed = true;
    }

    public sealed class Alert_MuelsyseLostStaff : Alert
    {
        private static GameComponent_MuelsyseEcoStaffUpgrade Tracker =>
            Current.Game?.GetComponent<GameComponent_MuelsyseEcoStaffUpgrade>();

        public override AlertReport GetReport()
        {
            if (MuelsyseMod.Settings?.showLostStaff == false || Tracker?.StaffToLocate is not Thing item)
                return AlertReport.Inactive;
            return AlertReport.CulpritIs(item);
        }

        public override string GetLabel() => "Muelsyse_StaffAlert".Translate();

        public override TaggedString GetExplanation()
        {
            Thing item = Tracker?.StaffToLocate;
            if (item == null)
                return TaggedString.Empty;
            TaggedString text = "Muelsyse_StaffAlertDesc".Translate(item.LabelCap);
            if (item.IsForbidden(Faction.OfPlayer))
                text += "\n\n" + "Muelsyse_StaffForbidden".Translate();
            return text;
        }

        public override string GetJumpToTargetsText => "Muelsyse_StaffLocate".Translate();

        protected override void OnClick()
        {
            if (Event.current.button == 1)
            {
                Tracker?.DismissStaffReminder();
                Recalculate();
                return;
            }
            base.OnClick();
        }
    }
}
