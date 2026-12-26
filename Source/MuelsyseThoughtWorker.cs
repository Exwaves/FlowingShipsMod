using RimWorld;
using Verse;

namespace Muelsyse
{

    public class ThoughtWorker_RainOutside : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (!MuelsyseIdentity.IsMuelsyse(p) || !p.Spawned)
            {
                return ThoughtState.Inactive;
            }

            Map map = p.Map;
            if (map == null || map.weatherManager == null)
            {
                return ThoughtState.Inactive;
            }

            return map.weatherManager.RainRate > 0f;
        }
    }
}
