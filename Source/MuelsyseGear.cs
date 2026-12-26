using HarmonyLib;
using RimWorld;
using Verse;

namespace Muelsyse
{
    internal static class MuelsyseGear
    {
        internal static bool IsSignatureOutfit(ThingDef apparel) =>
            apparel?.defName is "Muelsyse_Cloth" or "Muelsyse_Cloth_WhiteTeal" or "Muelsyse_Cloth_BlackGold";

        internal static bool ApparelAllowed(Pawn pawn, ThingDef apparel)
        {
            if (MuelsyseIdentity.IsMuelsyse(pawn))
                return IsSignatureOutfit(apparel);
            if (MuelsyseWaterClone.IsWaterClone(pawn))
                return apparel?.defName == MuelsyseWaterClone.ApparelDefName;
            return !IsSignatureOutfit(apparel) && apparel?.defName != MuelsyseWaterClone.ApparelDefName;
        }

        internal static bool WeaponAllowed(Pawn pawn, ThingDef weapon) =>
            !MuelsyseWaterClone.IsWaterClone(pawn) &&
            (MuelsyseEcoStaff.TierOf(weapon) == 0 || MuelsyseIdentity.IsMuelsyse(pawn));

        internal static void Reconcile(Pawn pawn)
        {
            ThingOwner inventory = pawn.inventory?.GetDirectlyHeldThings();
            if (pawn.apparel != null)
            {
                var worn = pawn.apparel.WornApparel;
                ThingOwner apparelOwner = pawn.apparel.GetDirectlyHeldThings();
                for (int i = worn.Count - 1; i >= 0; i--)
                {
                    Apparel item = worn[i];
                    if (ApparelAllowed(pawn, item.def))
                        continue;
                    if (inventory != null && apparelOwner.TryTransferToContainer(item, inventory, canMergeWithExistingStacks: false))
                        continue;
                    if (pawn.Spawned)
                        apparelOwner.TryDrop(item, pawn.Position, pawn.Map, ThingPlaceMode.Near, out _);
                }
            }
            ThingWithComps weapon = pawn.equipment?.Primary;
            if (weapon != null && !WeaponAllowed(pawn, weapon.def) &&
                (inventory == null || !pawn.equipment.TryTransferEquipmentToContainer(weapon, inventory)) && pawn.Spawned)
            {
                pawn.equipment.TryDropEquipment(weapon, out _, pawn.Position);
            }
        }
    }

    [HarmonyPatch(typeof(Pawn_ApparelTracker), nameof(Pawn_ApparelTracker.Wear))]
    internal static class Patch_Pawn_ApparelTracker_Wear
    {
        private static bool Prefix(Pawn_ApparelTracker __instance, Apparel newApparel) =>
            MuelsyseGear.ApparelAllowed(__instance.pawn, newApparel?.def);
    }
}
