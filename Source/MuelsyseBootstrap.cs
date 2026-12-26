using System;
using HarmonyLib;
using Verse;

namespace Muelsyse
{

    [StaticConstructorOnStartup]
    public static class MuelsyseBootstrap
    {
        static MuelsyseBootstrap()
        {
            MuelsyseExpressionGraphics.ExcludeFacialAnimationForCustomFaces();
            var harmony = new Harmony("exwaves.muelsyse");
            int failed = 0;
            foreach (Type type in typeof(MuelsyseBootstrap).Assembly.GetTypes())
            {
                if (!type.IsDefined(typeof(HarmonyPatch), inherit: false))
                {
                    continue;
                }
                try
                {
                    harmony.CreateClassProcessor(type).Patch();
                }
                catch (Exception error)
                {
                    failed++;
                    Log.Error("[Muelsyse] Could not install " + type.Name + ": " + error);
                }
            }
            Log.Message(failed == 0
                ? "[Muelsyse] Harmony patches applied."
                : "[Muelsyse] Finished installing Harmony patches with " + failed + " failure(s).");
        }
    }
}
