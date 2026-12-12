using System.Collections.Generic;
using UnityEngine;

namespace HomeMake
{
    public enum SurfacePattern
    {
        Plain = 0,
        Wood = 1,     // フローリング
        Tile = 2,     // タイル
        Tatami = 3,   // 畳
        Carpet = 4,   // カーペット
        Fabric = 5,   // クロス (織目)
        Brick = 6,    // レンガ
        Panel = 7,    // 板張り
        Stone = 8,    // 石目
    }

    /// <summary>
    /// マテリアルと、柄のテクスチャ (コードで生成) を管理する。
    /// WebGL ビルドでシェーダーが削除されないよう、元になるマテリアルは
    /// Resources/HomeMake に置いたもの (エディタの初期設定で自動作成) を複製して使う。
    /// </summary>
    public static class MaterialLibrary
    {
        public static readonly SurfacePattern[] FloorPatterns =
            { SurfacePattern.Wood, SurfacePattern.Tile, SurfacePattern.Tatami, SurfacePattern.Carpet, SurfacePattern.Stone, SurfacePattern.Plain };

        public static readonly SurfacePattern[] WallPatterns =
            { SurfacePattern.Plain, SurfacePattern.Fabric, SurfacePattern.Panel, SurfacePattern.Brick, SurfacePattern.Tile, SurfacePattern.Stone };

        public static string PatternName(SurfacePattern p)
        {
            switch (p)
            {
                case SurfacePattern.Wood: return "フローリング";
                case SurfacePattern.Tile: return "タイル";
                case SurfacePattern.Tatami: return "畳";
                case SurfacePattern.Carpet: return "カーペット";
                case SurfacePattern.Fabric: return "クロス";
                case SurfacePattern.Brick: return "レンガ";
                case SurfacePattern.Panel: return "板張り";
                case SurfacePattern.Stone: return "石目";
                default: return "無地";
            }
        }

        // 柄 1 枚が何メートル四方に対応するか
        static float PatternMeters(SurfacePattern p)
        {
            switch (p)
            {
                case SurfacePattern.Wood: return 1.2f;
                case SurfacePattern.Tile: return 0.9f;
                case SurfacePattern.Tatami: return 1.82f;
                case SurfacePattern.Carpet: return 0.5f;
                case SurfacePattern.Fabric: return 0.25f;
                case SurfacePattern.Brick: return 0.9f;
                case SurfacePattern.Panel: return 1.2f;
                case SurfacePattern.Stone: return 1.2f;
                default: return 1f;
            }
        }

        // 色はこの値に柄テクスチャを掛けた結果になる
        public static readonly Color[] Palette =
        {
            new Color(0.97f, 0.97f, 0.95f), // 白
            new Color(0.93f, 0.90f, 0.83f), // アイボリー
            new Color(0.80f, 0.78f, 0.74f), // ライトグレー
            new Color(0.50f, 0.50f, 0.50f), // グレー
            new Color(0.20f, 0.20f, 0.22f), // 黒
            new Color(0.86f, 0.72f, 0.53f), // ナチュラル
            new Color(0.70f, 0.50f, 0.32f), // ミディアムブラウン
            new Color(0.42f, 0.28f, 0.18f), // ダークブラウン
            new Color(0.62f, 0.71f, 0.55f), // セージ
            new Color(0.33f, 0.50f, 0.36f), // グリーン
            new Color(0.62f, 0.75f, 0.86f), // ライトブルー
            new Color(0.24f, 0.37f, 0.58f), // ネイビー
            new Color(0.93f, 0.76f, 0.74f), // ピンク
            new Color(0.76f, 0.33f, 0.28f), // テラコッタ
            new Color(0.95f, 0.82f, 0.45f), // マスタード
            new Color(0.62f, 0.55f, 0.72f), // ラベンダー
        };

        static Material litBase, glassBase, spriteBase;
        static readonly Dictionary<string, Material> litCache = new Dictionary<string, Material>();
        static readonly Dictionary<SurfacePattern, Texture2D> textures = new Dictionary<SurfacePattern, Texture2D>();
        static readonly Dictionary<Texture, Material> lineCache = new Dictionary<Texture, Material>();
        static Material lineDefault; // テクスチャなし用 (Dictionary は null キー不可)

        static Material LoadBase(string resource, string shaderName)
        {
            var m = Resources.Load<Material>("HomeMake/" + resource);
            if (m != null) return m;
            var sh = Shader.Find(shaderName);
            if (sh == null)
            {
                Debug.LogError($"[HomeMake] シェーダー {shaderName} が見つかりません。メニューの HomeMake > 初期設定 を実行してください。");
                sh = Shader.Find("Hidden/Internal-Colored");
            }
            return new Material(sh);
        }

        static Material LitBase => litBase != null ? litBase : (litBase = LoadBase("Lit", "Standard"));
        static Material SpriteBase => spriteBase != null ? spriteBase : (spriteBase = LoadBase("Sprite", "Sprites/Default"));

        public static Material Glass
        {
            get
            {
                if (glassBase == null)
                {
                    glassBase = Resources.Load<Material>("HomeMake/Glass");
                    if (glassBase == null)
                    {
                        glassBase = new Material(LitBase);
                        glassBase.color = new Color(0.65f, 0.8f, 0.95f, 1f);
                    }
                }
                return glassBase;
            }
        }

        /// <summary>柄付きの不透明マテリアル。メッシュの UV はメートル単位であることを前提にする。</summary>
        public static Material Lit(Color color, SurfacePattern pattern = SurfacePattern.Plain, float smoothness = 0.15f)
        {
            string key = ColorUtility.ToHtmlStringRGB(color) + "_" + (int)pattern + "_" + smoothness.ToString("0.00");
            if (litCache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(LitBase) { name = "HM_" + key };
            m.color = color;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (pattern != SurfacePattern.Plain)
            {
                m.mainTexture = Texture(pattern);
                float s = 1f / PatternMeters(pattern);
                m.mainTextureScale = new Vector2(s, s);
            }
            litCache[key] = m;
            return m;
        }

        /// <summary>頂点カラーで色を付ける線・半透明表示用マテリアル。</summary>
        public static Material Sprite(Texture tex = null)
        {
            // Unity 6.7 では GetInstanceID() がエラー扱いのため、Texture 参照そのものをキーにする
            if (tex == null)
            {
                if (lineDefault == null) lineDefault = new Material(SpriteBase);
                return lineDefault;
            }
            if (lineCache.TryGetValue(tex, out var m) && m != null) return m;
            m = new Material(SpriteBase) { mainTexture = tex };
            lineCache[tex] = m;
            return m;
        }

        public static Texture2D Texture(SurfacePattern p)
        {
            if (textures.TryGetValue(p, out var t) && t != null) return t;
            t = Generate(p);
            textures[p] = t;
            return t;
        }

        // ---- 柄の生成 ----

        const int N = 256;

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 1442695041;
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= h >> 16;
                return (h & 0xffff) / 65535f;
            }
        }

        static float ValueNoise(float x, float y, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float xf = x - xi, yf = y - yi;
            float u = xf * xf * (3 - 2 * xf), v = yf * yf * (3 - 2 * yf);
            float a = Hash(xi, yi, seed), b = Hash(xi + 1, yi, seed);
            float c = Hash(xi, yi + 1, seed), d = Hash(xi + 1, yi + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }

        // 継ぎ目なくタイルできるノイズ (周期 period)
        static float TileNoise(float x, float y, int period, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float xf = x - xi, yf = y - yi;
            float u = xf * xf * (3 - 2 * xf), v = yf * yf * (3 - 2 * yf);
            int x0 = ((xi % period) + period) % period, y0 = ((yi % period) + period) % period;
            int x1 = (x0 + 1) % period, y1 = (y0 + 1) % period;
            float a = Hash(x0, y0, seed), b = Hash(x1, y0, seed);
            float c = Hash(x0, y1, seed), d = Hash(x1, y1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }

        static Texture2D Generate(SurfacePattern p)
        {
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4,
                name = "HM_" + p,
            };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float g = Sample(p, x, y);
                byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(g * 255f), 0, 255);
                px[y * N + x] = new Color32(b, b, b, 255);
            }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        static float Sample(SurfacePattern p, int x, int y)
        {
            float fx = x / (float)N, fy = y / (float)N;
            switch (p)
            {
                case SurfacePattern.Wood:
                {
                    // 1.2m 四方に幅 15cm の板 8 枚、板ごとに継ぎ目の位置をずらす
                    int plank = Mathf.FloorToInt(fx * 8f);
                    float local = fx * 8f - plank;
                    float shift = Hash(plank, 0, 7) * 1f;
                    float along = Mathf.Repeat(fy + shift, 1f);
                    float grain = TileNoise(fx * 8f * 2f, along * 3f, 48, 11) * 0.5f
                                  + Mathf.Sin((along * 40f + TileNoise(plank * 3, along * 6f, 6, 5) * 6f)) * 0.04f;
                    float tone = 0.80f + Hash(plank, Mathf.FloorToInt((fy + shift) * 1f), 3) * 0.16f;
                    float v = tone + (grain - 0.25f) * 0.18f;
                    if (local < 0.02f || local > 0.98f) v *= 0.72f;
                    if (along < 0.006f || along > 0.994f) v *= 0.75f;
                    return v;
                }
                case SurfacePattern.Tile:
                {
                    // 30cm 角のタイル 3x3、目地
                    float tx = fx * 3f, ty = fy * 3f;
                    float lx = tx - Mathf.Floor(tx), ly = ty - Mathf.Floor(ty);
                    float n = TileNoise(fx * 24f, fy * 24f, 24, 2) * 0.05f;
                    float tone = 0.92f + Hash(Mathf.FloorToInt(tx), Mathf.FloorToInt(ty), 9) * 0.05f;
                    bool joint = lx < 0.025f || lx > 0.975f || ly < 0.025f || ly > 0.975f;
                    return joint ? 0.66f : tone + n;
                }
                case SurfacePattern.Tatami:
                {
                    // 182cm 四方に畳 2 枚 (91x182)、い草の目
                    float lx = fx * 2f - Mathf.Floor(fx * 2f);
                    bool edge = lx < 0.035f || lx > 0.965f || fy < 0.018f || fy > 0.982f;
                    if (edge) return 0.35f; // 畳縁
                    float weave = 0.86f + Mathf.Sin(fy * N * 0.9f) * 0.05f + TileNoise(fx * 64f, fy * 8f, 64, 4) * 0.08f;
                    return weave;
                }
                case SurfacePattern.Carpet:
                    return 0.82f + TileNoise(fx * 128f, fy * 128f, 128, 6) * 0.14f + TileNoise(fx * 16f, fy * 16f, 16, 8) * 0.06f;
                case SurfacePattern.Fabric:
                {
                    float w = Mathf.Abs(Mathf.Sin(x * 0.9f)) * 0.03f + Mathf.Abs(Mathf.Sin(y * 0.9f)) * 0.03f;
                    return 0.92f + w + TileNoise(fx * 32f, fy * 32f, 32, 12) * 0.04f;
                }
                case SurfacePattern.Brick:
                {
                    // 90cm 四方に高さ 7.5cm のレンガ 12 段、幅 22.5cm
                    int row = Mathf.FloorToInt(fy * 12f);
                    float ly = fy * 12f - row;
                    float bx = fx * 4f + (row % 2) * 0.5f;
                    int col = Mathf.FloorToInt(bx);
                    float lx = bx - col;
                    bool mortar = ly < 0.1f || lx < 0.03f;
                    if (mortar) return 0.95f;
                    return 0.62f + Hash(col % 4, row, 21) * 0.2f + TileNoise(fx * 48f, fy * 48f, 48, 13) * 0.08f;
                }
                case SurfacePattern.Panel:
                {
                    // 縦張りの板 (幅 15cm)
                    int plank = Mathf.FloorToInt(fx * 8f);
                    float local = fx * 8f - plank;
                    float tone = 0.82f + Hash(plank, 1, 17) * 0.12f;
                    float grain = TileNoise(fx * 32f, fy * 4f, 32, 19) * 0.1f;
                    if (local < 0.03f) return 0.6f;
                    return tone + grain;
                }
                case SurfacePattern.Stone:
                {
                    // 60cm 角の石目タイル
                    float tx = fx * 2f, ty = fy * 2f;
                    float lx = tx - Mathf.Floor(tx), ly = ty - Mathf.Floor(ty);
                    bool joint = lx < 0.012f || lx > 0.988f || ly < 0.012f || ly > 0.988f;
                    if (joint) return 0.7f;
                    float marble = TileNoise(fx * 8f, fy * 8f, 8, 31) * 0.5f + TileNoise(fx * 32f, fy * 32f, 32, 33) * 0.25f;
                    float vein = Mathf.Abs(Mathf.Sin((fx + fy) * 10f + marble * 8f));
                    return 0.86f + marble * 0.08f - (vein < 0.08f ? 0.08f : 0f);
                }
                default:
                    return 1f;
            }
        }
    }
}
