using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheArtifacts.PC.Game
{
    /// <summary>
    /// The one look of every screen (GDD 9) [DECIDED 2026-12-03 by the student: keep the screens as they are laid out
    /// and give them a common look]: dark ink panels with a thin gold edge, parchment text, Columbia blue for what can
    /// be pressed. Drawn in IMGUI at the 1280×720 reference size like the screens themselves; the fonts are open
    /// licensed (Art/Resources/Fonts), and without them Unity's built-in font is used.
    /// </summary>
    public static class GameUi
    {
        public static readonly Color Ink = new Color(0.05f, 0.065f, 0.1f);
        public static readonly Color InkLight = new Color(0.1f, 0.125f, 0.18f);
        public static readonly Color Gold = new Color(0.84f, 0.69f, 0.4f);
        public static readonly Color GoldDim = new Color(0.46f, 0.38f, 0.22f);
        public static readonly Color Text = new Color(0.95f, 0.92f, 0.85f);
        public static readonly Color Dim = new Color(0.7f, 0.68f, 0.62f);
        public static readonly Color Faint = new Color(0.7f, 0.68f, 0.62f, 0.55f);
        public static readonly Color Blue = new Color(0.61f, 0.8f, 0.92f);
        public static readonly Color Good = new Color(0.47f, 0.86f, 0.5f);
        public static readonly Color Bad = new Color(0.93f, 0.4f, 0.33f);
        public static readonly Color Health = new Color(0.25f, 0.72f, 0.35f);
        public static readonly Color Mana = new Color(0.27f, 0.45f, 0.92f);
        public static readonly Color Foe = new Color(0.78f, 0.17f, 0.15f);

        static bool _ready;
        static Font _body, _bold, _italic, _display;
        static Texture2D _sheen;
        static readonly Dictionary<string, Texture2D> Icons = new Dictionary<string, Texture2D>();

        /// <summary>Plain text, left; bold, centred; small; small and faint; a wrapped paragraph; an italic wrapped one.</summary>
        public static GUIStyle Label { get; private set; }
        public static GUIStyle Center { get; private set; }
        public static GUIStyle Small { get; private set; }
        public static GUIStyle SmallCenter { get; private set; }
        public static GUIStyle Wrap { get; private set; }
        public static GUIStyle WrapItalic { get; private set; }
        public static GUIStyle Bold { get; private set; }
        /// <summary>Headings in the display face: a panel's title, a name plate, the big words of a result.</summary>
        public static GUIStyle Title { get; private set; }
        public static GUIStyle Plate { get; private set; }
        public static GUIStyle Big { get; private set; }
        public static GUIStyle Quote { get; private set; }
        /// <summary>A skill's name on its tile: small, bold, wrapped, centred.</summary>
        public static GUIStyle Tile { get; private set; }
        public static GUIStyle Field { get; private set; }
        static GUIStyle _button, _key;

        /// <summary>Call first in every OnGUI: makes the styles once and sets the text cursor's colours.</summary>
        public static void Begin()
        {
            if (!_ready) Make();
            GUI.skin.settings.cursorColor = Text;
            GUI.skin.settings.selectionColor = new Color(Blue.r, Blue.g, Blue.b, 0.35f);
        }

        static void Make()
        {
            _ready = true;
            var fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _body = Resources.Load<Font>("Fonts/AlegreyaSans-Regular") ?? fallback;
            _bold = Resources.Load<Font>("Fonts/AlegreyaSans-Bold") ?? _body;
            _italic = Resources.Load<Font>("Fonts/AlegreyaSans-Italic") ?? _body;
            _display = Resources.Load<Font>("Fonts/MarcellusSC-Regular") ?? _bold;

            Label = Style(_body, 16, TextAnchor.MiddleLeft, Text);
            Bold = Style(_bold, 16, TextAnchor.MiddleLeft, Text);
            Center = Style(_bold, 16, TextAnchor.MiddleCenter, Text);
            Small = Style(_body, 14, TextAnchor.MiddleLeft, Dim);
            SmallCenter = Style(_body, 14, TextAnchor.MiddleCenter, Dim);
            Wrap = Style(_body, 15, TextAnchor.UpperLeft, Text, wrap: true);
            WrapItalic = Style(_italic, 15, TextAnchor.UpperLeft, Text, wrap: true);
            Title = Style(_display, 28, TextAnchor.MiddleLeft, Gold);
            Plate = Style(_display, 19, TextAnchor.MiddleCenter, Text);
            Big = Style(_display, 60, TextAnchor.MiddleCenter, Gold);
            Quote = Style(_italic, 23, TextAnchor.MiddleCenter, Text, wrap: true);
            Tile = Style(_bold, 14, TextAnchor.MiddleCenter, Text, wrap: true);
            Field = Style(_body, 17, TextAnchor.MiddleLeft, Text);
            Field.padding = new RectOffset(10, 10, 2, 2);
            Field.clipping = TextClipping.Clip;
            _button = Style(_bold, 16, TextAnchor.MiddleCenter, Text);
            _key = Style(_bold, 13, TextAnchor.MiddleCenter, Ink);

            // A soft light from above, laid over bars and buttons: white fading out towards the bottom.
            _sheen = new Texture2D(1, 16, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (var y = 0; y < 16; y++)
            {
                var t = y / 15f;  // 0 at the bottom
                _sheen.SetPixel(0, y, t > 0.5f ? new Color(1f, 1f, 1f, 0.22f * (t - 0.5f) * 2f) : new Color(0f, 0f, 0f, 0.3f * (0.5f - t) * 2f));
            }
            _sheen.Apply();
        }

        static GUIStyle Style(Font font, int size, TextAnchor anchor, Color color, bool wrap = false)
        {
            var s = new GUIStyle { font = font, fontSize = size, alignment = anchor, wordWrap = wrap, richText = true };
            s.normal.textColor = s.hover.textColor = s.active.textColor = s.focused.textColor = color;
            s.onNormal.textColor = s.onHover.textColor = s.onActive.textColor = s.onFocused.textColor = color;
            return s;
        }

        /// <summary>A copy of a style with another size, colour or anchor, for the few texts that need their own.</summary>
        public static GUIStyle With(GUIStyle style, int? size = null, Color? color = null, TextAnchor? anchor = null)
        {
            var s = new GUIStyle(style);
            if (size.HasValue) s.fontSize = size.Value;
            if (anchor.HasValue) s.alignment = anchor.Value;
            if (color.HasValue)
            {
                s.normal.textColor = s.hover.textColor = s.active.textColor = s.focused.textColor = color.Value;
                s.onNormal.textColor = s.onHover.textColor = s.onActive.textColor = s.onFocused.textColor = color.Value;
            }
            return s;
        }

        // ---------------- Shapes ----------------

        static Color Faded(Color c) => new Color(c.r * GUI.color.r, c.g * GUI.color.g, c.b * GUI.color.b, c.a * GUI.color.a);

        /// <summary>A filled rectangle, with rounded corners if a radius is given. Fades with GUI.color like a label does.</summary>
        public static void Fill(Rect r, Color color, float radius = 0f)
        {
            if (Event.current.type != EventType.Repaint) return;
            var old = GUI.color;
            var c = Faded(color);
            GUI.color = Color.white;
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, 0f, radius);
            GUI.color = old;
        }

        /// <summary>The edge of a rectangle.</summary>
        public static void Outline(Rect r, Color color, float width = 1f, float radius = 0f)
        {
            if (Event.current.type != EventType.Repaint) return;
            var old = GUI.color;
            var c = Faded(color);
            GUI.color = Color.white;
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, width, radius);
            GUI.color = old;
        }

        static void Sheen(Rect r, float strength = 1f)
        {
            if (Event.current.type != EventType.Repaint) return;
            var old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, old.a * strength);
            GUI.DrawTexture(r, _sheen, ScaleMode.StretchToFill, true);
            GUI.color = old;
        }

        /// <summary>The whole screen darkened behind a page.</summary>
        public static void Veil(float w, float h, float alpha = 0.8f) => Fill(new Rect(0f, 0f, w, h), new Color(0.02f, 0.025f, 0.04f, alpha));

        /// <summary>A panel: ink with a gold edge and a soft shadow under it.</summary>
        public static void Panel(Rect r, float alpha = 0.93f, Color? edge = null)
        {
            Fill(new Rect(r.x - 3f, r.y - 1f, r.width + 6f, r.height + 7f), new Color(0f, 0f, 0f, 0.28f * alpha), 12f);
            Fill(r, new Color(Ink.r, Ink.g, Ink.b, alpha), 8f);
            Fill(new Rect(r.x + 1f, r.y + 1f, r.width - 2f, Mathf.Min(64f, r.height * 0.5f)), new Color(1f, 1f, 1f, 0.025f), 8f);
            Outline(r, edge ?? GoldDim, 1.5f, 8f);
        }

        /// <summary>A lighter strip of ink with no edge: a line of text over the game (a hint, a name over a landmark).</summary>
        public static void Strip(Rect r, float alpha = 0.72f) => Fill(r, new Color(Ink.r, Ink.g, Ink.b, alpha), Mathf.Min(8f, r.height * 0.5f));

        /// <summary>A sunken area inside a panel (the bag, a text field, a description).</summary>
        public static void Inset(Rect r)
        {
            Fill(r, new Color(0f, 0f, 0f, 0.38f), 6f);
            Outline(r, new Color(1f, 1f, 1f, 0.08f), 1f, 6f);
        }

        /// <summary>A panel's title in the display face, with a gold rule under it across the panel.</summary>
        public static void Header(Rect panel, string title)
        {
            GUI.Label(new Rect(panel.x + 20f, panel.y + 10f, panel.width - 40f, 40f), title, Title);
            Fill(new Rect(panel.x + 20f, panel.y + 52f, panel.width - 40f, 1f), GoldDim);
        }

        /// <summary>A slot for an item or a skill. <paramref name="tint"/>: a wash of colour (a drop target, a ready skill).</summary>
        public static void Slot(Rect r, Color? tint = null, bool empty = false)
        {
            Fill(r, empty ? new Color(0.03f, 0.04f, 0.06f, 0.8f) : new Color(InkLight.r, InkLight.g, InkLight.b, 0.96f), 6f);
            if (tint.HasValue) Fill(r, tint.Value, 6f);
            Sheen(r, empty ? 0.2f : 0.35f);
            Outline(r, empty ? new Color(1f, 1f, 1f, 0.1f) : new Color(GoldDim.r, GoldDim.g, GoldDim.b, 0.9f), 1f, 6f);
        }

        /// <summary>A key's cap: what to press, as a small light tile.</summary>
        public static void Key(Rect r, string key)
        {
            Fill(new Rect(r.x, r.y + 2f, r.width, r.height), new Color(0f, 0f, 0f, 0.5f), 4f);
            Fill(r, new Color(0.9f, 0.87f, 0.78f, 1f), 4f);
            GUI.Label(r, key, _key);
        }

        /// <summary>A key cap and what it does, on one line; returns the width used, so hints can be laid in a row.</summary>
        public static float KeyHint(float x, float y, string key, string what)
        {
            var kw = Mathf.Max(24f, _key.CalcSize(new GUIContent(key)).x + 12f);
            Key(new Rect(x, y, kw, 22f), key);
            var tw = Small.CalcSize(new GUIContent(what)).x;
            GUI.Label(new Rect(x + kw + 6f, y, tw + 4f, 22f), what, Small);
            return kw + 6f + tw + 18f;
        }

        /// <summary>The width <see cref="KeyHint"/> would use.</summary>
        public static float KeyHintWidth(string key, string what) =>
            Mathf.Max(24f, _key.CalcSize(new GUIContent(key)).x + 12f) + 6f + Small.CalcSize(new GUIContent(what)).x + 18f;

        /// <summary>A bar that fills from the left, with its text over it.</summary>
        public static void Bar(Rect r, float fill, Color color, string text = null, GUIStyle style = null)
        {
            var radius = Mathf.Min(5f, r.height * 0.5f);
            Fill(r, new Color(0f, 0f, 0f, 0.62f), radius);
            var w = r.width * Mathf.Clamp01(fill);
            if (w > 1f)
            {
                var inner = new Rect(r.x, r.y, w, r.height);
                Fill(inner, color, Mathf.Min(radius, w * 0.5f));
                Sheen(inner);
            }
            Outline(r, new Color(0f, 0f, 0f, 0.7f), 1f, radius);
            if (text != null) Shadow(r, text, style ?? Center, Text);
        }

        /// <summary>A button. <paramref name="primary"/>: the one the page wants pressed (gold).</summary>
        public static bool Button(Rect r, string text, bool primary = false)
        {
            var e = Event.current;
            var over = GUI.enabled && r.Contains(e.mousePosition);
            var mouse = UnityEngine.InputSystem.Mouse.current;
            var down = over && mouse != null && mouse.leftButton.isPressed;
            var face = primary ? new Color(0.5f, 0.38f, 0.12f) : new Color(0.16f, 0.2f, 0.28f);
            if (over) face *= down ? 0.85f : 1.25f;
            face.a = GUI.enabled ? 0.98f : 0.5f;
            Fill(new Rect(r.x, r.y + 2f, r.width, r.height), new Color(0f, 0f, 0f, 0.4f), 6f);
            Fill(r, face, 6f);
            Sheen(r, 0.7f);
            Outline(r, primary ? Gold : over ? Blue : new Color(Blue.r, Blue.g, Blue.b, 0.45f), 1f, 6f);
            var old = GUI.color;
            if (!GUI.enabled) GUI.color = new Color(old.r, old.g, old.b, old.a * 0.5f);
            GUI.Label(down ? new Rect(r.x, r.y + 1f, r.width, r.height) : r, text, _button);
            GUI.color = old;
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        /// <summary>A tick box with its text.</summary>
        public static bool Toggle(Rect r, bool on, string text)
        {
            var box = new Rect(r.x, r.y + (r.height - 20f) * 0.5f, 20f, 20f);
            Inset(box);
            if (on) Fill(new Rect(box.x + 5f, box.y + 5f, 10f, 10f), Gold, 2f);
            GUI.Label(new Rect(box.xMax + 8f, r.y, r.width - 28f, r.height), text, Label);
            return GUI.Button(r, GUIContent.none, GUIStyle.none) ? !on : on;
        }

        /// <summary>A line of text to type in, on a sunken field.</summary>
        public static string TextField(Rect r, string text, int max, bool password = false)
        {
            Inset(r);
            return password ? GUI.PasswordField(r, text, '•', max, Field) : GUI.TextField(r, text, max, Field);
        }

        /// <summary>A banner across the game: a notice, a call to act. <paramref name="edge"/> is its accent colour.</summary>
        public static void Banner(Rect r, string text, Color edge, GUIStyle style = null)
        {
            Fill(r, new Color(Ink.r, Ink.g, Ink.b, 0.88f), 8f);
            Fill(r, new Color(edge.r, edge.g, edge.b, 0.16f), 8f);
            Outline(r, edge, 1.5f, 8f);
            GUI.Label(new Rect(r.x + 12f, r.y, r.width - 24f, r.height), text, style ?? Center);
        }

        /// <summary>Text with a dark outline, readable over the game.</summary>
        public static void Shadow(Rect r, string text, GUIStyle style, Color color)
        {
            var old = style.normal.textColor;
            style.normal.textColor = new Color(0f, 0f, 0f, color.a * 0.85f);
            GUI.Label(new Rect(r.x + 1f, r.y + 1.5f, r.width, r.height), text, style);
            GUI.Label(new Rect(r.x - 1f, r.y + 1f, r.width, r.height), text, style);
            style.normal.textColor = color;
            GUI.Label(r, text, style);
            style.normal.textColor = old;
        }

        /// <summary>An artifact's picture (StreamingAssets/icons/&lt;id&gt;.png), or null when it has none.</summary>
        public static Texture2D Icon(string id)
        {
            if (Icons.TryGetValue(id, out var cached)) return cached;
            Texture2D icon = null;
            try
            {
                var path = System.IO.Path.Combine(Application.streamingAssetsPath, "icons", id + ".png");
                if (System.IO.File.Exists(path))
                {
                    icon = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (!icon.LoadImage(System.IO.File.ReadAllBytes(path))) icon = null;
                }
            }
            catch (Exception ex) { Debug.LogWarning($"artifact_icon_missing id={id}: {ex.Message}"); }
            Icons[id] = icon;
            return icon;
        }
    }
}
