using RimWorld;
using Verse;

namespace Muelsyse
{
    [DefOf]
    internal static class MuelsyseSoundDefOf
    {
        public static SoundDef Muelsyse_FlowingShapeSummon;
        public static SoundDef Muelsyse_FlowingShapeDeparture;
        public static SoundDef Muelsyse_ReflowRescueCast;
        public static SoundDef Muelsyse_CondenseStart;
        public static SoundDef Muelsyse_EcoCouplingCast;
        public static SoundDef Muelsyse_NonEntropyAdaptationCast;

        static MuelsyseSoundDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(MuelsyseSoundDefOf));
        }
    }
}
