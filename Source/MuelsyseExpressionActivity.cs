using RimWorld;

namespace Muelsyse
{
    internal readonly record struct ExpressionSituation(
        string Job, string Toil, SkillDef ActiveSkill, bool Moving, bool Tired,
        bool Embarrassed, float Mood, int ToilTicks, bool InConversation, int ConversationTicks);

    internal static class MuelsyseExpressionActivity
    {
        internal const float LowMoodThreshold = 0.28f;

        internal static MuelsyseExpression Select(ExpressionSituation situation)
        {
            bool lowEnergy = situation.Tired || situation.Mood < LowMoodThreshold;
            switch (situation.Job)
            {
                case "Goto" when situation.Moving:
                case "AttackMelee" or "AttackStatic" when situation.Moving:
                case "Wait_Combat":
                    return MuelsyseExpression.Alert;
                case "AttackMelee":
                case "AttackStatic":
                    return MuelsyseExpression.Battle;
                case "Wait_Downed":
                    return MuelsyseExpression.Pain;
            }

            if (!situation.Moving)
            {
                switch (situation.Job)
                {
                    case "LayDown" when situation.Toil == "LayDown":
                        return MuelsyseExpression.Weary;
                    case "Ingest" when situation.Toil == "ChewIngestible":
                        return situation.ToilTicks % 24 < 8 ? MuelsyseExpression.Bite : MuelsyseExpression.Chew;
                    case "DoBill" when situation.Toil == "DoRecipeWork":
                    case "Research" when situation.ActiveSkill == SkillDefOf.Intellectual:
                        return lowEnergy ? MuelsyseExpression.Weary : MuelsyseExpression.Thinking;
                    case "Mine" when situation.ActiveSkill == SkillDefOf.Mining:
                        return MuelsyseExpression.Effort;
                    case "Wear" when situation.Toil == "MakeNewToils":
                    case "RemoveApparel" or "Strip" when situation.Toil == "Wait":
                        return situation.Embarrassed ? MuelsyseExpression.Blush : MuelsyseExpression.Effort;
                    case "SocialRelax" or "StandAndBeSociallyActive" when situation.Toil == "MakeNewToils":
                        if (situation.Embarrassed)
                            return MuelsyseExpression.Blush;
                        if (lowEnergy)
                            return MuelsyseExpression.Weary;
                        if (situation.InConversation && situation.ConversationTicks % 32 < 12)
                            return MuelsyseExpression.Talk;
                        return situation.Mood >= 0.50f ? MuelsyseExpression.Smile : MuelsyseExpression.Neutral;
                    case "Lovin" when situation.Toil == "MakeNewToils":
                    case "MLI_Jobs_MassLoveIn":
                    case "MLI_Jobs_SingleLoveIn":
                        return lowEnergy ? MuelsyseExpression.Weary : MuelsyseExpression.Blush;
                }
            }

            return Idle(situation.Embarrassed, lowEnergy);
        }

        internal static MuelsyseExpression Idle(bool embarrassed, bool tiredOrUnhappy)
        {
            if (embarrassed)
                return MuelsyseExpression.Blush;
            if (tiredOrUnhappy)
                return MuelsyseExpression.Weary;
            return MuelsyseExpression.Neutral;
        }
    }
}
