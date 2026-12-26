using System.Collections.Generic;
using RimWorld;
using Verse;

namespace Muelsyse
{
    public class MuelsyseCompProperties_EcoStaffSkills : CompProperties
    {
        public List<AbilityDef> abilityDefs = new List<AbilityDef>();

        public MuelsyseCompProperties_EcoStaffSkills()
        {
            compClass = typeof(MuelsyseComp_EcoStaffSkills);
        }
    }

    public class MuelsyseComp_EcoStaffSkills : ThingComp
    {
        public MuelsyseCompProperties_EcoStaffSkills Props => (MuelsyseCompProperties_EcoStaffSkills)props;

        public override void Notify_Equipped(Pawn pawn)
        {
            base.Notify_Equipped(pawn);
            MuelsyseEcoStaffSkills.Sync(pawn);
        }

        public override void Notify_Unequipped(Pawn pawn)
        {
            base.Notify_Unequipped(pawn);
            MuelsyseEcoStaffSkills.Sync(pawn);
        }
    }

    public sealed class MuelsyseStaffSkillState : IExposable
    {
        internal List<AbilityDef> Owned = new List<AbilityDef>();
        internal Dictionary<AbilityDef, int> Cooldowns = new Dictionary<AbilityDef, int>();

        public void ExposeData()
        {
            Scribe_Collections.Look(ref Owned, "owned", LookMode.Def);
            Scribe_Collections.Look(ref Cooldowns, "cooldowns", LookMode.Def, LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                Owned ??= new List<AbilityDef>();
                Cooldowns ??= new Dictionary<AbilityDef, int>();
            }
        }
    }

    public static class MuelsyseEcoStaffSkills
    {
        public static readonly string[] AllSkillDefNames =
        {
            "Muelsyse_EcoCoupling",
            "Muelsyse_NonEntropyAdaptation"
        };

        public static void Sync(Pawn pawn)
        {
            Current.Game?.GetComponent<GameComponent_MuelsyseEcoStaffUpgrade>().SyncSkills(pawn);
        }

        internal static List<AbilityDef> GrantedByEquipment(Pawn pawn)
        {
            return MuelsyseIdentity.IsMuelsyse(pawn)
                ? pawn.equipment?.Primary?.TryGetComp<MuelsyseComp_EcoStaffSkills>()?.Props?.abilityDefs
                : null;
        }
    }
}
