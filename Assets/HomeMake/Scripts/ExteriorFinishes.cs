using System.Collections.Generic;
using UnityEngine;

namespace HomeMake
{
    /// <summary>外壁の仕上げ (タイル) 1 種類。色・大きさ・質感からテクスチャを作る。</summary>
    public class ExteriorFinish
    {
        public string id;          // 品番 (TD-11 など)
        public string name;        // 色の名前
        public string series;      // ハイドロテクトタイル / グレイスタイル
        public bool accent;        // アクセント用 (部分貼り)
        public Color a, b;         // タイルの色 (1 枚ごとに a〜b の間でばらつく)
        public Color joint;        // 目地の色
        public float pitchW, pitchH, jointW;   // タイル 1 枚分 (目地込み) の幅・高さと目地の幅 (m)
        public int cols, rows;     // テクスチャ 1 枚に入るタイルの数 (横・縦)
        public float rough;        // 割肌のざらつき (0〜1)
        public float stone;        // 石目の流れ模様 (0〜1)
        public float gloss;        // つや
        public bool wood;          // フローリング (板目・乱尺)
    }

    /// <summary>
    /// 外壁タイルの一覧。一条工務店の仕様書の色見本 (写真) から、色・目地・大きさを似せて作っている。
    /// 写真や画像は使わず、テクスチャはコードで生成する。
    /// </summary>
    public static class ExteriorFinishes
    {
        public const string DefaultId = "TD-11";
        public const string Hydrotect = "ハイドロテクトタイル";
        public const string Grace = "グレイスタイル";
        public const string Moqulia = "モクリア";
        public const string DefaultFloorId = "MQ-GW";

        static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        static List<ExteriorFinish> all;

        public static List<ExteriorFinish> All
        {
            get
            {
                if (all == null) Init();
                return all;
            }
        }

        public static ExteriorFinish Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return All.Find(f => f.id == id);
        }

        static ExteriorFinish Ht(string id, string name, Color tile, float spread, Color joint, float rough, float gloss)
        {
            return new ExteriorFinish
            {
                id = id, name = name, series = Hydrotect,
                a = tile * (1f - spread), b = tile * (1f + spread), joint = joint,
                pitchW = 0.2275f, pitchH = 0.065f, jointW = 0.006f, cols = 4, rows = 14,
                rough = rough, gloss = gloss,
            };
        }

        static ExteriorFinish Gr(string id, string name, Color a, Color b, Color joint)
        {
            return new ExteriorFinish
            {
                id = id, name = name, series = Grace, accent = true,
                a = a, b = b, joint = joint,
                pitchW = 0.6f, pitchH = 0.3f, jointW = 0.006f, cols = 2, rows = 4,
                rough = 0.15f, stone = 1f, gloss = 0.3f,
            };
        }

        // フローリング (モクリア): 幅 15cm × 長さ 90cm の板を乱尺に。テクスチャ 1 枚 = 長さ 2 枚 × 幅 8 枚
        static ExteriorFinish Mq(string id, string name, Color a, Color b, Color grain)
        {
            return new ExteriorFinish
            {
                id = id, name = name, series = Moqulia, wood = true,
                a = a, b = b, joint = grain,
                pitchW = 0.9f, pitchH = 0.15f, jointW = 0.0015f, cols = 2, rows = 8,
                rough = 0f, gloss = 0.4f,
            };
        }

        static void Init()
        {
            all = new List<ExteriorFinish>
            {
                // ハイドロテクトタイル 全面貼り (ボーダータイル、馬目地)
                Ht("TD-11", "ホワイト", new Color(0.91f, 0.89f, 0.83f), 0.03f, new Color(0.62f, 0.61f, 0.58f), 0.15f, 0.35f),
                Ht("TD-12", "ブラック", new Color(0.34f, 0.34f, 0.35f), 0.12f, new Color(0.13f, 0.13f, 0.14f), 0.35f, 0.4f),
                Ht("TD-13", "オレンジ", new Color(0.87f, 0.62f, 0.30f), 0.05f, new Color(0.52f, 0.38f, 0.21f), 0.2f, 0.3f),
                Ht("TD-14", "ピンク", new Color(0.86f, 0.73f, 0.58f), 0.05f, new Color(0.55f, 0.46f, 0.38f), 0.2f, 0.3f),
                Ht("TD-15", "ブラウン", new Color(0.60f, 0.54f, 0.47f), 0.07f, new Color(0.30f, 0.27f, 0.24f), 0.5f, 0.25f),
                Ht("TD-16", "ミストグレー", new Color(0.60f, 0.61f, 0.62f), 0.06f, new Color(0.22f, 0.23f, 0.25f), 0.85f, 0.15f),
                Ht("TD-17", "モルトベージュ", new Color(0.80f, 0.69f, 0.47f), 0.06f, new Color(0.40f, 0.33f, 0.22f), 0.85f, 0.15f),
                // グレイスタイル (大判タイル・アクセント貼り)
                Gr("TF-1", "イエロー", new Color(0.87f, 0.84f, 0.77f), new Color(0.83f, 0.75f, 0.60f), new Color(0.70f, 0.68f, 0.64f)),
                Gr("TF-2", "サンド", new Color(0.60f, 0.61f, 0.63f), new Color(0.74f, 0.68f, 0.60f), new Color(0.55f, 0.55f, 0.55f)),
                Gr("TF-3", "ブラック", new Color(0.30f, 0.33f, 0.37f), new Color(0.46f, 0.50f, 0.54f), new Color(0.24f, 0.25f, 0.27f)),
                // フローリング モクリア (色見本の写真の平均色から)
                Mq("MQ-WW", "ホワイト・ウォールナット", new Color(0.76f, 0.73f, 0.68f), new Color(0.82f, 0.79f, 0.74f), new Color(0.62f, 0.58f, 0.52f)),
                Mq("MQ-LW", "ライト・ウォールナット", new Color(0.74f, 0.63f, 0.47f), new Color(0.82f, 0.71f, 0.54f), new Color(0.58f, 0.46f, 0.31f)),
                Mq("MQ-GW", "グレー・ウォールナット", new Color(0.60f, 0.50f, 0.36f), new Color(0.69f, 0.58f, 0.42f), new Color(0.42f, 0.33f, 0.23f)),
                Mq("MQ-BW", "ビター・ウォールナット", new Color(0.27f, 0.22f, 0.17f), new Color(0.34f, 0.28f, 0.21f), new Color(0.17f, 0.13f, 0.10f)),
            };
        }

        public static List<ExteriorFinish> OfSeries(string series) => All.FindAll(f => f.series == series);

        /// <summary>この仕上げのマテリアル (メッシュの UV はメートル単位)。</summary>
        public static Material Material(ExteriorFinish f)
        {
            if (materials.TryGetValue(f.id, out var m) && m != null) return m;
            m = new Material(MaterialLibrary.LitBase) { name = "HM_Ext_" + f.id };
            m.color = Color.white;
            m.mainTexture = Generate(f);
            m.mainTextureScale = new Vector2(1f / (f.cols * f.pitchW), 1f / (f.rows * f.pitchH));
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", f.gloss);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            materials[f.id] = m;
            return m;
        }

        // ---------------- 屋根一体型の太陽光パネル ----------------

        static Material solarMat;
        const float SolarModuleW = 1.0f, SolarModuleH = 1.65f;   // パネル 1 枚 (横・流れ方向) の大きさ
        const int SolarCellsX = 6, SolarCellsY = 10;

        /// <summary>
        /// 屋根一体型の太陽光パネル (一条工務店の屋根のように、屋根の上面すべてがパネル)。
        /// 濃紺のセルが並び、セルの間は細い銀色の線、パネルの継ぎ目は黒い細い目地。テクスチャ 1 枚 = パネル 2 × 1 枚。
        /// </summary>
        public static Material SolarRoofMaterial()
        {
            if (solarMat != null) return solarMat;
            solarMat = new Material(MaterialLibrary.LitBase) { name = "HM_SolarRoof", color = Color.white };
            solarMat.mainTexture = GenerateSolar();
            solarMat.mainTextureScale = new Vector2(1f / (SolarModuleW * 2f), 1f / SolarModuleH);
            if (solarMat.HasProperty("_Glossiness")) solarMat.SetFloat("_Glossiness", 0.82f);
            if (solarMat.HasProperty("_Metallic")) solarMat.SetFloat("_Metallic", 0.15f);
            return solarMat;
        }

        static Texture2D GenerateSolar()
        {
            const int W = 512, H = 420;   // 2.0m × 1.65m
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8, name = "HM_SolarRoof",
            };
            var px = new Color32[W * H];
            var cell = new Color(0.07f, 0.09f, 0.15f);
            var busbar = new Color(0.42f, 0.44f, 0.48f);
            var frame = new Color(0.04f, 0.04f, 0.05f);
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float mx = x / (float)W * 2f, my = y / (float)H;          // パネル単位 (横 0〜2, 縦 0〜1)
                float lx = mx - Mathf.Floor(mx);
                Color c;
                if (lx < 0.012f || lx > 0.988f || my < 0.008f || my > 0.992f) c = frame;   // パネルの継ぎ目
                else
                {
                    float cx = lx * SolarCellsX, cy = my * SolarCellsY;
                    float fx = cx - Mathf.Floor(cx), fy = cy - Mathf.Floor(cy);
                    if (fx < 0.025f || fx > 0.975f || fy < 0.02f || fy > 0.98f) c = busbar * 0.7f;   // セルの間
                    else
                    {
                        int ci = Mathf.FloorToInt(cx) + Mathf.FloorToInt(mx) * SolarCellsX, cj = Mathf.FloorToInt(cy);
                        float tone = 0.9f + MaterialLibrary.Hash(ci, cj, 77) * 0.2f;
                        c = cell * tone;
                        // セルの中の細い電極 (縦に 3 本)
                        float bx = fx * 3f - Mathf.Floor(fx * 3f);
                        if (Mathf.Abs(bx - 0.5f) < 0.02f) c = Color.Lerp(c, busbar, 0.45f);
                    }
                }
                px[y * W + x] = (Color32)c;
            }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        const int N = 512;

        static Texture2D Generate(ExteriorFinish f)
        {
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
                name = "HM_Ext_" + f.id,
            };
            var px = new Color32[N * N];
            float W = f.cols * f.pitchW, H = f.rows * f.pitchH;
            int seed = f.id.GetHashCode() & 0xffff;
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float fx = x / (float)N, fy = y / (float)N;
                Color c = Sample(f, fx, fy, W, H, seed);
                px[y * N + x] = (Color32)new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);
            }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        static Color SampleWood(ExteriorFinish f, float fx, float fy, float W, float H, int seed)
        {
            // 板の段 (幅方向) と、段ごとにばらばらにずらした継ぎ目 (乱尺)
            float my = fy * H;
            int row = Mathf.Min(Mathf.FloorToInt(my / f.pitchH), f.rows - 1);
            float ly = my - row * f.pitchH;
            float shift = Mathf.Floor(MaterialLibrary.Hash(row, 3, seed) * 6f) / 6f * f.pitchW;
            float mx = fx * W + shift;
            int col = Mathf.FloorToInt(mx / f.pitchW);
            float lx = mx - col * f.pitchW;
            int colW = ((col % f.cols) + f.cols) % f.cols;
            if (lx < f.jointW || ly < f.jointW) return f.joint * 0.85f;

            float h = MaterialLibrary.Hash(colW, row, seed + 7);
            Color c = Color.Lerp(f.a, f.b, h);
            // 木目: 長さ方向に流れる筋と、ところどころの濃いすじ
            int k = colW * 31 + row * 17;
            float grain = MaterialLibrary.TileNoise(fx * 6f, fy * 220f, 6, seed + 11 + k);
            float fine = MaterialLibrary.TileNoise(fx * 40f, fy * 400f, 40, seed + 13);
            float wave = Mathf.Sin((ly / f.pitchH * 3f + grain * 2.2f + h * 5f) * Mathf.PI * 2f);
            c = Color.Lerp(c, f.joint, Mathf.Clamp01(wave - 0.55f) * 0.55f + (fine - 0.5f) * 0.15f);
            float shade = 1f + (grain - 0.5f) * 0.12f;
            // 板の長辺の縁にごく細い面取り
            float t = ly / f.pitchH;
            if (t < 0.03f) shade *= 0.9f;
            return c * shade;
        }

        static Color Sample(ExteriorFinish f, float fx, float fy, float W, float H, int seed)
        {
            if (f.wood) return SampleWood(f, fx, fy, W, H, seed);
            float fine = MaterialLibrary.TileNoise(fx * 160f, fy * 160f, 160, seed + 1);
            float mid = MaterialLibrary.TileNoise(fx * 48f, fy * 48f, 48, seed + 2);

            // 段 (行) と、段ごとに半枚ずらした列 (馬目地)
            float my = fy * H;
            int row = Mathf.Min(Mathf.FloorToInt(my / f.pitchH), f.rows - 1);
            float ly = my - row * f.pitchH;
            float mx = fx * W + (row % 2) * 0.5f * f.pitchW;
            int col = Mathf.FloorToInt(mx / f.pitchW);
            float lx = mx - col * f.pitchW;
            int colW = ((col % f.cols) + f.cols) % f.cols;

            // 割肌は目地の縁がでこぼこ
            float jw = f.jointW * (1f + (fine - 0.5f) * f.rough * 1.6f);
            if (lx < jw || ly < jw)
                return f.joint * (0.92f + fine * 0.16f);

            float h = MaterialLibrary.Hash(colW, row, seed + 7);
            Color c = Color.Lerp(f.a, f.b, h);

            float shade = 1f + (fine - 0.5f) * (0.05f + 0.2f * f.rough) + (mid - 0.5f) * 0.25f * f.rough;
            if (f.stone > 0f)
            {
                // 石目: 横に流れる模様と、タイルごとに違う濃淡のむら
                float streak = MaterialLibrary.TileNoise(fx * 8f, fy * 32f, 8, seed + 3 + colW * 5 + row * 11);
                float cloud = MaterialLibrary.TileNoise(fx * 12f, fy * 12f, 12, seed + 4);
                shade += ((streak - 0.5f) * 0.22f + (cloud - 0.5f) * 0.14f) * f.stone;
                c = Color.Lerp(c, Color.Lerp(f.a, f.b, 1f - h), Mathf.Clamp01(streak - 0.35f) * 0.5f * f.stone);
            }

            // 光は上から: タイルの下の縁に影、上の縁を少し明るく
            float t = (ly - jw) / Mathf.Max(0.001f, f.pitchH - jw);
            if (t < 0.12f) shade *= 0.8f + t / 0.12f * 0.2f;
            else if (t > 0.9f) shade *= 1.05f;
            float s = (lx - jw) / Mathf.Max(0.001f, f.pitchW - jw);
            if (s > 0.97f) shade *= 0.92f;
            return c * shade;
        }
    }
}
