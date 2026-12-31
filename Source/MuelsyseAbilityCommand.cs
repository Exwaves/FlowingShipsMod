using RimWorld;
using Verse;

namespace Muelsyse
{
    public sealed class MuelsyseAbilityCommand : Command_Ability
    {
        private readonly string originalCaption;
        private readonly string shortCaption;

        public MuelsyseAbilityCommand(Ability ability, Pawn pawn) : base(ability, pawn)
        {
            if (LanguageDatabase.activeLanguage?.folderName != LanguageDatabase.DefaultLangFolderName)
                return;

            string key = ability.def.defName + "_ButtonLabel";
            if (key.TryTranslate(out var caption) && !string.IsNullOrWhiteSpace(caption))
            {
                originalCaption = defaultLabel;
                shortCaption = caption;
            }
        }

        public override string LabelCap =>
            shortCaption != null && !devGizmo && defaultLabel == originalCaption
                ? shortCaption
                : base.LabelCap;
    }
}
