using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MoveCute
{
    /// <summary>Inline keyword styling, underlines and pointer regions for the legacy UI Text.</summary>
    [RequireComponent(typeof(Text))]
    public sealed class BattleKeywordDescription : BaseMeshEffect, IPointerMoveHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerClickHandler
    {
        public readonly struct Term
        {
            public readonly string Key, Label;
            public Term(string key, string label) { Key = key; Label = label; }
        }

        public readonly struct Span
        {
            public readonly string Key;
            public readonly int Start, Length;
            public Span(string key, int start, int length) { Key = key; Start = start; Length = length; }
        }

        readonly List<Span> spans = new();
        readonly List<(string key, Rect rect)> regions = new();
        readonly UIVertex[] quad = new UIVertex[4];
        string hovered;
        public Action<string> KeywordEntered;
        public Action KeywordExited;
        public Action<string> KeywordClicked;

        public void SetDescription(string description, IReadOnlyList<Term> terms)
        {
            LeaveKeyword();
            regions.Clear();
            var text = GetComponent<Text>();
            text.supportRichText = true;
            text.font.RequestCharactersInTexture("_", text.fontSize, FontStyle.Normal);
            text.text = Format(description, terms, spans);
            text.SetVerticesDirty();
        }

        public static string Format(string source, IReadOnlyList<Term> terms, List<Span> matches)
        {
            matches.Clear();
            var output = new StringBuilder();
            int visible = 0;
            for (int i = 0; i < source.Length;)
            {
                // Preserve existing rich text without interpreting tag names as keywords.
                if (source[i] == '<')
                {
                    int end = source.IndexOf('>', i);
                    if (end >= 0) { output.Append(source, i, end - i + 1); i = end + 1; continue; }
                }
                Term? best = null;
                foreach (var term in terms)
                {
                    int length = term.Label?.Length ?? 0;
                    if (length == 0 || i + length > source.Length || best.HasValue && length <= best.Value.Label.Length) continue;
                    if (string.Compare(source, i, term.Label, 0, length, StringComparison.OrdinalIgnoreCase) != 0) continue;
                    // English keywords must not match inside words such as 'block' or 'unlocked'.
                    if (Latin(term.Label[0]) && i > 0 && Word(source[i - 1])) continue;
                    if (Latin(term.Label[length - 1]) && i + length < source.Length && Word(source[i + length])) continue;
                    best = term;
                }
                if (best.HasValue)
                {
                    var term = best.Value;
                    output.Append("<b>").Append(source, i, term.Label.Length).Append("</b>");
                    int glyphs = 0;
                    for (int j = 0; j < term.Label.Length; j++) if (!char.IsWhiteSpace(source[i + j])) glyphs++;
                    matches.Add(new Span(term.Key, visible, glyphs));
                    i += term.Label.Length;
                    visible += glyphs;
                }
                else
                {
                    if (!char.IsWhiteSpace(source[i])) visible++;
                    output.Append(source[i++]);
                }
            }
            return output.ToString();
        }

        static bool Latin(char value) => value is >= 'a' and <= 'z' or >= 'A' and <= 'Z';
        static bool Word(char value) => Latin(value) || char.IsDigit(value) || value == '_';

        public override void ModifyMesh(VertexHelper vh)
        {
            regions.Clear();
            if (!IsActive()) return;
            var text = GetComponent<Text>();
            int glyphCount = vh.currentVertCount / 4;
            foreach (var span in spans)
            {
                Rect? line = null;
                for (int i = span.Start; i < span.Start + span.Length && i < glyphCount; i++)
                {
                    vh.PopulateUIVertex(ref quad[0], i * 4);
                    vh.PopulateUIVertex(ref quad[2], i * 4 + 2);
                    var a = Vector2.Min(quad[0].position, quad[2].position);
                    var b = Vector2.Max(quad[0].position, quad[2].position);
                    if (b.x <= a.x || b.y <= a.y) continue;
                    var glyph = Rect.MinMaxRect(a.x, a.y, b.x, b.y);
                    if (line.HasValue && Mathf.Abs(line.Value.center.y - glyph.center.y) > text.fontSize * 0.65f)
                    {
                        AddUnderline(vh, span.Key, line.Value, text);
                        line = null;
                    }
                    line = line.HasValue ? Rect.MinMaxRect(Mathf.Min(line.Value.xMin, glyph.xMin),
                        Mathf.Min(line.Value.yMin, glyph.yMin), Mathf.Max(line.Value.xMax, glyph.xMax),
                        Mathf.Max(line.Value.yMax, glyph.yMax)) : glyph;
                }
                if (line.HasValue) AddUnderline(vh, span.Key, line.Value, text);
            }
        }

        void AddUnderline(VertexHelper vh, string key, Rect rect, Text text)
        {
            float top = rect.yMin - 1f, bottom = top - Mathf.Max(1f, text.fontSize * 0.065f);
            var underline = Rect.MinMaxRect(rect.xMin, bottom, rect.xMax, top);
            int start = vh.currentVertCount;
            // Sample the solid middle of the underscore glyph in the font atlas.
            text.font.GetCharacterInfo('_', out var underscore, text.fontSize, FontStyle.Normal);
            Vector2 white = (underscore.uvBottomLeft + underscore.uvTopRight) * 0.5f;
            vh.AddVert(new Vector3(underline.xMin, underline.yMin), text.color, white);
            vh.AddVert(new Vector3(underline.xMin, underline.yMax), text.color, white);
            vh.AddVert(new Vector3(underline.xMax, underline.yMax), text.color, white);
            vh.AddVert(new Vector3(underline.xMax, underline.yMin), text.color, white);
            vh.AddTriangle(start, start + 1, start + 2);
            vh.AddTriangle(start, start + 2, start + 3);
            regions.Add((key, Rect.MinMaxRect(rect.xMin, bottom, rect.xMax, rect.yMax)));
        }

        public string KeywordAt(Vector2 localPoint)
        {
            if (!((RectTransform)transform).rect.Contains(localPoint)) return null;
            foreach (var region in regions) if (region.rect.Contains(localPoint)) return region.key;
            return null;
        }

        public void OnPointerMove(PointerEventData data)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform,
                data.position, data.enterEventCamera, out var local);
            string key = KeywordAt(local);
            if (key == hovered) return;
            LeaveKeyword();
            hovered = key;
            if (key != null) KeywordEntered?.Invoke(key);
        }

        public void OnPointerExit(PointerEventData _) => LeaveKeyword();

        // Keep the press on the text so the parent panel does not claim its click.
        public void OnPointerDown(PointerEventData _) { }

        public void OnPointerClick(PointerEventData data)
        {
            if (data.button != PointerEventData.InputButton.Left) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform,
                data.position, data.pressEventCamera, out var local);
            KeywordClicked?.Invoke(KeywordAt(local));
        }

        void LeaveKeyword()
        {
            if (hovered == null) return;
            hovered = null;
            KeywordExited?.Invoke();
        }
        protected override void OnDisable() { LeaveKeyword(); regions.Clear(); base.OnDisable(); }
    }
}
