using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace Muelsyse
{
    internal sealed class CopySkillsPreview
    {
        private const int WindowId = 829435702;
        private const float Width = 262f;
        private const float CursorGap = 40f;
        private const float Line = 23f;
        private const float Header = 58f;
        private static readonly Color Gain = new Color(0.51f, 0.91f, 0.62f);
        private static readonly Color Loss = new Color(1f, 0.53f, 0.5f);
        private static readonly Color Muted = new Color(0.76f, 0.81f, 0.83f);
        private readonly record struct Row(string Label, int Old, int Next)
        {
            public int Delta => Next - Old;
        }

        private readonly List<Row> changes = new List<Row>(12);
        private readonly Action draw;
        private int lastTarget = -1;
        private int lastTick;
        private int shown;
        private float height;
        private string title, summary, footer;

        internal CopySkillsPreview() => draw = Draw;

        internal void Show(Pawn shape, Pawn source)
        {
            int now = GenTicks.TicksGame;
            if (lastTarget != source.thingIDNumber || now - lastTick >= 12)
            {
                lastTarget = source.thingIDNumber;
                lastTick = now;
                Rebuild(shape, source);
            }

            Vector2 cursor = UI.MousePositionOnUIInverted;
            float x = cursor.x + CursorGap;
            if (x + Width > UI.screenWidth - 8f)
                x = cursor.x - Width - CursorGap;
            float y = Mathf.Clamp(cursor.y + 6f, 8f, UI.screenHeight - height - 42f);
            Rect rect = new Rect(Mathf.Max(8f, x), y, Width, height);
            Find.WindowStack.ImmediateWindow(WindowId, rect, WindowLayer.Super, draw, doBackground: false);
        }

        private void Rebuild(Pawn shape, Pawn source)
        {
            changes.Clear();
            int up = 0;
            foreach (SkillRecord skill in shape.skills.skills)
            {
                int before = skill.Level;
                int level = MuelsyseAbility_CopySkills.CopiedLevel(source, skill.def);
                int after = skill.TotallyDisabled ? 0 : Mathf.Clamp(level + skill.Aptitude, 0, 20);
                if (before == after)
                    continue;
                if (after > before)
                    up++;
                changes.Add(new Row(skill.def.LabelCap, before, after));
            }
            shown = Math.Min(changes.Count, 12);

            if (shown < changes.Count)
                changes.Sort(CompareMagnitude);
            changes.Sort(0, shown, GainsFirst);
            height = Header + Line * shown + 35f;
            title = "Muelsyse_CopyPreview".Translate(source.LabelShortCap);
            summary = changes.Count == 0 ? "Muelsyse_CopyUnchanged".Translate()
                : "Muelsyse_CopyChanges".Translate(up, changes.Count - up);
            footer = (changes.Count > shown ? "Muelsyse_CopyTopChanges" : "Muelsyse_CopyOverwrites").Translate();
        }

        private static int CompareMagnitude(Row a, Row b)
        {
            int magnitude = Math.Abs(b.Delta).CompareTo(Math.Abs(a.Delta));
            return magnitude != 0 ? magnitude : string.CompareOrdinal(a.Label, b.Label);
        }

        private static readonly IComparer<Row> GainsFirst = Comparer<Row>.Create(static (a, b) =>
        {
            int direction = (b.Delta > 0).CompareTo(a.Delta > 0);
            return direction != 0 ? direction : CompareMagnitude(a, b);
        });

        private void Draw()
        {
            Color saved = GUI.color;
            GameFont font = Text.Font;
            TextAnchor anchor = Text.Anchor;
            bool wrap = Text.WordWrap;
            try
            {
                GUI.color = Color.white;
                Widgets.DrawWindowBackground(new Rect(0f, 0f, Width, height));
                Text.WordWrap = false;
                Text.Font = GameFont.Small;
                Text.Anchor = TextAnchor.MiddleLeft;
                GUI.color = new Color(0.75f, 0.92f, 0.96f);
                Widgets.Label(new Rect(12f, 5f, Width - 24f, 25f), title.Truncate(Width - 24f));
                Text.Font = GameFont.Tiny;
                GUI.color = Muted;
                Widgets.Label(new Rect(12f, 29f, Width - 24f, 21f), summary);
                Widgets.DrawLineHorizontal(12f, Header - 5f, Width - 24f, Muted.ToTransparent(0.3f));
                for (int i = 0; i < shown; i++)
                {
                    Row row = changes[i];
                    float y = Header + i * Line;
                    GUI.color = Color.white;
                    if ((i & 1) == 0)
                        Widgets.DrawBoxSolid(new Rect(7f, y, Width - 14f, Line), Color.white.ToTransparent(0.045f));
                    Text.Anchor = TextAnchor.MiddleLeft;
                    Text.Font = GameFont.Small;
                    Widgets.Label(new Rect(12f, y, 118f, Line), row.Label.Truncate(118f));
                    Text.Anchor = TextAnchor.MiddleRight;
                    GUI.color = Muted;
                    Widgets.Label(new Rect(132f, y, 26f, Line), row.Old.ToStringCached());
                    Widgets.Label(new Rect(159f, y, 22f, Line), "→");
                    GUI.color = row.Delta > 0 ? Gain : Loss;
                    Widgets.Label(new Rect(182f, y, 26f, Line), row.Next.ToStringCached());
                    Text.Font = GameFont.Tiny;
                    Widgets.Label(new Rect(210f, y, 39f, Line),
                        row.Delta > 0 ? "+" + row.Delta.ToStringCached() : row.Delta.ToStringCached());
                }
                Text.Anchor = TextAnchor.MiddleLeft;
                Text.Font = GameFont.Tiny;
                GUI.color = Muted;
                Widgets.Label(new Rect(12f, height - 29f, Width - 24f, 22f), footer);
            }
            finally
            {
                GUI.color = saved;
                Text.WordWrap = wrap;
                Text.Anchor = anchor;
                Text.Font = font;
            }
        }
    }
}
