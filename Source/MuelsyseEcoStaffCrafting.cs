using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Muelsyse
{
    [HarmonyPatch(typeof(GenRecipe), "PostProcessProduct")]
    internal static class Patch_EcoStaffRecipeProduct
    {
        private static void Prefix(RecipeDef recipeDef, Pawn worker, ref Thing product)
        {
            if (recipeDef.defName != "Muelsyse_MakeEcoStaff" ||
                product.def.defName != MuelsyseEcoStaffDefs.Tier1DefName)
                return;

            Pawn muelsyse = Current.Game?.GetComponent<GameComponent_MuelsyseUnique>()?.LivingCharacter;
            int tier = MuelsyseEcoStaff.DesiredTier(muelsyse);
            if (tier == 1)
                return;

            ThingDef def = DefDatabase<ThingDef>.GetNamed(MuelsyseEcoStaff.DefNameOfTier(tier));
            Thing staff = ThingMaker.MakeThing(def);
            staff.stackCount = product.stackCount;
            staff.Notify_RecipeProduced(worker);
            product.Destroy();
            product = staff;
        }
    }

    public sealed class CompCraftedEcoStaff : ThingComp
    {
        internal bool Crafted;

        public override void Notify_RecipeProduced(Pawn pawn) => Crafted = true;

        public override void PostExposeData() => Scribe_Values.Look(ref Crafted, "muelsyseStaffCrafted", false);

        public override void Notify_Equipped(Pawn pawn)
        {
            base.Notify_Equipped(pawn);
            if (MuelsyseIdentity.IsMuelsyse(pawn))
                Current.Game?.GetComponent<GameComponent_MuelsyseEcoStaffUpgrade>()?.ForgetDrop();
        }

        public override void Notify_Unequipped(Pawn pawn)
        {
            base.Notify_Unequipped(pawn);
            if (pawn.Downed && !pawn.Dead)
                Current.Game?.GetComponent<GameComponent_MuelsyseEcoStaffUpgrade>()?.RememberDrop(pawn, parent);
        }
    }

    public sealed class EcoStaffIngredientValueGetter : IngredientValueGetter
    {

        public override float ValuePerUnitOf(ThingDef ingredient) => 1f;

        public override string BillRequirementsDescription(RecipeDef recipe, IngredientCount ingredient) =>
            ingredient.Summary;
    }

    public sealed class EcoStaffRecipeCounter : RecipeWorkerCounter
    {
        private RecipeWorkerCounter plusCounter;
        private RecipeWorkerCounter ultraCounter;

        public override int CountProducts(Bill_Production bill) =>
            base.CountProducts(bill) + PlusCounter.CountProducts(bill) + UltraCounter.CountProducts(bill);

        public override bool CanPossiblyStore(Bill_Production bill, ISlotGroup slotGroup) =>
            base.CanPossiblyStore(bill, slotGroup) || PlusCounter.CanPossiblyStore(bill, slotGroup) ||
            UltraCounter.CanPossiblyStore(bill, slotGroup);

        private RecipeWorkerCounter PlusCounter => plusCounter ??= ForTier(2);
        private RecipeWorkerCounter UltraCounter => ultraCounter ??= ForTier(3);

        private static RecipeWorkerCounter ForTier(int tier)
        {

            ThingDef def = DefDatabase<ThingDef>.GetNamed(MuelsyseEcoStaff.DefNameOfTier(tier));
            return new RecipeWorkerCounter
            {
                recipe = new RecipeDef { products = new List<ThingDefCountClass> { new(def, 1) } }
            };
        }
    }
}
