using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Muelsyse
{

    [HarmonyPatch(typeof(ScenPart_GameStartDialog), nameof(ScenPart_GameStartDialog.PostGameStart))]
    internal static class MuelsyseOpeningWindowPatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var ctor = AccessTools.Constructor(typeof(Dialog_NodeTree),
                new[] { typeof(DiaNode), typeof(bool), typeof(bool), typeof(string) });
            foreach (var instruction in instructions)
            {
                if (instruction.opcode == OpCodes.Newobj && Equals(instruction.operand, ctor))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.Method(typeof(MuelsyseOpeningWindowPatch), nameof(Create));
                }
                yield return instruction;
            }
        }

        private static Dialog_NodeTree Create(DiaNode node, bool delay, bool radio, string title)
        {
            if (!delay && Find.Scenario != null && GameComponent_MuelsyseVisitor.IsSoloStart())
                return new Dialog_MuelsyseStory(node, false, radio);
            return new Dialog_NodeTree(node, delay, radio, title);
        }
    }

    internal sealed class Dialog_MuelsyseStory : Dialog_NodeTree
    {
        private static readonly Color Gold = new Color32(237, 209, 151, 255);
        private static readonly Color Teal = new Color32(143, 198, 186, 255);
        private static readonly Color Ink = new Color32(12, 31, 34, 255);
        private static readonly Color Paper = new Color32(237, 241, 230, 255);

        private static readonly AccessTools.FieldRef<DiaOption, string> Label =
            AccessTools.FieldRefAccess<DiaOption, string>("text");
        private static readonly Action<DiaOption> Activate =
            AccessTools.MethodDelegate<Action<DiaOption>>(AccessTools.Method(typeof(DiaOption), "Activate"));

        private readonly string filename;
        private bool initialized;
        private Texture2D art;
        private Texture2D corner, divider, caption;
        private readonly GUIContent[] paragraphs;
        private readonly Rect[] lines;
        private readonly bool columns;
        private readonly Rect[] buttons;
        private GUIStyle body, button;
        private Rect imageRect, textArea;
        private float inset, buttonHeight, columnRule;

        internal Dialog_MuelsyseStory(DiaNode node, bool visitor, bool radio) : base(node, false, radio)
        {
            filename = visitor ? "Visitor.png" : "Opening.png";
            preventDrawTutor = true;
            var parts = node.text.Resolve().Replace("\r", "").Split('\n', StringSplitOptions.RemoveEmptyEntries);
            paragraphs = Array.ConvertAll(parts, part => new GUIContent(part));
            lines = new Rect[parts.Length];
            columns = !visitor && paragraphs.Length >= 6;
            buttons = new Rect[node.options.Count];
        }

        public override void WindowOnGUI()
        {
            if (!initialized)
            {
                initialized = true;
                try
                {
                    string path = Path.Combine(LoadedModManager.GetMod<MuelsyseMod>().Content.RootDir, "1.7", "Story", filename);
                    art = Texture2D.LoadFromFile(path);
                    if (art == null || art.width < 16) throw new InvalidDataException(path);
                    art.Apply(updateMipmaps: true, makeNoLongerReadable: true);
                    art.wrapMode = TextureWrapMode.Clamp;
                    art.filterMode = FilterMode.Trilinear;
                    corner = ContentFinder<Texture2D>.Get("UI/MuelsyseStory/Corner");
                    divider = ContentFinder<Texture2D>.Get("UI/MuelsyseStory/Divider");
                    caption = ContentFinder<Texture2D>.Get("UI/MuelsyseStory/Caption");
                    body = new GUIStyle(Text.fontStyles[(int)GameFont.Small]) {
                        alignment = TextAnchor.UpperLeft, wordWrap = true
                    };
                    button = new GUIStyle(body) { alignment = TextAnchor.MiddleCenter, wordWrap = false };
                    SetInitialSizeAndPosition();
                    if (art != null)
                    {
                        doWindowBackground = false;
                        screenFillColor = new Color(0.01f, 0.04f, 0.06f, 0.74f);
                    }
                }
                catch (Exception error)
                {
                    ReleaseArt();
                    Log.Warning("[Muelsyse] Using standard story dialog: " + error);
                }
            }
            base.WindowOnGUI();
        }

        private void ReleaseArt()
        {
            if (art != null) UnityEngine.Object.Destroy(art);
            art = null;
        }

        protected override float Margin => art != null ? 0f : base.Margin;
        public override void PostClose()
        {
            ReleaseArt();
            base.PostClose();
        }

        public override Vector2 InitialSize
        {
            get
            {
                if (art == null) return base.InitialSize;
                float maxH = Mathf.Floor(UI.screenHeight * 0.95f);
                float maxW = Mathf.Floor(Mathf.Min(UI.screenWidth * 0.94f, maxH * 1.48f));
                float scale = Mathf.Clamp(maxH / 1000f, 0.74f, 1.55f);
                inset = Mathf.Round(62f * scale);
                buttonHeight = Mathf.Round(34f * scale + 5f);
                button.fontSize = Mathf.RoundToInt(16f * scale + 1f);
                int size = Mathf.RoundToInt(16f * scale + (columns ? 0 : 1f));

                for (; size >= 10; size--)
                {
                    body.fontSize = size;
                    for (float w = maxW; w >= maxW * 0.68f; w -= 12f)
                    {
                        float y = Mathf.Round((w - 8f) * 9f / 16f) + 4f;
                        float pad = Mathf.Round(24f * scale);
                        float textH = Measure(w - 2f * inset, y + pad, Mathf.Round(4f * scale));
                        float buttonY = Mathf.Ceil(y + pad + textH + 12f * scale);
                        float h = buttonY + buttonHeight + Mathf.Round(19f * scale);
                        if (h > maxH) continue;
                        imageRect = new Rect(4, 4, w - 8f, y - 4f);
                        ArrangeButtons(w, buttonY);
                        return new Vector2(w, h);
                    }
                }

                ReleaseArt();
                doWindowBackground = true;
                screenFillColor = Color.clear;
                return base.InitialSize;
            }
        }

        private float Measure(float width, float top, float spacing)
        {
            float gap = Mathf.Round(inset * 0.60f);

            float part = columns ? Mathf.Floor((width - gap) * 0.53f) : width;
            columnRule = inset + part + gap / 2f;
            int split = columns ? paragraphs.Length / 2 : paragraphs.Length;
            float x = inset, y = top, bottom = top;
            for (int i = 0; i < paragraphs.Length; i++)
            {
                if (i == split)
                {
                    x += part + gap;
                    part = width - part - gap;
                    y = top;
                }
                float h = Mathf.Ceil(body.CalcHeight(paragraphs[i], part));
                lines[i] = new Rect(x, y, part, h + 2f);
                bottom = Mathf.Max(bottom, lines[i].yMax);
                y += h + spacing;
            }
            textArea = new Rect(inset, top, width, bottom - top);
            return textArea.height;
        }

        private void ArrangeButtons(float width, float y)
        {
            float gap = Mathf.Round(buttonHeight * 0.30f);
            float space = width - 2 * inset - gap * (buttons.Length - 1);
            float x = width - inset;
            for (int i = buttons.Length - 1; i >= 0; i--)
            {
                float w = button.CalcSize(new GUIContent(Label(curNode.options[i]))).x + buttonHeight;
                w = Mathf.Min(Mathf.Max(w, buttonHeight * 3f), Mathf.Floor(space / buttons.Length));
                buttons[i] = new Rect(x - w, y, w, buttonHeight);
                x -= w + gap;
            }
        }

        public override void DoWindowContents(Rect rect)
        {
            if (art == null) { base.DoWindowContents(rect); return; }
            Color old = GUI.color;
            try
            {
                GUI.color = Color.white;
                Widgets.DrawBoxSolid(rect, Ink);
                GUI.DrawTexture(imageRect, art, ScaleMode.ScaleToFit);
                float seam = imageRect.yMax;
                GUI.DrawTexture(new Rect(4, seam, rect.width - 8, rect.height - seam - 4), caption);
                GUI.color = Gold;
                Widgets.DrawBox(rect);
                Widgets.DrawLineHorizontal(3, seam, rect.width - 6);
                GUI.color = new Color(0.9f, 0.8f, 0.57f, 0.56f);
                Widgets.DrawBox(rect.ContractedBy(3));
                if (columns) Widgets.DrawLineVertical(columnRule, textArea.y + 4f, textArea.height - 8f);
                GUI.color = Color.white;
                float d = inset * 2.15f;
                GUI.DrawTexture(new Rect((rect.width - d) / 2f, seam - d * 2 / 15f, d, d * 4 / 15f), divider);
                for (int i = 0; i < 4; i++)
                {
                    bool flipX = (i & 1) != 0, flipY = i >= 2;
                    var area = new Rect(flipX ? rect.width - inset - 1 : 1, flipY ? rect.height - inset - 1 : 1, inset, inset);
                    GUI.DrawTextureWithTexCoords(area, corner,
                        new Rect(flipX ? 1 : 0, flipY ? 1 : 0, flipX ? -1 : 1, flipY ? -1 : 1));
                }
                GUI.color = Paper;
                for (int i = 0; i < lines.Length; i++)
                    GUI.Label(lines[i], paragraphs[i], body);
                for (int i = 0; i < buttons.Length; i++)
                {
                    if (DrawButton(buttons[i], curNode.options[i], i == 0)) break;
                }
            }
            finally { GUI.color = old; }
        }

        private bool DrawButton(Rect box, DiaOption option, bool primary)
        {
            bool hover = !option.disabled && Mouse.IsOver(box);
            Color accent = option.disabled ? Color.gray : primary ? Gold : Teal;
            GUI.color = Color.white;
            Widgets.DrawBoxSolid(box, primary ? (hover ? Paper : accent) : (hover ? new Color32(41, 76, 77, 255) : Ink));
            GUI.color = accent;
            Widgets.DrawBox(box);
            GUI.color = primary ? Ink : accent;
            GUI.Label(box, Label(option), button);
            if (option.disabled)
            {
                if (!option.disabledReason.NullOrEmpty()) TooltipHandler.TipRegion(box, option.disabledReason);
                return false;
            }
            if (!Widgets.ButtonInvisible(box)) return false;
            GUI.color = Color.white;
            Activate(option);
            return true;
        }
    }
}
