using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI.Group;

namespace Muelsyse
{
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.DynamicDrawPhaseAt))]
    internal static class Patch_Pawn_DynamicDrawPhaseAt_CloneFormation
    {
        private static bool Prefix(Pawn __instance)
        {
            return !MuelsyseWaterClone.IsWaterClone(__instance) ||
                __instance.Map?.GetComponent<MuelsyseCloneSkillVfx>()?.IsForming(__instance) != true;
        }
    }

    internal static class WaterCloneGate
    {

        [ThreadStatic]
        public static Pawn CurrentRenderPawn;
    }

    [HarmonyPatch(typeof(PawnComponentsUtility), nameof(PawnComponentsUtility.CreateInitialComponents))]
    internal static class Patch_CreateInitialComponents
    {
        [HarmonyPrefix]
        public static void Prefix(Pawn pawn)
        {
            MuelsyseWaterClone.EnsureBaseTrackers(pawn);
        }

        [HarmonyPostfix]
        public static void Postfix(Pawn pawn)
        {
            MuelsyseWaterClone.ApplyAtGeneration(pawn);
        }
    }

    [HarmonyPatch(typeof(PawnGenerator), "GenerateNewPawnInternal")]
    internal static class Patch_PawnGenerator_CloneWorkDefaults
    {
        private static void Postfix(Pawn __result)
        {
            if (MuelsyseWaterClone.IsPersistent(__result))
            {
                MuelsyseWaterClone.ApplyWorkPriorities(__result);
            }
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.SpawnSetup))]
    internal static class Patch_Pawn_SpawnSetup
    {
        [HarmonyPostfix]
        public static void Postfix(Pawn __instance)
        {
            if (__instance.Spawned)
            {
                GameComponent_MuelsyseUnique.Observe(__instance);

                if (MuelsyseIdentity.IsMuelsyse(__instance))
                {
                    __instance.abilities?.GainAbility(MuelsyseSwimDefOf.Muelsyse_Swim);
                    __instance.abilities?.GainAbility(MuelsyseSwimDefOf.Muelsyse_Condense);
                    if (WaterWork.Condensing(__instance))
                        __instance.Map.GetComponent<MuelsyseCloneSkillVfx>()?.BeginCondensing(__instance);

                    if (__instance.CurJob is { } job && job.def == MuelsyseSwimDefOf.Muelsyse_Swim.jobDef)
                        job.swimming = MuelsyseWaterWalking.IsSurfaceWater(__instance.Position, __instance.Map);
                }
            }
            if (!MuelsyseWaterClone.IsWaterClone(__instance))
            {
                return;
            }
            if (__instance.drafter == null && __instance.Spawned)
            {
                __instance.drafter = new Pawn_DraftController(__instance);
            }
            MuelsyseWaterClone.ApplyAtSpawn(__instance);
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.CanTakeOrder), MethodType.Getter)]
    internal static class Patch_Pawn_CanTakeOrder
    {
        [HarmonyPostfix]
        public static void Postfix(Pawn __instance, ref bool __result)
        {
            if (MuelsyseWaterClone.IsWaterClone(__instance))
            {
                __result = MuelsyseWaterClone.CanActForPlayer(__instance);
            }
        }
    }

    [HarmonyPatch]
    internal static class Patch_JobGiver_Work_PawnCanUseWorkGiver
    {
        public static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(JobGiver_Work), "PawnCanUseWorkGiver", new[] { typeof(Pawn), typeof(WorkGiver) });
        }

        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            MethodInfo isColonist = AccessTools.PropertyGetter(typeof(Pawn), nameof(Pawn.IsColonist));
            List<CodeInstruction> checks = code.FindAll(instruction => instruction.Calls(isColonist));
            if (checks.Count != 1)
            {
                Log.Warning("[Muelsyse] Could not identify the colonist check in the work scheduler.");
                return code;
            }
            checks[0].opcode = OpCodes.Call;
            checks[0].operand = AccessTools.Method(typeof(Patch_JobGiver_Work_PawnCanUseWorkGiver), nameof(CanUseColonistWork));
            return code;
        }

        private static bool CanUseColonistWork(Pawn pawn) => pawn.IsColonist || MuelsyseWaterClone.IsWaterClone(pawn);

        [HarmonyFinalizer]
        public static Exception Finalizer(Pawn pawn, WorkGiver giver, ref bool __result, Exception __exception)
        {
            if (__exception == null || !MuelsyseWaterClone.IsWaterClone(pawn))
            {
                return __exception;
            }
            string name = giver?.def?.defName ?? "<unknown>";
            Log.WarningOnce("[Muelsyse] Flowing Shape could not use work giver " + name + ": " + __exception,
                Gen.HashCombineInt(1320290315, name.GetHashCode()));
            __result = false;
            return null;
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    internal static class Patch_Pawn_GetGizmos
    {
        [HarmonyPostfix]
        public static void Postfix(Pawn __instance, ref IEnumerable<Gizmo> __result)
        {
            if (!MuelsyseWaterClone.IsWaterClone(__instance))
            {
                return;
            }
            __result = WithCloneCommands(__result, __instance);
        }

        private static IEnumerable<Gizmo> WithCloneCommands(IEnumerable<Gizmo> original, Pawn pawn)
        {
            bool hasCopyCommand = false;
            bool hasRescueCommand = false;
            if (original != null)
            {
                foreach (Gizmo gizmo in original)
                {
                    hasCopyCommand |= gizmo is Command_Ability { Ability: MuelsyseAbility_CopySkills };
                    hasRescueCommand |= gizmo is Command_Ability { Ability: MuelsyseAbility_ReflowRescue };
                    yield return gizmo;
                }
            }
            if (!hasCopyCommand && MuelsyseWaterClone.IsPersistent(pawn) && MuelsyseWaterClone.CanActForPlayer(pawn) &&
                pawn.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed("Muelsyse_CopySkills")) is Ability copy)
            {
                foreach (Command command in copy.GetGizmos())
                {
                    yield return command;
                }
            }
            if (!hasRescueCommand && pawn.Spawned && pawn.Faction == Faction.OfPlayer && pawn.HostFaction == null &&
                pawn.abilities?.GetAbility(MuelsyseCloneAbilityDefOf.Muelsyse_ReflowRescue) is Ability rescue)
            {
                foreach (Command command in rescue.GetGizmos())
                    yield return command;
            }
            Command_Toggle draft = BuildDraftToggle(pawn);
            if (draft != null)
            {
                yield return draft;
            }
            if (pawn.Drafted)
            {
                foreach (Gizmo gizmo2 in PawnAttackGizmoUtility.GetAttackGizmos(pawn))
                {
                    yield return gizmo2;
                }
            }
            foreach (Gizmo gizmo in CaravanFormingUtility.GetGizmos(pawn))
            {
                yield return gizmo;
            }
        }

        private static Command_Toggle BuildDraftToggle(Pawn pawn)
        {
            if (pawn.drafter == null)
            {
                return null;
            }
            Command_Toggle command = new Command_Toggle();
            command.hotKey = KeyBindingDefOf.Command_ColonistDraft;
            command.isActive = () => pawn.drafter != null && pawn.drafter.Drafted;
            command.toggleAction = delegate
            {
                if (pawn.drafter != null)
                {
                    pawn.drafter.Drafted = !pawn.drafter.Drafted;
                }
            };
            command.defaultDesc = "CommandToggleDraftDesc".Translate();
            command.icon = TexCommand.Draft;
            command.turnOnSound = SoundDefOf.DraftOn;
            command.turnOffSound = SoundDefOf.DraftOff;
            command.groupKeyIgnoreContent = 81729172;
            command.defaultLabel = (pawn.Drafted ? "CommandUndraftLabel" : "CommandDraftLabel").Translate();
            command.tutorTag = pawn.Drafted ? "Undraft" : "Draft";
            if (pawn.Downed)
            {
                command.Disable("IsIncapped".Translate(pawn.LabelShort, pawn));
            }
            else if (pawn.Deathresting)
            {
                command.Disable("IsDeathresting".Translate(pawn.Named("PAWN")));
            }
            else if (!pawn.Drafted && !MuelsyseWaterClone.CanActForPlayer(pawn))
            {
                command.Disable("Muelsyse_WaterClone_CannotDraftHere".Translate());
            }
            else if (pawn.GetLord()?.AllowsDrafting(pawn) is { Accepted: false } report)
            {
                command.Disable(report.Reason);
            }
            return command;
        }
    }

    [HarmonyPatch(typeof(PawnAttackGizmoUtility), "CanOrderPlayerPawn")]
    internal static class Patch_PawnAttackGizmoUtility_CanOrderPlayerPawn
    {
        [HarmonyPostfix]
        public static void Postfix(Pawn pawn, ref bool __result)
        {
            if (MuelsyseWaterClone.IsWaterClone(pawn))
            {
                __result = MuelsyseWaterClone.CanActForPlayer(pawn);
            }
        }
    }

    [HarmonyPatch(typeof(FloatMenuUtility), nameof(FloatMenuUtility.GetMeleeAttackAction))]
    internal static class Patch_FloatMenuUtility_GetMeleeAttackAction
    {
        [HarmonyPostfix]
        public static void Postfix(Pawn pawn, LocalTargetInfo target, ref string failStr, ref System.Action __result)
        {
            if (__result != null || !MuelsyseWaterClone.IsWaterClone(pawn) || !MuelsyseWaterClone.CanActForPlayer(pawn))
            {
                return;
            }
            if (failStr != "CannotOrderNonControlledLower".Translate())
            {
                return;
            }
            string innerFail = null;
            System.Action retry = FloatMenuUtility.GetMeleeAttackAction(pawn, target, out innerFail, ignoreControlled: true);
            if (retry != null)
            {
                failStr = innerFail;
                __result = retry;
            }
        }
    }

    [HarmonyPatch(typeof(Pawn_DraftController), nameof(Pawn_DraftController.Drafted), MethodType.Setter)]
    internal static class Patch_Pawn_DraftController_CloneDrafted
    {
        private static bool Prefix(Pawn_DraftController __instance, bool value)
        {
            Pawn pawn = __instance.pawn;
            return !value || !MuelsyseWaterClone.IsWaterClone(pawn) || MuelsyseWaterClone.CanActForPlayer(pawn);
        }
    }

    [HarmonyPatch(typeof(Pawn_DraftController), nameof(Pawn_DraftController.DraftControllerTickInterval))]
    internal static class Patch_Pawn_DraftController_CloneSeparation
    {
        private static void Postfix(Pawn_DraftController __instance)
        {
            if (__instance.Drafted && MuelsyseWaterClone.IsSwarm(__instance.pawn) &&
                !MuelsyseWaterClone.CanActForPlayer(__instance.pawn))
            {
                __instance.Drafted = false;
            }
        }
    }

    [HarmonyPatch(typeof(PawnRenderTree), "SetupDynamicNodes")]
    internal static class Patch_PawnRenderTree_SetupDynamicNodes
    {
        [HarmonyPrefix]
        public static void Prefix(PawnRenderTree __instance, out Pawn __state)
        {
            __state = WaterCloneGate.CurrentRenderPawn;
            WaterCloneGate.CurrentRenderPawn = __instance.pawn;
        }

        [HarmonyFinalizer]
        public static void Finalizer(Pawn __state)
        {
            WaterCloneGate.CurrentRenderPawn = __state;
        }
    }

    [HarmonyPatch]
    internal static class Patch_HarAddon_HasGene
    {
        private static readonly System.Type WrapperType =
            AccessTools.TypeByName("AlienRace.ExtendedGraphics.ExtendedGraphicsPawnWrapper");
        private static readonly System.Reflection.PropertyInfo WrappedPawn =
            WrapperType == null ? null : AccessTools.Property(WrapperType, "WrappedPawn");

        private static bool Prepare() => WrappedPawn != null && TargetMethod() != null;

        private static System.Reflection.MethodBase TargetMethod() =>
            AccessTools.Method(WrapperType, "HasGene", new[] { typeof(GeneDef) });

        private static bool Prefix(object __instance, ref bool __result)
        {
            if (WrappedPawn.GetValue(__instance) is not Pawn pawn || pawn.genes != null ||
                !MuelsyseWaterClone.IsWaterClone(pawn))
                return true;

            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(DynamicPawnRenderNodeSetup_Apparel), nameof(DynamicPawnRenderNodeSetup_Apparel.HumanlikeOnly), MethodType.Getter)]
    internal static class Patch_DynamicSetup_Apparel_HumanlikeOnly
    {
        [HarmonyPostfix]
        public static void Postfix(ref bool __result)
        {
            if (MuelsyseWaterClone.IsWaterClone(WaterCloneGate.CurrentRenderPawn))
            {
                __result = false;
            }
        }
    }

    [HarmonyPatch(typeof(DynamicPawnRenderNodeSetup_Genes), nameof(DynamicPawnRenderNodeSetup_Genes.HumanlikeOnly), MethodType.Getter)]
    internal static class Patch_DynamicSetup_Genes_HumanlikeOnly
    {
        [HarmonyPostfix]
        public static void Postfix(ref bool __result)
        {
            if (MuelsyseWaterClone.IsWaterClone(WaterCloneGate.CurrentRenderPawn))
            {
                __result = false;
            }
        }
    }

    [HarmonyPatch(typeof(DynamicPawnRenderNodeSetup_Traits), nameof(DynamicPawnRenderNodeSetup_Traits.HumanlikeOnly), MethodType.Getter)]
    internal static class Patch_DynamicSetup_Traits_HumanlikeOnly
    {
        [HarmonyPostfix]
        public static void Postfix(ref bool __result)
        {
            if (MuelsyseWaterClone.IsWaterClone(WaterCloneGate.CurrentRenderPawn))
            {
                __result = false;
            }
        }
    }

    [HarmonyPatch(typeof(PawnRenderTree), nameof(PawnRenderTree.ShouldAddNodeToTree))]
    internal static class Patch_PawnRenderTree_ShouldAddNodeToTree
    {
        [HarmonyPostfix]
        public static void Postfix(PawnRenderTree __instance, PawnRenderNodeProperties props, ref bool __result)
        {
            if (__result || props == null)
            {
                return;
            }
            if (props.pawnType != PawnRenderNodeProperties.RenderNodePawnType.HumanlikeOnly)
            {
                return;
            }
            if (MuelsyseWaterClone.IsWaterClone(__instance.pawn))
            {
                __result = true;
            }
        }
    }

    [HarmonyPatch(typeof(AutoUndrafter), "ShouldAutoUndraft")]
    internal static class Patch_AutoUndrafter_ShouldAutoUndraft
    {
        [HarmonyPrefix]
        public static bool Prefix(Pawn ___pawn, ref bool __result)
        {
            if (!MuelsyseWaterClone.IsWaterClone(___pawn))
            {
                return true;
            }
            __result = false;
            return false;
        }
    }

    [HarmonyPatch]
    internal static class Patch_WaterCloneSkillExperience
    {
        public static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(SkillRecord), nameof(SkillRecord.Learn));
            yield return AccessTools.Method(typeof(SkillRecord), nameof(SkillRecord.Interval));
        }

        [HarmonyPrefix]
        public static bool Prefix(Pawn ___pawn)
        {
            return !MuelsyseWaterClone.IsWaterClone(___pawn);
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.PreApplyDamage))]
    internal static class Patch_WaterCloneBurnImmunity
    {
        [HarmonyPrefix]
        public static bool Prefix(Pawn __instance, ref DamageInfo dinfo, ref bool absorbed)
        {
            if (!MuelsyseWaterClone.IsWaterClone(__instance) ||
                (dinfo.Def.hediff?.defName != "Burn" && dinfo.Def.hediffSkin?.defName != "Burn" &&
                 dinfo.Def.hediffSolid?.defName != "Burn"))
            {
                return true;
            }
            absorbed = true;
            return false;
        }
    }

    [HarmonyPatch(typeof(RaceProperties), nameof(RaceProperties.SpecialDisplayStats))]
    internal static class Patch_WaterCloneLeatherStats
    {
        [HarmonyPostfix]
        public static IEnumerable<StatDrawEntry> Postfix(IEnumerable<StatDrawEntry> stats, ThingDef parentDef)
        {
            foreach (StatDrawEntry stat in stats)
            {
                yield return stat;
            }
            if (parentDef.defName != MuelsyseWaterClone.RaceDefName || parentDef.race.leatherDef != null)
            {
                yield break;
            }
            StatDef leather = StatDefOf.LeatherAmount;
            yield return new StatDrawEntry(leather.category, leather.LabelCap, "0", leather.description,
                leather.displayPriorityInCategory);
            yield return new StatDrawEntry(StatCategoryDefOf.BasicsPawn, "LeatherType".Translate(),
                "None".Translate(), "Stat_Race_LeatherType_Desc".Translate(), 3550);
        }
    }
}
