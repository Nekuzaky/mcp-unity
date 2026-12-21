using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace McpUnity
{
    public sealed partial class McpWindow
    {
        static readonly Color Bg = new Color32(0x14, 0x16, 0x1b, 255);
        static readonly Color CardBg = new Color32(0x1b, 0x1e, 0x25, 255);
        static readonly Color Border = new Color32(0x30, 0x34, 0x3e, 255);
        static readonly Color Text = new Color32(0xec, 0xee, 0xf3, 255);
        static readonly Color Body = new Color32(0xc8, 0xcc, 0xd6, 255);
        static readonly Color Dim = new Color32(0x9b, 0xa1, 0xae, 255);
        static readonly Color Accent = new Color32(0x5b, 0x8f, 0xd6, 255);
        static readonly Color AccentLight = new Color32(0xa9, 0xc8, 0xf2, 255);
        static readonly Color Good = new Color32(0x5f, 0xd0, 0x8a, 255);
        static readonly Color Bad = new Color32(0xe5, 0x6b, 0x6b, 255);
        static readonly Color Warn = new Color32(0xe6, 0xb9, 0x56, 255);
        static readonly Color CodeBg = new Color32(0x0e, 0x10, 0x14, 255);

        readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        GUIStyle styleTitle, styleH2, styleBody, styleDim, styleMono, styleCard, styleCardTight, styleStat, styleStatValue;
        GUIStyle styleButton, styleButtonPrimary, styleButtonDanger, styleButtonGood, styleTab, styleTabOn, styleLink;
        GUIStyle stylePillGood, stylePillBad, styleField, styleBadgeRead, styleBadgeWrite, styleBadgeDanger, styleSegment, styleSegmentOn;
        GUIStyle styleFullCard, styleBadgeFull, styleToolNameDim, styleHint, styleTrackOn, styleTrackOff, styleKnob, styleWarnCard, styleLogo, styleToolName, styleToolNameBad, styleStatValueBad;


        string iconRoot;
        readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();
        GUIStyle styleBtnLabel, stylePillTextGood, stylePillTextBad;

        Texture2D Icon(string name)
        {
            if (icons.TryGetValue(name, out var cached) && cached != null) return cached;
            if (iconRoot == null)
            {
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(McpWindow).Assembly);
                iconRoot = (package != null ? package.assetPath : "Packages/com.mcpunity.core") + "/Editor/Icons/Glyphs/";
            }
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(iconRoot + "bs_" + name.Replace('-', '_') + ".png");
            icons[name] = texture;
            return texture;
        }

        void DrawIcon(Rect rect, string name, Color tint)
        {
            if (Event.current.type != EventType.Repaint) return;
            var texture = Icon(name);
            if (texture == null) return;
            GUI.DrawTexture(rect, texture, ScaleMode.ScaleToFit, true, 0f, tint, 0f, 0f);
        }

        void IconLabel(string icon, string text, GUIStyle style, Color tint, float size = 16f, float width = -1f)
        {
            var textSize = style.CalcSize(new GUIContent(text));
            var w = width > 0f ? width : size + 8f + textSize.x + 2f;
            var h = Mathf.Max(size, textSize.y);
            var rect = GUILayoutUtility.GetRect(w, h, GUILayout.Width(w), GUILayout.Height(h));
            DrawIcon(new Rect(rect.x, rect.center.y - size * 0.5f, size, size), icon, tint);
            GUI.Label(new Rect(rect.x + size + 8f, rect.y, rect.width - size - 8f, rect.height), text, style);
        }

        void IconText(string icon, string text, GUIStyle style, Color tint)
        {
            GUILayout.BeginHorizontal();
            var rect = GUILayoutUtility.GetRect(20f, 18f, GUILayout.Width(20f), GUILayout.Height(18f));
            DrawIcon(new Rect(rect.x, rect.y + 1f, 16f, 16f), icon, tint);
            GUILayout.Label(text, style);
            GUILayout.EndHorizontal();
        }

        bool IconButton(string icon, string text, GUIStyle style, Color iconTint, Color textColor, float height = 26f, float width = -1f, float size = 14f)
        {
            var hasText = !string.IsNullOrEmpty(text);
            var textWidth = hasText ? styleBtnLabel.CalcSize(new GUIContent(text)).x : 0f;
            var content = (string.IsNullOrEmpty(icon) ? 0f : size + (hasText ? 6f : 0f)) + textWidth;
            var w = width > 0f ? width : content + 28f;
            var rect = GUILayoutUtility.GetRect(w, height, GUILayout.Width(w), GUILayout.Height(height));
            var clicked = GUI.Button(rect, GUIContent.none, style);
            var x = rect.center.x - content * 0.5f;
            if (!string.IsNullOrEmpty(icon))
            {
                DrawIcon(new Rect(x, rect.center.y - size * 0.5f, size, size), icon, iconTint);
                x += size + (hasText ? 6f : 0f);
            }
            if (hasText)
            {
                var previous = GUI.contentColor;
                GUI.contentColor = textColor;
                GUI.Label(new Rect(x, rect.y, textWidth + 2f, rect.height), text, styleBtnLabel);
                GUI.contentColor = previous;
            }
            return clicked;
        }

        bool LinkButton(string icon, string text)
        {
            var hover = false;
            var textWidth = styleBtnLabel.CalcSize(new GUIContent(text)).x;
            var w = 14f + 6f + textWidth + 16f;
            var rect = GUILayoutUtility.GetRect(w, 24f, GUILayout.Width(w), GUILayout.Height(24f));
            hover = rect.Contains(Event.current.mousePosition);
            var color = hover ? AccentLight : Dim;
            var clicked = GUI.Button(rect, GUIContent.none, styleLink);
            DrawIcon(new Rect(rect.x + 8f, rect.center.y - 7f, 14f, 14f), icon, color);
            var previous = GUI.contentColor;
            GUI.contentColor = color;
            GUI.Label(new Rect(rect.x + 28f, rect.y, textWidth + 2f, rect.height), text, styleBtnLabel);
            GUI.contentColor = previous;
            return clicked;
        }

        void Pill(bool good, string text)
        {
            var style = good ? stylePillTextGood : stylePillTextBad;
            var textWidth = style.CalcSize(new GUIContent(text)).x;
            var w = 12f + 14f + 6f + textWidth + 14f;
            var rect = GUILayoutUtility.GetRect(w, 24f, GUILayout.Width(w), GUILayout.Height(24f));
            GUI.Box(rect, GUIContent.none, good ? stylePillGood : stylePillBad);
            DrawIcon(new Rect(rect.x + 12f, rect.center.y - 4f, 8f, 8f), "circle-fill", good ? Good : Bad);
            GUI.Label(new Rect(rect.x + 26f, rect.y, textWidth + 4f, rect.height), text, style);
        }

        void ReleaseTextures()
        {
            foreach (var t in textures.Values)
                if (t != null) DestroyImmediate(t);
            textures.Clear();
            icons.Clear();
            styleTitle = null;
            styleCodeBox = null;
        }

        Texture2D Rounded(Color fill, Color border, int radius, float borderWidth = 1f)
        {
            var key = ColorUtility.ToHtmlStringRGBA(fill) + ColorUtility.ToHtmlStringRGBA(border) + radius + "_" + borderWidth;
            if (textures.TryGetValue(key, out var cached) && cached != null) return cached;

            var size = radius * 2 + 2;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var px = x + 0.5f;
                    var py = y + 0.5f;
                    var cx = Mathf.Clamp(px, radius, size - radius);
                    var cy = Mathf.Clamp(py, radius, size - radius);
                    var dist = Mathf.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
                    var outer = Mathf.Clamp01(radius - dist + 0.5f);
                    var inner = Mathf.Clamp01(radius - borderWidth - dist + 0.5f);
                    var c = Color.Lerp(border, fill, inner);
                    c.a *= outer;
                    pixels[y * size + x] = c;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            textures[key] = tex;
            return tex;
        }

        GUIStyle Box(Color fill, Color border, int radius, RectOffset padding, Color? hover = null, Color? hoverBorder = null, Color? active = null)
        {
            var style = new GUIStyle
            {
                border = new RectOffset(radius + 1, radius + 1, radius + 1, radius + 1),
                padding = padding,
                margin = new RectOffset(0, 0, 0, 0),
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip
            };
            style.normal.background = Rounded(fill, border, radius);
            style.normal.textColor = Text;
            if (hover.HasValue)
            {
                style.hover.background = Rounded(hover.Value, hoverBorder ?? Accent, radius);
                style.hover.textColor = Text;
                style.active.background = Rounded(active ?? hover.Value, hoverBorder ?? Accent, radius);
                style.active.textColor = Text;
            }
            return style;
        }

        static GUIStyle Label(Color color, int size, FontStyle fontStyle, bool wrap)
        {
            var style = new GUIStyle(EditorStyles.label)
            {
                fontSize = size,
                fontStyle = fontStyle,
                wordWrap = wrap,
                richText = true,
                alignment = TextAnchor.UpperLeft,
                margin = new RectOffset(0, 0, 0, 0),
                padding = new RectOffset(0, 0, 0, 0)
            };
            style.normal.textColor = color;
            style.hover.textColor = color;
            style.active.textColor = color;
            style.focused.textColor = color;
            return style;
        }

        void EnsureStyles()
        {
            if (styleTitle != null && styleCard != null && styleCard.normal.background != null) return;

            styleTitle = Label(Text, 18, FontStyle.Bold, false);
            styleH2 = Label(Text, 13, FontStyle.Bold, false);
            styleBody = Label(Body, 12, FontStyle.Normal, true);
            styleDim = Label(Dim, 11, FontStyle.Normal, true);
            styleHint = Label(Dim, 11, FontStyle.Normal, false);
            styleHint.clipping = TextClipping.Clip;

            styleMono = new GUIStyle(EditorStyles.label)
            {
                fontSize = 11,
                wordWrap = true,
                padding = new RectOffset(10, 10, 8, 8),
                margin = new RectOffset(0, 0, 2, 2),
                border = new RectOffset(7, 7, 7, 7),
                alignment = TextAnchor.UpperLeft
            };
            styleMono.normal.background = Rounded(CodeBg, Border, 6);
            styleMono.normal.textColor = new Color32(0xc8, 0xd3, 0xe6, 255);

            styleCard = Box(CardBg, Border, 8, new RectOffset(14, 14, 12, 12));
            styleCardTight = Box(CardBg, Border, 8, new RectOffset(12, 12, 9, 9));
            styleWarnCard = Box(new Color32(0x3a, 0x1f, 0x22, 255), new Color32(0x7a, 0x3a, 0x3f, 255), 8, new RectOffset(12, 12, 9, 9));
            styleFullCard = Box(new Color32(0x26, 0x20, 0x14, 255), new Color32(0x6b, 0x5a, 0x2a, 255), 8, new RectOffset(14, 14, 12, 12));
            styleStat = Box(CardBg, Border, 8, new RectOffset(12, 12, 10, 10));
            styleStatValue = Label(Text, 22, FontStyle.Bold, false);
            styleStatValueBad = Label(Bad, 22, FontStyle.Bold, false);
            styleBtnLabel = Label(Color.white, 12, FontStyle.Normal, false);
            styleBtnLabel.alignment = TextAnchor.MiddleLeft;
            stylePillTextGood = Label(Good, 11, FontStyle.Bold, false);
            stylePillTextGood.alignment = TextAnchor.MiddleLeft;
            stylePillTextBad = Label(Bad, 11, FontStyle.Bold, false);
            stylePillTextBad.alignment = TextAnchor.MiddleLeft;
            styleToolName = Label(AccentLight, 12, FontStyle.Bold, false);
            styleToolName.font = EditorStyles.miniBoldFont;
            styleToolNameDim = Label(new Color32(0x6b, 0x71, 0x7e, 255), 12, FontStyle.Bold, false);
            styleToolNameDim.font = EditorStyles.miniBoldFont;
            styleToolNameBad = Label(Bad, 12, FontStyle.Bold, false);
            styleToolNameBad.font = EditorStyles.miniBoldFont;
            styleLogo = Box(new Color32(0x1f, 0x22, 0x2b, 255), new Color32(0x36, 0x3a, 0x46, 255), 10, new RectOffset(0, 0, 0, 0));

            var pad = new RectOffset(12, 12, 4, 4);
            styleButton = Box(new Color32(0x26, 0x2a, 0x33, 255), new Color32(0x36, 0x3a, 0x46, 255), 6, pad, new Color32(0x2e, 0x33, 0x3f, 255), Accent, new Color32(0x1f, 0x23, 0x2b, 255));
            styleButtonPrimary = Box(Accent, new Color32(0x74, 0xa3, 0xe2, 255), 6, pad, new Color32(0x6b, 0x9e, 0xe6, 255), AccentLight, new Color32(0x4c, 0x7c, 0xc0, 255));
            styleButtonPrimary.normal.textColor = Color.white;
            styleButtonPrimary.hover.textColor = Color.white;
            styleButtonPrimary.fontStyle = FontStyle.Bold;
            styleButtonDanger = Box(new Color32(0x4a, 0x24, 0x28, 255), new Color32(0x7a, 0x3a, 0x3f, 255), 6, pad, new Color32(0x5c, 0x2c, 0x31, 255), Bad, new Color32(0x3a, 0x1d, 0x20, 255));
            styleButtonGood = Box(new Color32(0x1f, 0x3a, 0x2b, 255), new Color32(0x2f, 0x6b, 0x47, 255), 6, pad);
            styleButtonGood.normal.textColor = Good;

            styleTab = new GUIStyle(EditorStyles.label) { alignment = TextAnchor.MiddleCenter, fontSize = 12, padding = new RectOffset(14, 14, 0, 4), margin = new RectOffset(0, 0, 0, 0) };
            styleTab.normal.textColor = Dim;
            styleTab.hover.textColor = Text;
            styleTab.active.textColor = Text;
            styleTabOn = new GUIStyle(styleTab) { fontStyle = FontStyle.Bold };
            styleTabOn.normal.textColor = Text;
            styleTabOn.hover.textColor = Text;

            styleLink = new GUIStyle(EditorStyles.label) { alignment = TextAnchor.MiddleLeft, fontSize = 11, padding = new RectOffset(6, 6, 4, 4), margin = new RectOffset(0, 0, 0, 0) };
            styleLink.normal.textColor = Dim;
            styleLink.hover.textColor = AccentLight;
            styleLink.active.textColor = Accent;

            stylePillGood = Box(new Color32(0x1c, 0x34, 0x28, 255), new Color32(0x2f, 0x6b, 0x47, 255), 11, new RectOffset(12, 12, 3, 3));
            stylePillGood.normal.textColor = Good;
            stylePillGood.fontStyle = FontStyle.Bold;
            stylePillGood.fontSize = 11;
            stylePillBad = Box(new Color32(0x3a, 0x1f, 0x22, 255), new Color32(0x7a, 0x3a, 0x3f, 255), 11, new RectOffset(12, 12, 3, 3));
            stylePillBad.normal.textColor = Bad;
            stylePillBad.fontStyle = FontStyle.Bold;
            stylePillBad.fontSize = 11;

            styleField = new GUIStyle(EditorStyles.textField)
            {
                border = new RectOffset(7, 7, 7, 7),
                padding = new RectOffset(10, 10, 5, 5),
                fontSize = 12,
                alignment = TextAnchor.MiddleLeft
            };
            styleField.normal.background = Rounded(CodeBg, Border, 6);
            styleField.hover.background = styleField.normal.background;
            styleField.focused.background = Rounded(CodeBg, Accent, 6);
            styleField.normal.textColor = Text;
            styleField.hover.textColor = Text;
            styleField.focused.textColor = Text;

            styleBadgeRead = Badge(new Color32(0x1c, 0x34, 0x28, 255), Good);
            styleBadgeWrite = Badge(new Color32(0x2a, 0x34, 0x4a, 255), AccentLight);
            styleBadgeDanger = Badge(new Color32(0x3a, 0x1f, 0x22, 255), Bad);
            styleBadgeFull = Badge(new Color32(0x3a, 0x2e, 0x14, 255), Warn);

            styleSegment = Box(new Color32(0x1f, 0x22, 0x2b, 255), Border, 6, new RectOffset(10, 10, 3, 3), new Color32(0x2a, 0x2e, 0x39, 255), Accent);
            styleSegment.normal.textColor = Dim;
            styleSegment.fontSize = 11;
            styleSegmentOn = Box(new Color32(0x2a, 0x34, 0x4a, 255), Accent, 6, new RectOffset(10, 10, 3, 3));
            styleSegmentOn.normal.textColor = AccentLight;
            styleSegmentOn.fontSize = 11;
            styleSegmentOn.fontStyle = FontStyle.Bold;

            styleTrackOn = Box(Accent, Accent, 9, new RectOffset(0, 0, 0, 0));
            styleTrackOff = Box(new Color32(0x36, 0x3a, 0x46, 255), new Color32(0x36, 0x3a, 0x46, 255), 9, new RectOffset(0, 0, 0, 0));
            styleKnob = Box(Color.white, Color.white, 7, new RectOffset(0, 0, 0, 0));
        }

        GUIStyle Badge(Color fill, Color text)
        {
            var style = Box(fill, fill, 6, new RectOffset(7, 7, 1, 1));
            style.normal.textColor = text;
            style.fontSize = 10;
            style.fontStyle = FontStyle.Bold;
            return style;
        }

        void DrawLogo(Rect rect)
        {
            GUI.Box(rect, GUIContent.none, styleLogo);
            var cy = rect.center.y;
            EditorGUI.DrawRect(new Rect(rect.x + rect.width * 0.30f, cy - 2.5f, rect.width * 0.36f, 5f), Accent);
            var dot = rect.height * 0.2f;
            GUI.DrawTexture(new Rect(rect.x + rect.width * 0.30f - dot * 0.5f, cy - dot * 0.5f, dot, dot), Rounded(Color.white, Color.white, 6));
            var ring = rect.height * 0.26f;
            GUI.DrawTexture(new Rect(rect.x + rect.width * 0.70f - ring * 0.5f, cy - ring * 0.5f, ring, ring), Rounded(Color.clear, Color.white, 8, 2.2f));
        }

        bool Switch(bool value, string icon, string title, string hint)
        {
            var row = GUILayoutUtility.GetRect(1, 40, GUILayout.ExpandWidth(true));
            DrawIcon(new Rect(row.x, row.y + 4, 15, 15), icon, AccentLight);
            GUI.Label(new Rect(row.x + 24, row.y + 2, row.width - 84, 18), title, styleH2);
            GUI.Label(new Rect(row.x + 24, row.y + 20, row.width - 90, 18), hint, styleHint);

            var track = new Rect(row.xMax - 42, row.y + 9, 38, 20);
            GUI.Box(track, GUIContent.none, value ? styleTrackOn : styleTrackOff);
            var knob = new Rect(value ? track.xMax - 17 : track.x + 3, track.y + 3, 14, 14);
            GUI.Box(knob, GUIContent.none, styleKnob);

            var e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && row.Contains(e.mousePosition))
            {
                e.Use();
                GUI.changed = true;
                return !value;
            }
            EditorGUIUtility.AddCursorRect(row, MouseCursor.Link);
            return value;
        }

        GUIStyle styleCodeBox;

        void CodeBox(string text)
        {
            var content = new GUIContent(text);
            var rect = GUILayoutUtility.GetRect(content, styleMono, GUILayout.ExpandWidth(true));
            if (Event.current.type != EventType.Repaint) return;
            if (styleCodeBox == null || styleCodeBox.normal.background == null)
                styleCodeBox = Box(CodeBg, Border, 6, new RectOffset(0, 0, 0, 0));
            styleCodeBox.Draw(rect, GUIContent.none, false, false, false, false);

            var code = new Color32(0xc8, 0xd3, 0xe6, 255);
            var style = new GUIStyle(EditorStyles.label) { fontSize = 11, wordWrap = true, richText = false, alignment = TextAnchor.UpperLeft };
            style.normal.textColor = code;
            style.hover.textColor = code;
            style.active.textColor = code;
            style.focused.textColor = code;
            style.onNormal.textColor = code;
            GUI.Label(new Rect(rect.x + 10f, rect.y + 7f, rect.width - 20f, rect.height - 12f), text, style);
        }

    }
}
