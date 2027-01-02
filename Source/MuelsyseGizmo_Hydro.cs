using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Muelsyse
{

    [StaticConstructorOnStartup]
    public class GeneGizmo_Hydro : GeneGizmo_Resource
    {
        private bool draggingBar;
        private static readonly Color Panel = new Color(0.79f, 0.86f, 0.87f);
        private static readonly Color TitleTint = new Color(0.85f, 0.92f, 0.90f);
        private static readonly Color NumberTint = new Color(0.91f, 0.86f, 0.72f);
        private static readonly Color Divider = new Color(0.55f, 0.61f, 0.55f, 0.33f);
        private static readonly Texture2D Fill = SolidColorMaterials.NewSolidColorTexture(new Color(0.35f, 0.58f, 0.61f));
        private static readonly Texture2D HoverFill = SolidColorMaterials.NewSolidColorTexture(new Color(0.43f, 0.66f, 0.68f));
        private static readonly Texture2D Empty = SolidColorMaterials.NewSolidColorTexture(new Color(0.12f, 0.17f, 0.19f));
        private static readonly Texture2D Marker = SolidColorMaterials.NewSolidColorTexture(new Color(0.72f, 0.65f, 0.47f));
        private static Texture2D drop;
        private static readonly Color LowTint = new Color(1f, 0.75f, 0.41f);
        private Gene_Hydro.Flow lastFlow;
        protected override int Increments => 20;
        private int lastTarget = -1, nextRefresh;
        private float lastValue, lastMax, lastGoal;
        private string lastTooltip;

        public GeneGizmo_Hydro(Gene_Resource gene, List<IGeneResourceDrain> drainGenes, Color barColor, Color barHighlightColor)
            : base(gene, drainGenes, barColor, barHighlightColor)
        {
        }

        protected override bool DraggingBar
        {
            get => draggingBar;
            set => draggingBar = value;
        }

        public override GizmoResult GizmoOnGUI(Vector2 topLeft, float maxWidth, GizmoRenderParms parms)
        {
            Rect panel = new Rect(topLeft.x, topLeft.y, GetWidth(maxWidth), 75f);
            Rect inner = panel.ContractedBy(10f);
            Color color = GUI.color;
            GameFont font = Text.Font;
            TextAnchor anchor = Text.Anchor;
            bool wrap = Text.WordWrap;
            try
            {
                GUI.color = Color.white;
                Widgets.DrawWindowBackground(panel, Panel);
                int goal = ((Gene_Hydro)gene).AutoTarget;
                string label = Title;
                string value = BarLabel;
                string goalLabel = goal > 0 ? "→ " + goal : null;
                Text.Font = GameFont.Tiny;
                Text.WordWrap = false;
                float amountWidth = Mathf.Ceil(Text.CalcSize(value).x) + 2f;
                float goalWidth = goalLabel == null ? 0f : Mathf.Ceil(Text.CalcSize(goalLabel).x) + 6f;
                float available = inner.width - amountWidth - goalWidth - 3f;
                float inset = Text.CalcSize(label).x + 22f <= available ? 20f : 0f;
                if (inset > 0f)
                {
                    drop ??= ContentFinder<Texture2D>.Get("Muelsyse/VFX/CloneSkills/Drop");
                    GUI.color = new Color(.76f, .84f, .78f, .85f);
                    Widgets.DrawTextureFitted(new Rect(inner.x + 1f, inner.y + 4f, 14f, 17f), drop, .91f);
                }
                Text.Anchor = TextAnchor.MiddleRight;
                GUI.color = NumberTint;
                Widgets.Label(new Rect(inner.xMax - amountWidth, inner.y + 1f, amountWidth, 24f), value);
                if (goalLabel != null)
                {
                    GUI.color = new Color(1f, .81f, .43f);
                    Text.Anchor = TextAnchor.MiddleCenter;
                    Widgets.Label(new Rect(inner.x + available, inner.y + 1f, goalWidth, 24f), goalLabel);
                }
                Rect title = new Rect(inner.x + inset, inner.y, available - inset, 24f);
                Text.Font = GameFont.Small;
                if (Text.CalcSize(label).x > title.width) Text.Font = GameFont.Tiny;
                Text.Anchor = TextAnchor.MiddleLeft;
                GUI.color = TitleTint;
                Widgets.Label(title, label.Truncate(title.width));

                GUI.color = Color.white;
                Widgets.DrawLineHorizontal(inner.x + 1f, inner.y + 29f, inner.width - 2f, Divider);
                barRect = new Rect(inner.x, inner.y + 36f, inner.width, 16f);
                if (IsDraggable && gene.Max > 0f)
                {
                    float previous = Mathf.Clamp01(Target);
                    float target = previous;
                    Widgets.DraggableBar(barRect, Fill, HoverFill, Empty, Marker, ref draggingBar,
                        ValuePercent, ref target, GetBarThresholds(), Mathf.Max(1, Increments));
                    if (target != previous)
                        Target = target;
                }
                else
                {
                    Widgets.FillableBar(barRect, ValuePercent, Fill, Empty, doBorder: true);
                    foreach (float threshold in GetBarThresholds())
                    {
                        Widgets.DrawBoxSolid(new Rect(barRect.x + 3f + (barRect.width - 8f) * threshold,
                            barRect.yMax - 7f, 1f, 4f), Divider);
                    }
                }
                if (Mouse.IsOver(panel))
                    TooltipHandler.TipRegion(panel, GetTooltip, Gen.HashCombineInt(GetHashCode(), 8573612));
                return new GizmoResult(GizmoState.Clear);
            }
            finally
            {
                GUI.color = color;
                Text.Font = font;
                Text.Anchor = anchor;
                Text.WordWrap = wrap;
            }
        }

        protected override string GetTooltip()
        {
            var hydro = (Gene_Hydro)gene;
            var flow = hydro.CurrentFlow;
            float goal = WaterWork.Goal(hydro.pawn.CurJob, hydro);

            if (lastTooltip != null && flow == lastFlow && gene.Value == lastValue && gene.Max == lastMax && GenTicks.TicksGame < nextRefresh &&
                lastTarget == hydro.AutoTarget && lastGoal == goal)
                return lastTooltip;
            nextRefresh = GenTicks.TicksGame + 250;
            lastTarget = hydro.AutoTarget;
            lastGoal = goal;
            lastFlow = flow;
            lastValue = gene.Value;
            lastMax = gene.Max;
            return lastTooltip = BuildTooltip(flow);
        }

        private string BuildTooltip(Gene_Hydro.Flow flow)
        {
            string water = flow.Condensing ? "Muelsyse_SourceDew".Translate().Resolve()
                : flow.Swimming ? "Muelsyse_SourceSwim".Translate().Resolve()
                : flow.Walking ? "Muelsyse_SourceWalk".Translate().Resolve() : null;
            string sources = flow.Rain
                ? (water == null ? "Muelsyse_SourceRain".Translate().Resolve()
                    : "Muelsyse_SourceBoth".Translate("Muelsyse_SourceRain".Translate(), water).Resolve())
                : water ?? "Muelsyse_SourceNone".Translate().Resolve();
            bool empty = gene.Value <= Gene_Hydro.EmptyThreshold;
            bool full = gene.Value >= gene.Max;
            float rate = flow.PerDay;
            float current = (full && rate > 0f) || (empty && rate < 0f) ? 0f : rate;
            string amount = empty ? "0" : gene.Value < 0.01f ? "<0.01" : gene.Value.ToString("0.##");
            string text = gene.ResourceLabel.CapitalizeFirst().Colorize(ColoredText.TipSectionTitleColor)
                + "  " + amount + " / " + gene.MaxForDisplay
                + "\n" + "Muelsyse_HydroNet".Translate(current.ToString("+0;-0;0")).Resolve()
                + "\n" + "Muelsyse_HydroSource".Translate(sources).Resolve();
            if (rate < 0f)
                text += "\n" + "Muelsyse_HydroUntilStable".Translate(
                    Gene_Hydro.TimeRemaining(((Gene_Hydro)gene).UnspentExcess, -rate)).Resolve();
            else if (rate > 0f)
            {
                float goal = flow.Rain || lastGoal <= gene.Value ? gene.Max : lastGoal;
                text += "\n" + (full ? "Muelsyse_HydroFull".Translate().Resolve() :
                    "Muelsyse_HydroUntilGoal".Translate(goal, Gene_Hydro.TimeRemaining(goal - gene.Value, rate)).Resolve());
            }
            else text += "\n" + "Muelsyse_HydroStable".Translate().Resolve();

            text += "\n\n" + (lastTarget > 0 ? "Muelsyse_AutoGoal".Translate(lastTarget).Resolve() :
                "Muelsyse_AutoOff".Translate().Resolve());
            if (lastTarget > Gene_Hydro.StableLevel)
                text += "\n" + "Muelsyse_AutoReserve".Translate().Resolve();
            text += "\n" + "Muelsyse_AutoHint".Translate().Resolve()
                + "\n" + "Muelsyse_HydroCosts".Translate().Resolve();
            if (empty)
                text += "\n" + "Muelsyse_HydroEmpty".Translate().Resolve().Colorize(ColorLibrary.RedReadable);
            else if (gene.Value <= Gene_Hydro.WarnBelow)
                text += "\n" + "Muelsyse_HydroLow".Translate().Resolve().Colorize(LowTint);
            return text + "\n\n" + "Muelsyse_HydroDrain".Translate(Gene_Hydro.DailyLoss).Resolve()
                + "\n" + "Muelsyse_HydroRain".Translate(Gene_Hydro.RainGainPerDay).Resolve()
                + "\n" + "Muelsyse_HydroSwim".Translate(Gene_Hydro.SwimGainPerDay).Resolve()
                + "\n" + "Muelsyse_HydroDew".Translate(Gene_Hydro.DewGainPerHour).Resolve()
                + "\n\n" + (empty ? "" : "Muelsyse_HydroWhenDry".Translate().Resolve() + "\n")
                + "Muelsyse_HydroSafety".Translate().Resolve();
        }
    }
}
