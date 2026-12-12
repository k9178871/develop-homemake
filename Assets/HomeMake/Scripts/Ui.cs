using System.Collections.Generic;
using UnityEngine;

namespace HomeMake
{
    /// <summary>
    /// 画面 UI (IMGUI) の見た目と、スマホ/PC での拡大率。
    /// UI は「論理ピクセル」で配置し、GUI.matrix で拡大する。
    /// </summary>
    public static class Ui
    {
        public static float Scale = 1f;
        public static float W => Screen.width / Scale;
        public static float H => Screen.height / Scale;
        public static bool Narrow => W < 760f;

        public static Font font;
        public static GUIStyle panel, button, buttonOn, tab, tabOn, label, small, title, toast, swatch, tag, iconButton;

        public static readonly Color Accent = new Color(0.16f, 0.47f, 0.85f);
        public static readonly Color Ink = new Color(0.13f, 0.15f, 0.18f);
        static bool inited;
        static readonly List<Texture2D> owned = new List<Texture2D>();

        public static void UpdateScale()
        {
            float minSide = Mathf.Min(Screen.width, Screen.height);
            float s = Application.isMobilePlatform ? minSide / 400f : minSide / 820f;
            Scale = Mathf.Clamp(s, 1f, 4f);
        }

        public static void Init()
        {
            if (inited) return;
            inited = true;
            font = Resources.Load<Font>("HomeMake/NotoSansJP");
            if (font != null) GUI.skin.font = font;

            var white = Rounded(Color.white, 7);
            var panelTex = Rounded(new Color(1f, 1f, 1f, 0.94f), 10);
            var btnTex = Rounded(new Color(0.94f, 0.95f, 0.97f), 7);
            var btnHover = Rounded(new Color(0.88f, 0.91f, 0.96f), 7);
            var btnOnTex = Rounded(Accent, 7);
            var toastTex = Rounded(new Color(0.1f, 0.12f, 0.15f, 0.88f), 10);

            panel = new GUIStyle(GUI.skin.box)
            {
                normal = { background = panelTex },
                border = new RectOffset(10, 10, 10, 10),
                padding = new RectOffset(12, 12, 10, 10),
            };

            button = new GUIStyle(GUI.skin.button)
            {
                font = font,
                fontSize = 14,
                normal = { background = btnTex, textColor = Ink },
                hover = { background = btnHover, textColor = Ink },
                active = { background = btnOnTex, textColor = Color.white },
                focused = { background = btnTex, textColor = Ink },
                border = new RectOffset(7, 7, 7, 7),
                padding = new RectOffset(8, 8, 6, 6),
                margin = new RectOffset(3, 3, 3, 3),
                fixedHeight = 34,
                wordWrap = false,
            };
            buttonOn = new GUIStyle(button)
            {
                normal = { background = btnOnTex, textColor = Color.white },
                hover = { background = btnOnTex, textColor = Color.white },
                focused = { background = btnOnTex, textColor = Color.white },
                fontStyle = FontStyle.Bold,
            };
            tab = new GUIStyle(button) { fixedHeight = 40, fontSize = 14, padding = new RectOffset(2, 2, 6, 6) };
            tabOn = new GUIStyle(buttonOn) { fixedHeight = 40, fontSize = 14, padding = new RectOffset(2, 2, 6, 6) };
            iconButton = new GUIStyle(button) { fixedHeight = 40, fontSize = 15, padding = new RectOffset(4, 4, 4, 4) };

            label = new GUIStyle(GUI.skin.label) { font = font, fontSize = 14, wordWrap = true, normal = { textColor = Ink } };
            small = new GUIStyle(label) { fontSize = 12, normal = { textColor = new Color(0.38f, 0.4f, 0.44f) } };
            title = new GUIStyle(label) { fontSize = 16, fontStyle = FontStyle.Bold, wordWrap = false };
            tag = new GUIStyle(label)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                normal = { background = Rounded(new Color(1f, 1f, 1f, 0.85f), 6), textColor = Ink },
                border = new RectOffset(6, 6, 6, 6),
                padding = new RectOffset(6, 6, 2, 2),
            };
            toast = new GUIStyle(label)
            {
                alignment = TextAnchor.MiddleCenter,
                normal = { background = toastTex, textColor = Color.white },
                border = new RectOffset(10, 10, 10, 10),
                padding = new RectOffset(14, 14, 10, 10),
            };
            swatch = new GUIStyle(GUI.skin.button)
            {
                normal = { background = white },
                hover = { background = white },
                active = { background = white },
                border = new RectOffset(7, 7, 7, 7),
                margin = new RectOffset(3, 3, 3, 3),
                fixedWidth = 32,
                fixedHeight = 32,
            };

            // スクロールバーを指で掴みやすく
            GUI.skin.verticalScrollbar.fixedWidth = 14;
            GUI.skin.verticalScrollbarThumb.fixedWidth = 14;
            GUI.skin.horizontalSlider.fixedHeight = 22;
            GUI.skin.horizontalSliderThumb.fixedHeight = 22;
            GUI.skin.horizontalSliderThumb.fixedWidth = 22;
        }

        /// <summary>角丸の 9 スライス用テクスチャ</summary>
        public static Texture2D Rounded(Color c, int r)
        {
            int n = r * 2 + 2;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, r, n - r);
                float cy = Mathf.Clamp(y + 0.5f, r, n - r);
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                float a = Mathf.Clamp01(r - d + 0.5f);
                px[y * n + x] = new Color(c.r, c.g, c.b, c.a * a);
            }
            t.SetPixels(px);
            t.Apply();
            owned.Add(t);
            return t;
        }

        // ---------------- 部品 ----------------

        public static bool Button(string text, bool on = false, params GUILayoutOption[] opts)
        {
            return GUILayout.Button(text, on ? buttonOn : button, opts);
        }

        /// <summary>「- 値 +」形式の数値入力。変更があれば true。</summary>
        public static bool Stepper(string name, ref float value, float step, float min, float max, string unit = "m", string format = "0.00")
        {
            bool changed = false;
            GUILayout.BeginHorizontal();
            GUILayout.Label(name, label, GUILayout.Width(96));
            if (GUILayout.Button("−", button, GUILayout.Width(40))) { value = Mathf.Max(min, value - step); changed = true; }
            GUILayout.Label(value.ToString(format) + " " + unit, new GUIStyle(label) { alignment = TextAnchor.MiddleCenter, wordWrap = false }, GUILayout.Width(80), GUILayout.Height(34));
            if (GUILayout.Button("+", button, GUILayout.Width(40))) { value = Mathf.Min(max, value + step); changed = true; }
            GUILayout.EndHorizontal();
            if (changed) value = Mathf.Round(value / step) * step;
            return changed;
        }

        /// <summary>色見本の並び。選ばれた色を返す (選ばれなければ null)。</summary>
        public static Color? Swatches(Color current, float width)
        {
            Color? picked = null;
            int perRow = Mathf.Max(4, Mathf.FloorToInt((width - 8) / 38f));
            var pal = MaterialLibrary.Palette;
            for (int i = 0; i < pal.Length; i++)
            {
                if (i % perRow == 0) GUILayout.BeginHorizontal();
                var prev = GUI.backgroundColor;
                GUI.backgroundColor = pal[i];
                bool selected = Approximately(current, pal[i]);
                if (GUILayout.Button(selected ? "●" : "", new GUIStyle(swatch) { normal = { background = swatch.normal.background, textColor = pal[i].grayscale > 0.6f ? Ink : Color.white }, fontSize = 14, alignment = TextAnchor.MiddleCenter }))
                    picked = pal[i];
                GUI.backgroundColor = prev;
                if (i % perRow == perRow - 1 || i == pal.Length - 1) { GUILayout.FlexibleSpace(); GUILayout.EndHorizontal(); }
            }
            // 明るさの微調整
            GUILayout.BeginHorizontal();
            GUILayout.Label("明るさ", small, GUILayout.Width(52));
            Color.RGBToHSV(current, out float h, out float s, out float v);
            float nv = GUILayout.HorizontalSlider(v, 0.05f, 1f);
            GUILayout.EndHorizontal();
            if (picked == null && Mathf.Abs(nv - v) > 0.01f) picked = Color.HSVToRGB(h, s, nv);
            return picked;
        }

        static bool Approximately(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) < 0.01f && Mathf.Abs(a.g - b.g) < 0.01f && Mathf.Abs(a.b - b.b) < 0.01f;

        public static void Space(float px = 8) => GUILayout.Space(px);

        public static void Header(string text)
        {
            GUILayout.Label(text, title);
        }
    }
}
