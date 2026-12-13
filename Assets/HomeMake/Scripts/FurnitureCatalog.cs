using System;
using System.Collections.Generic;
using UnityEngine;

namespace HomeMake
{
    /// <summary>
    /// 家具の定義。形は Unity の基本図形 (箱・円柱・球) を組み合わせて作る。
    /// 家具のローカル座標では +Z が「正面」、原点は床面の中心。
    /// </summary>
    public class FurnitureDef
    {
        public string id;
        public string name;
        public string category;
        public Vector3 size;        // 幅 (X) x 高さ (Y) x 奥行き (Z) (m)
        public Color defaultColor;
        public Action<FurnitureBuilder> build;
        public bool outdoor;        // 地面に置く (階の床の高さではなく)
        public bool resizable;      // 置いた家具ごとに大きさを変えられる (作り付けの収納など。build は f.size を使う)
    }

    public class FurnitureBuilder
    {
        public Transform root;
        public Color main;
        public Vector3 size;

        public static readonly Color White = new Color(0.95f, 0.95f, 0.94f);
        public static readonly Color Dark = new Color(0.16f, 0.16f, 0.17f);
        public static readonly Color Metal = new Color(0.7f, 0.71f, 0.72f);
        public static readonly Color Wood = new Color(0.72f, 0.54f, 0.36f);

        /// <summary>箱を追加 (center は底面ではなく箱の中心)</summary>
        public Transform Box(Vector3 center, Vector3 sz, Color c, float smooth = 0.2f)
        {
            return Prim(PrimitiveType.Cube, center, sz, c, smooth);
        }

        /// <summary>縦向きの円柱 (直径 d、高さ h、bottom は下端の高さ)</summary>
        public Transform Cyl(float x, float bottom, float z, float d, float h, Color c, float smooth = 0.2f)
        {
            return Prim(PrimitiveType.Cylinder, new Vector3(x, bottom + h * 0.5f, z), new Vector3(d, h * 0.5f, d), c, smooth);
        }

        public Transform Sphere(Vector3 center, Vector3 sz, Color c, float smooth = 0.2f)
        {
            return Prim(PrimitiveType.Sphere, center, sz, c, smooth);
        }

        Transform Prim(PrimitiveType type, Vector3 center, Vector3 scale, Color c, float smooth)
        {
            var go = GameObject.CreatePrimitive(type);
            var col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.Destroy(col);
            go.transform.SetParent(root, false);
            go.transform.localPosition = center;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = MaterialLibrary.Lit(c, SurfacePattern.Plain, smooth);
            return go.transform;
        }

        // 4 本脚
        public void Legs(float w, float d, float h, float thick, Color c, float inset = 0.04f)
        {
            float x = w * 0.5f - inset - thick * 0.5f;
            float z = d * 0.5f - inset - thick * 0.5f;
            for (int i = 0; i < 4; i++)
            {
                float sx = (i & 1) == 0 ? -1 : 1, sz = (i & 2) == 0 ? -1 : 1;
                Box(new Vector3(sx * x, h * 0.5f, sz * z), new Vector3(thick, h, thick), c);
            }
        }
    }

    public static class FurnitureCatalog
    {
        public static readonly string[] Categories = { "リビング", "ダイニング・キッチン", "寝室・収納", "水まわり", "その他", "外構" };

        static List<FurnitureDef> all;
        static Dictionary<string, FurnitureDef> byId;

        public static List<FurnitureDef> All
        {
            get { if (all == null) Init(); return all; }
        }

        public static FurnitureDef Get(string id)
        {
            if (all == null) Init();
            return id != null && byId.TryGetValue(id, out var d) ? d : null;
        }

        static void Add(string id, string name, string cat, float w, float h, float d, Color c, Action<FurnitureBuilder> build, bool outdoor = false)
        {
            var def = new FurnitureDef { id = id, name = name, category = cat, size = new Vector3(w, h, d), defaultColor = c, build = build, outdoor = outdoor };
            all.Add(def);
            byId[id] = def;
        }

        static void AddResizable(string id, string name, string cat, float w, float h, float d, Color c, Action<FurnitureBuilder> build)
        {
            Add(id, name, cat, w, h, d, c, build);
            byId[id].resizable = true;
        }

        /// <summary>家具の大きさ。大きさを変えられる家具で、置いた家具に大きさが入っていればその大きさ。</summary>
        public static Vector3 SizeOf(FurnitureDef def, FurnitureItem item)
        {
            if (def == null) return Vector3.one;
            if (def.resizable && item != null && item.size.x > 0.01f && item.size.y > 0.01f && item.size.z > 0.01f) return item.size;
            return def.size;
        }

        /// <summary>家具の GameObject を作る。</summary>
        public static GameObject Create(FurnitureDef def, Color color, Transform parent, Vector3? sizeOverride = null)
        {
            var size = sizeOverride ?? def.size;
            var go = new GameObject(def.name);
            go.transform.SetParent(parent, false);
            var fb = new FurnitureBuilder { root = go.transform, main = color, size = size };
            def.build(fb);
            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, size.y * 0.5f, 0f);
            box.size = new Vector3(size.x, Mathf.Max(size.y, 0.05f), size.z);
            return go;
        }

        static void Init()
        {
            all = new List<FurnitureDef>();
            byId = new Dictionary<string, FurnitureDef>();
            Color white = FurnitureBuilder.White, dark = FurnitureBuilder.Dark, metal = FurnitureBuilder.Metal, wood = FurnitureBuilder.Wood;

            // ---------------- リビング ----------------
            Add("sofa3", "ソファ (3人掛け)", Categories[0], 1.9f, 0.8f, 0.85f, new Color(0.55f, 0.6f, 0.66f), f =>
            {
                Color c = f.main;
                f.Box(new Vector3(0, 0.06f, 0), new Vector3(1.86f, 0.12f, 0.8f), dark);
                f.Box(new Vector3(0, 0.27f, 0.05f), new Vector3(1.6f, 0.3f, 0.7f), c);
                f.Box(new Vector3(0, 0.5f, -0.33f), new Vector3(1.6f, 0.6f, 0.2f), c);
                f.Box(new Vector3(-0.85f, 0.35f, 0), new Vector3(0.2f, 0.46f, 0.85f), c);
                f.Box(new Vector3(0.85f, 0.35f, 0), new Vector3(0.2f, 0.46f, 0.85f), c);
            });
            Add("sofa1", "1人掛けソファ", Categories[0], 0.85f, 0.8f, 0.85f, new Color(0.55f, 0.6f, 0.66f), f =>
            {
                Color c = f.main;
                f.Box(new Vector3(0, 0.06f, 0), new Vector3(0.8f, 0.12f, 0.8f), dark);
                f.Box(new Vector3(0, 0.27f, 0.05f), new Vector3(0.55f, 0.3f, 0.7f), c);
                f.Box(new Vector3(0, 0.5f, -0.33f), new Vector3(0.55f, 0.6f, 0.2f), c);
                f.Box(new Vector3(-0.33f, 0.35f, 0), new Vector3(0.18f, 0.46f, 0.85f), c);
                f.Box(new Vector3(0.33f, 0.35f, 0), new Vector3(0.18f, 0.46f, 0.85f), c);
            });
            Add("lowtable", "ローテーブル", Categories[0], 1.0f, 0.4f, 0.5f, wood, f =>
            {
                f.Box(new Vector3(0, 0.375f, 0), new Vector3(1.0f, 0.05f, 0.5f), f.main);
                f.Legs(1.0f, 0.5f, 0.35f, 0.05f, f.main);
            });
            Add("tvboard", "テレビ台 + テレビ", Categories[0], 1.6f, 1.15f, 0.42f, new Color(0.42f, 0.3f, 0.2f), f =>
            {
                f.Box(new Vector3(0, 0.22f, 0), new Vector3(1.6f, 0.4f, 0.42f), f.main);
                f.Box(new Vector3(0, 0.02f, 0), new Vector3(1.5f, 0.04f, 0.38f), dark);
                f.Box(new Vector3(0, 0.45f, -0.05f), new Vector3(0.35f, 0.04f, 0.2f), dark);
                f.Box(new Vector3(0, 0.8f, -0.06f), new Vector3(1.25f, 0.72f, 0.05f), dark, 0.7f);
            });
            Add("rug", "ラグ", Categories[0], 2.0f, 0.01f, 1.4f, new Color(0.85f, 0.8f, 0.7f), f =>
            {
                f.Box(new Vector3(0, 0.006f, 0), new Vector3(2.0f, 0.012f, 1.4f), f.main, 0f);
            });
            Add("bookshelf", "本棚", Categories[0], 0.8f, 1.8f, 0.3f, wood, f =>
            {
                Color c = f.main;
                f.Box(new Vector3(-0.39f, 0.9f, 0), new Vector3(0.02f, 1.8f, 0.3f), c);
                f.Box(new Vector3(0.39f, 0.9f, 0), new Vector3(0.02f, 1.8f, 0.3f), c);
                f.Box(new Vector3(0, 0.9f, -0.14f), new Vector3(0.8f, 1.8f, 0.02f), c);
                for (int i = 0; i < 6; i++)
                    f.Box(new Vector3(0, 0.02f + i * 0.352f, 0), new Vector3(0.76f, 0.02f, 0.3f), c);
                Color[] books = { new Color(0.6f, 0.2f, 0.2f), new Color(0.2f, 0.35f, 0.55f), new Color(0.85f, 0.8f, 0.65f), new Color(0.3f, 0.45f, 0.3f) };
                for (int s = 0; s < 5; s++)
                for (int b = 0; b < 5; b++)
                {
                    float bh = 0.22f + ((s * 3 + b) % 3) * 0.03f;
                    f.Box(new Vector3(-0.28f + b * 0.12f, 0.03f + s * 0.352f + bh * 0.5f, 0.0f), new Vector3(0.1f, bh, 0.2f), books[(s + b) % 4]);
                }
            });
            Add("plant", "観葉植物", Categories[0], 0.5f, 1.3f, 0.5f, new Color(0.3f, 0.5f, 0.3f), f =>
            {
                f.Cyl(0, 0, 0, 0.36f, 0.4f, new Color(0.85f, 0.85f, 0.82f));
                f.Cyl(0, 0.4f, 0, 0.04f, 0.4f, new Color(0.35f, 0.25f, 0.15f));
                f.Sphere(new Vector3(0, 0.95f, 0), new Vector3(0.55f, 0.6f, 0.55f), f.main);
                f.Sphere(new Vector3(0.1f, 0.8f, 0.08f), new Vector3(0.35f, 0.35f, 0.35f), f.main * 0.9f);
            });
            Add("floorlamp", "フロアランプ", Categories[0], 0.35f, 1.6f, 0.35f, white, f =>
            {
                f.Cyl(0, 0, 0, 0.3f, 0.03f, dark);
                f.Cyl(0, 0.03f, 0, 0.025f, 1.3f, dark);
                f.Cyl(0, 1.3f, 0, 0.35f, 0.3f, f.main);
            });

            // ---------------- ダイニング・キッチン ----------------
            Add("dining", "ダイニングテーブル", Categories[1], 1.4f, 0.72f, 0.8f, wood, f =>
            {
                f.Box(new Vector3(0, 0.7f, 0), new Vector3(1.4f, 0.04f, 0.8f), f.main);
                f.Legs(1.4f, 0.8f, 0.68f, 0.06f, f.main, 0.06f);
            });
            Add("chair", "椅子", Categories[1], 0.45f, 0.85f, 0.5f, wood, f =>
            {
                Color c = f.main;
                f.Box(new Vector3(0, 0.43f, 0.02f), new Vector3(0.45f, 0.04f, 0.45f), c);
                f.Legs(0.45f, 0.46f, 0.41f, 0.035f, c, 0.02f);
                f.Box(new Vector3(-0.19f, 0.64f, -0.21f), new Vector3(0.035f, 0.42f, 0.035f), c);
                f.Box(new Vector3(0.19f, 0.64f, -0.21f), new Vector3(0.035f, 0.42f, 0.035f), c);
                f.Box(new Vector3(0, 0.75f, -0.21f), new Vector3(0.42f, 0.16f, 0.03f), c);
            });
            Add("kitchen", "キッチン (I型 2.4m)", Categories[1], 2.4f, 0.85f, 0.65f, white, f =>
            {
                f.Box(new Vector3(0, 0.05f, 0.02f), new Vector3(2.4f, 0.1f, 0.6f), dark);
                f.Box(new Vector3(0, 0.45f, 0), new Vector3(2.4f, 0.7f, 0.62f), f.main);
                f.Box(new Vector3(0, 0.83f, 0), new Vector3(2.4f, 0.04f, 0.65f), new Color(0.82f, 0.82f, 0.8f), 0.6f);
                f.Box(new Vector3(-0.5f, 0.82f, 0.03f), new Vector3(0.7f, 0.04f, 0.42f), metal, 0.8f); // シンク
                f.Cyl(-0.5f, 0.85f, -0.22f, 0.03f, 0.3f, metal, 0.8f);                              // 蛇口
                f.Box(new Vector3(0.7f, 0.852f, 0.0f), new Vector3(0.6f, 0.01f, 0.5f), dark, 0.8f);  // コンロ
                for (int i = 0; i < 4; i++) // 扉の線
                    f.Box(new Vector3(-0.9f + i * 0.6f, 0.45f, 0.312f), new Vector3(0.01f, 0.66f, 0.01f), new Color(0.75f, 0.75f, 0.75f));
            });
            Add("fridge", "冷蔵庫", Categories[1], 0.65f, 1.8f, 0.68f, new Color(0.85f, 0.86f, 0.86f), f =>
            {
                f.Box(new Vector3(0, 0.9f, 0), new Vector3(0.65f, 1.8f, 0.68f), f.main, 0.6f);
                f.Box(new Vector3(0, 1.2f, 0.342f), new Vector3(0.64f, 0.01f, 0.01f), new Color(0.6f, 0.6f, 0.6f));
                f.Box(new Vector3(0.27f, 1.45f, 0.35f), new Vector3(0.02f, 0.3f, 0.02f), metal, 0.8f);
            });
            Add("kitchen_pen", "キッチン (ペニンシュラ 2.7m)", Categories[1], 2.7f, 0.85f, 0.95f, white, f =>
            {
                // 片側が壁に付く対面キッチン。-X 側 (壁側) にコンロ、+X 側にシンク。+Z が作業する側
                f.Box(new Vector3(0, 0.05f, 0.02f), new Vector3(2.7f, 0.1f, 0.9f), dark);
                f.Box(new Vector3(0, 0.45f, 0), new Vector3(2.7f, 0.7f, 0.92f), f.main);
                f.Box(new Vector3(0, 0.83f, 0), new Vector3(2.7f, 0.04f, 0.95f), new Color(0.82f, 0.82f, 0.8f), 0.6f);
                f.Box(new Vector3(0.45f, 0.82f, 0.12f), new Vector3(0.8f, 0.04f, 0.45f), metal, 0.8f);   // シンク
                f.Cyl(0.45f, 0.85f, -0.17f, 0.03f, 0.3f, metal, 0.8f);                                   // 蛇口
                f.Box(new Vector3(-0.85f, 0.852f, 0.1f), new Vector3(0.6f, 0.01f, 0.5f), dark, 0.8f);   // コンロ
                for (int i = 0; i < 4; i++) // 扉の線
                    f.Box(new Vector3(-0.81f + i * 0.54f, 0.45f, 0.462f), new Vector3(0.01f, 0.66f, 0.01f), new Color(0.75f, 0.75f, 0.75f));
            });
            Add("cupboard21", "カップボード (2.1m)", Categories[1], 2.1f, 1.9f, 0.45f, new Color(0.9f, 0.88f, 0.84f), f =>
            {
                f.Box(new Vector3(0, 0.45f, 0), new Vector3(2.1f, 0.9f, 0.45f), f.main);
                f.Box(new Vector3(0, 0.92f, 0), new Vector3(2.1f, 0.04f, 0.45f), new Color(0.6f, 0.6f, 0.6f));
                f.Box(new Vector3(0, 1.55f, -0.08f), new Vector3(2.1f, 0.7f, 0.3f), f.main);
                for (int i = 1; i < 3; i++) // 扉の線
                    f.Box(new Vector3(-1.05f + i * 0.7f, 0.45f, 0.226f), new Vector3(0.01f, 0.86f, 0.01f), new Color(0.75f, 0.75f, 0.73f));
            });
            Add("cupboard", "食器棚", Categories[1], 1.2f, 1.9f, 0.45f, new Color(0.9f, 0.88f, 0.84f), f =>
            {
                f.Box(new Vector3(0, 0.45f, 0), new Vector3(1.2f, 0.9f, 0.45f), f.main);
                f.Box(new Vector3(0, 0.92f, 0), new Vector3(1.2f, 0.04f, 0.45f), new Color(0.6f, 0.6f, 0.6f));
                f.Box(new Vector3(0, 1.55f, -0.08f), new Vector3(1.2f, 0.7f, 0.3f), f.main);
            });

            // ---------------- 寝室・収納 ----------------
            Add("bed_single", "シングルベッド", Categories[2], 1.0f, 0.75f, 2.05f, wood, f =>
            {
                f.Box(new Vector3(0, 0.15f, 0.02f), new Vector3(1.0f, 0.25f, 2.0f), f.main);
                f.Box(new Vector3(0, 0.37f, 0.03f), new Vector3(0.96f, 0.2f, 1.95f), white, 0f);
                f.Box(new Vector3(0, 0.38f, 0.45f), new Vector3(0.98f, 0.2f, 1.1f), new Color(0.75f, 0.8f, 0.86f), 0f); // 掛け布団
                f.Box(new Vector3(0, 0.5f, -0.75f), new Vector3(0.6f, 0.1f, 0.35f), white, 0f);
                f.Box(new Vector3(0, 0.38f, -1.0f), new Vector3(1.0f, 0.75f, 0.05f), f.main);
            });
            Add("bed_double", "ダブルベッド", Categories[2], 1.4f, 0.75f, 2.05f, wood, f =>
            {
                f.Box(new Vector3(0, 0.15f, 0.02f), new Vector3(1.4f, 0.25f, 2.0f), f.main);
                f.Box(new Vector3(0, 0.37f, 0.03f), new Vector3(1.36f, 0.2f, 1.95f), white, 0f);
                f.Box(new Vector3(0, 0.38f, 0.45f), new Vector3(1.38f, 0.2f, 1.1f), new Color(0.86f, 0.8f, 0.72f), 0f);
                f.Box(new Vector3(-0.33f, 0.5f, -0.75f), new Vector3(0.55f, 0.1f, 0.35f), white, 0f);
                f.Box(new Vector3(0.33f, 0.5f, -0.75f), new Vector3(0.55f, 0.1f, 0.35f), white, 0f);
                f.Box(new Vector3(0, 0.38f, -1.0f), new Vector3(1.4f, 0.75f, 0.05f), f.main);
            });
            Add("futon", "布団", Categories[2], 1.0f, 0.15f, 2.1f, new Color(0.9f, 0.85f, 0.75f), f =>
            {
                f.Box(new Vector3(0, 0.05f, 0), new Vector3(1.0f, 0.1f, 2.1f), white, 0f);
                f.Box(new Vector3(0, 0.1f, 0.3f), new Vector3(1.0f, 0.08f, 1.4f), f.main, 0f);
                f.Box(new Vector3(0, 0.12f, -0.8f), new Vector3(0.55f, 0.08f, 0.32f), white, 0f);
            });
            Add("desk", "デスク", Categories[2], 1.2f, 0.72f, 0.6f, wood, f =>
            {
                f.Box(new Vector3(0, 0.7f, 0), new Vector3(1.2f, 0.03f, 0.6f), f.main);
                f.Legs(1.2f, 0.6f, 0.69f, 0.04f, dark, 0.03f);
            });
            Add("wardrobe", "ワードローブ", Categories[2], 1.0f, 1.9f, 0.6f, new Color(0.9f, 0.88f, 0.84f), f =>
            {
                f.Box(new Vector3(0, 0.95f, 0), new Vector3(1.0f, 1.9f, 0.6f), f.main);
                f.Box(new Vector3(0, 0.95f, 0.302f), new Vector3(0.01f, 1.86f, 0.01f), new Color(0.6f, 0.6f, 0.6f));
                f.Box(new Vector3(-0.06f, 1.0f, 0.31f), new Vector3(0.02f, 0.25f, 0.02f), metal, 0.8f);
                f.Box(new Vector3(0.06f, 1.0f, 0.31f), new Vector3(0.02f, 0.25f, 0.02f), metal, 0.8f);
            });
            Add("chest", "チェスト", Categories[2], 0.8f, 0.9f, 0.45f, wood, f =>
            {
                f.Box(new Vector3(0, 0.45f, 0), new Vector3(0.8f, 0.9f, 0.45f), f.main);
                for (int i = 0; i < 3; i++)
                {
                    f.Box(new Vector3(0, 0.3f + i * 0.28f, 0.227f), new Vector3(0.78f, 0.01f, 0.01f), f.main * 0.7f);
                    f.Box(new Vector3(0, 0.18f + i * 0.28f, 0.235f), new Vector3(0.15f, 0.02f, 0.02f), metal, 0.8f);
                }
            });

            // ---------------- 作り付けの収納 (大きさを変えられる。床から天井まで) ----------------
            Color closetWhite = new Color(0.94f, 0.93f, 0.9f);
            AddResizable("closet_fold", "クローゼット (折れ戸)", Categories[2], 1.8f, 2.4f, 0.6f, closetWhite, f =>
            {
                Vector3 s = f.size;
                float dh = Mathf.Min(2.0f, s.y - 0.05f);
                f.Box(new Vector3(0, s.y * 0.5f, -0.015f), new Vector3(s.x, s.y, s.z - 0.03f), f.main * 0.97f, 0.1f);
                f.Box(new Vector3(0, (dh + s.y) * 0.5f, s.z * 0.5f - 0.03f), new Vector3(s.x, s.y - dh, 0.02f), f.main, 0.1f);   // 扉の上の壁
                // 折れ戸: 2 枚 1 組で、幅 45cm 前後の扉を並べる
                int pairs = Mathf.Max(1, Mathf.RoundToInt(s.x / 0.9f));
                int n = pairs * 2;
                float lw = s.x / n;
                for (int i = 0; i < n; i++)
                {
                    float x = -s.x * 0.5f + lw * (i + 0.5f);
                    f.Box(new Vector3(x, dh * 0.5f + 0.005f, s.z * 0.5f - 0.015f), new Vector3(lw - 0.006f, dh - 0.01f, 0.025f), f.main, 0.25f);
                    if (i % 2 == 1)   // 組の真ん中 (折れる所) に取っ手
                        f.Box(new Vector3(x - lw * 0.5f, 1.0f, s.z * 0.5f + 0.005f), new Vector3(0.015f, 0.18f, 0.02f), FurnitureBuilder.Metal, 0.7f);
                }
            });
            AddResizable("closet_slide", "物入 (引違い戸)", Categories[2], 1.8f, 2.4f, 0.9f, closetWhite, f =>
            {
                Vector3 s = f.size;
                float dh = Mathf.Min(2.0f, s.y - 0.05f);
                f.Box(new Vector3(0, s.y * 0.5f, -0.03f), new Vector3(s.x, s.y, s.z - 0.06f), f.main * 0.97f, 0.1f);
                f.Box(new Vector3(0, (dh + s.y) * 0.5f, s.z * 0.5f - 0.04f), new Vector3(s.x, s.y - dh, 0.02f), f.main, 0.1f);
                // 2 枚の扉を前後にずらして重ねる (引違い)
                float lw = s.x * 0.5f + 0.02f;
                f.Box(new Vector3(-s.x * 0.5f + lw * 0.5f, dh * 0.5f + 0.005f, s.z * 0.5f - 0.04f), new Vector3(lw, dh - 0.01f, 0.025f), f.main, 0.25f);
                f.Box(new Vector3(s.x * 0.5f - lw * 0.5f, dh * 0.5f + 0.005f, s.z * 0.5f - 0.012f), new Vector3(lw, dh - 0.01f, 0.025f), f.main, 0.25f);
                f.Box(new Vector3(-s.x * 0.5f + lw - 0.05f, 1.0f, s.z * 0.5f - 0.025f), new Vector3(0.02f, 0.2f, 0.012f), FurnitureBuilder.Dark, 0.5f);
                f.Box(new Vector3(s.x * 0.5f - lw + 0.05f, 1.0f, s.z * 0.5f + 0.003f), new Vector3(0.02f, 0.2f, 0.012f), FurnitureBuilder.Dark, 0.5f);
            });
            AddResizable("tansu", "クローゼットタンス (引出し)", Categories[2], 0.9f, 1.67f, 0.45f, closetWhite, f =>
            {
                Vector3 s = f.size;
                f.Box(new Vector3(0, s.y * 0.5f, 0), new Vector3(s.x, s.y, s.z), f.main * 0.96f, 0.15f);
                // 引出し: 高さ 25cm ほどの段、横は 90cm ごとに分ける
                int cols = Mathf.Max(1, Mathf.RoundToInt(s.x / 0.9f));
                int rows = Mathf.Max(2, Mathf.RoundToInt((s.y - 0.08f) / 0.26f));
                float cw = s.x / cols, rh = (s.y - 0.08f) / rows;
                for (int c = 0; c < cols; c++)
                for (int r = 0; r < rows; r++)
                {
                    float x = -s.x * 0.5f + cw * (c + 0.5f), y = 0.06f + rh * (r + 0.5f);
                    f.Box(new Vector3(x, y, s.z * 0.5f + 0.005f), new Vector3(cw - 0.012f, rh - 0.012f, 0.012f), f.main, 0.3f);
                    f.Box(new Vector3(x, y + rh * 0.25f, s.z * 0.5f + 0.015f), new Vector3(Mathf.Min(0.25f, cw * 0.4f), 0.015f, 0.012f), FurnitureBuilder.Metal, 0.7f);
                }
            });
            AddResizable("cabinet", "収納キャビネット (扉付き・シューズボックスなど)", Categories[2], 1.2f, 2.0f, 0.4f, closetWhite, f =>
            {
                Vector3 s = f.size;
                f.Box(new Vector3(0, s.y * 0.5f, 0), new Vector3(s.x, s.y, s.z), f.main * 0.96f, 0.15f);
                int n = Mathf.Max(1, Mathf.RoundToInt(s.x / 0.45f));
                float lw = s.x / n;
                for (int i = 0; i < n; i++)
                {
                    float x = -s.x * 0.5f + lw * (i + 0.5f);
                    f.Box(new Vector3(x, s.y * 0.5f + 0.03f, s.z * 0.5f + 0.006f), new Vector3(lw - 0.008f, s.y - 0.07f, 0.012f), f.main, 0.3f);
                    float hx = i % 2 == 0 ? x + lw * 0.5f - 0.05f : x - lw * 0.5f + 0.05f;
                    f.Box(new Vector3(hx, Mathf.Min(1.0f, s.y * 0.5f), s.z * 0.5f + 0.016f), new Vector3(0.015f, 0.15f, 0.012f), FurnitureBuilder.Metal, 0.7f);
                }
            });
            // 設備の箱 (デシカント換気など、全館空調の機械): 何もないただの箱
            AddResizable("equipment_box", "設備 (箱)", Categories[2], 0.8f, 2.4f, 0.8f, new Color(0.9f, 0.9f, 0.89f), f =>
            {
                Vector3 s = f.size;
                f.Box(new Vector3(0, s.y * 0.5f, 0), s, f.main, 0.15f);
            });
            AddResizable("shelf_open", "可動棚 (オープン)", Categories[2], 0.9f, 1.8f, 0.4f, closetWhite, f =>
            {
                Vector3 s = f.size;
                float th = 0.02f;
                f.Box(new Vector3(-s.x * 0.5f + th * 0.5f, s.y * 0.5f, 0), new Vector3(th, s.y, s.z), f.main);
                f.Box(new Vector3(s.x * 0.5f - th * 0.5f, s.y * 0.5f, 0), new Vector3(th, s.y, s.z), f.main);
                f.Box(new Vector3(0, s.y * 0.5f, -s.z * 0.5f + th * 0.5f), new Vector3(s.x, s.y, th), f.main * 0.95f);
                int n = Mathf.Max(2, Mathf.RoundToInt(s.y / 0.35f));
                for (int i = 0; i <= n; i++)
                    f.Box(new Vector3(0, Mathf.Min(s.y - th * 0.5f, th * 0.5f + (s.y - th) * i / n), 0), new Vector3(s.x - th * 2f, th, s.z - th), f.main);
            });

            AddResizable("bookshelf_built", "本棚 (作り付け)", Categories[2], 0.8f, 2.4f, 0.4f, new Color(0.84f, 0.72f, 0.52f), f =>
            {
                Vector3 s = f.size;
                float th = 0.022f;
                f.Box(new Vector3(-s.x * 0.5f + th * 0.5f, s.y * 0.5f, 0), new Vector3(th, s.y, s.z), f.main, 0.25f);
                f.Box(new Vector3(s.x * 0.5f - th * 0.5f, s.y * 0.5f, 0), new Vector3(th, s.y, s.z), f.main, 0.25f);
                f.Box(new Vector3(0, s.y * 0.5f, -s.z * 0.5f + th * 0.5f), new Vector3(s.x, s.y, th), f.main * 0.92f, 0.2f);
                int n = Mathf.Max(2, Mathf.RoundToInt(s.y / 0.33f));
                float pitch = (s.y - th) / n;
                Color[] bookColors =
                {
                    new Color(0.55f, 0.2f, 0.18f), new Color(0.2f, 0.3f, 0.5f), new Color(0.85f, 0.82f, 0.75f),
                    new Color(0.25f, 0.4f, 0.3f), new Color(0.75f, 0.6f, 0.3f), new Color(0.3f, 0.3f, 0.32f),
                };
                for (int i = 0; i <= n; i++)
                {
                    float y = th * 0.5f + pitch * i;
                    f.Box(new Vector3(0, Mathf.Min(y, s.y - th * 0.5f), 0), new Vector3(s.x - th * 2f, th, s.z - th), f.main, 0.25f);
                    if (i == n || i == 0 && s.y > 2f) continue;   // いちばん上と、背の高い本棚のいちばん下の段は空けておく
                    // 本: 段の左から、少しずつ高さと厚みを変えて並べる (段の 7 割くらいまで)
                    float x = -s.x * 0.5f + th + 0.01f, end = -s.x * 0.5f + th + (s.x - th * 2f) * 0.7f;
                    int k = i * 7;
                    while (x < end)
                    {
                        float bw = 0.025f + (k * 37 % 5) * 0.006f;
                        float bh = Mathf.Min(pitch - th - 0.03f, 0.2f + (k * 53 % 7) * 0.012f);
                        float bd = Mathf.Min(s.z - th - 0.04f, 0.2f);
                        f.Box(new Vector3(x + bw * 0.5f, y + th * 0.5f + bh * 0.5f, -s.z * 0.5f + th + bd * 0.5f + 0.02f), new Vector3(bw - 0.002f, bh, bd), bookColors[k % bookColors.Length], 0.2f);
                        x += bw;
                        k++;
                    }
                }
            });

            // ---------------- 水まわり ----------------
            Add("bathtub", "浴槽", Categories[3], 0.8f, 0.55f, 1.4f, white, f =>
            {
                f.Box(new Vector3(0, 0.275f, 0), new Vector3(0.8f, 0.55f, 1.4f), f.main, 0.6f);
                f.Box(new Vector3(0, 0.5f, 0.02f), new Vector3(0.62f, 0.1f, 1.2f), new Color(0.65f, 0.8f, 0.9f), 0.9f);
            });
            // システムバス 1.0 坪 (1616) 用のスクエア型浴槽 (ピュアホワイト)。
            // 奥 (-Z) の壁に沿って置く。カラーコーディネート「エクリュ」のベージュのアクセントパネル、
            // 木目調のカウンター、水栓とシャワーのスライドバーも付ける。
            Add("bathtub_square", "浴槽 (スクエア型・1.0坪 エクリュ)", Categories[3], 1.6f, 2.2f, 0.81f, white, f =>
            {
                Color ecruPanel = new Color(0.89f, 0.83f, 0.71f);
                Color ecruWood = new Color(0.80f, 0.67f, 0.49f);
                Color water = new Color(0.62f, 0.80f, 0.90f);
                // 浴槽の縁 (前のエプロン・奥・左右)。中は四角い湯船
                f.Box(new Vector3(0, 0.275f, 0.365f), new Vector3(1.6f, 0.55f, 0.07f), f.main, 0.6f);
                f.Box(new Vector3(0, 0.275f, -0.34f), new Vector3(1.6f, 0.55f, 0.12f), f.main, 0.6f);
                f.Box(new Vector3(-0.74f, 0.275f, 0.025f), new Vector3(0.12f, 0.55f, 0.61f), f.main, 0.6f);
                f.Box(new Vector3(0.74f, 0.275f, 0.025f), new Vector3(0.12f, 0.55f, 0.61f), f.main, 0.6f);
                f.Box(new Vector3(0, 0.06f, 0.025f), new Vector3(1.36f, 0.12f, 0.61f), f.main, 0.6f);   // 湯船の底
                f.Box(new Vector3(0, 0.42f, 0.025f), new Vector3(1.36f, 0.02f, 0.61f), water, 0.9f);    // お湯
                // エクリュのアクセントパネル (浴槽の奥の壁) と木目調カウンター
                f.Box(new Vector3(0, 1.1f, -0.405f), new Vector3(1.6f, 2.2f, 0.01f), ecruPanel, 0.3f);
                f.Box(new Vector3(0, 0.78f, -0.355f), new Vector3(1.6f, 0.03f, 0.09f), ecruWood, 0.3f);
                // 水栓とシャワー (右端の奥)
                f.Box(new Vector3(0.5f, 0.68f, -0.37f), new Vector3(0.22f, 0.06f, 0.06f), FurnitureBuilder.Metal, 0.8f);
                f.Box(new Vector3(0.72f, 1.3f, -0.385f), new Vector3(0.025f, 0.9f, 0.025f), FurnitureBuilder.Metal, 0.8f);
                f.Box(new Vector3(0.72f, 1.62f, -0.34f), new Vector3(0.09f, 0.03f, 0.09f), FurnitureBuilder.Metal, 0.8f);
            });
            Add("toilet", "トイレ", Categories[3], 0.42f, 0.8f, 0.7f, white, f =>
            {
                f.Box(new Vector3(0, 0.6f, -0.27f), new Vector3(0.42f, 0.4f, 0.16f), f.main, 0.6f);
                f.Cyl(0, 0, 0.05f, 0.38f, 0.4f, f.main, 0.6f);
                f.Box(new Vector3(0, 0.39f, 0.02f), new Vector3(0.36f, 0.03f, 0.45f), f.main, 0.6f);
            });
            // タンクレストイレ (丸みのある白い一体型)
            Add("toilet_tankless", "トイレ (タンクレス)", Categories[3], 0.4f, 0.58f, 0.66f, white, f =>
            {
                f.Box(new Vector3(0, 0.25f, -0.18f), new Vector3(0.38f, 0.5f, 0.3f), f.main, 0.7f);           // 後ろの本体
                f.Box(new Vector3(0, 0.53f, -0.2f), new Vector3(0.34f, 0.06f, 0.26f), f.main, 0.75f);          // 上のふた (操作部)
                f.Cyl(0, 0, 0.06f, 0.38f, 0.36f, f.main, 0.7f);                                               // 便器 (前)
                f.Box(new Vector3(0, 0.18f, -0.03f), new Vector3(0.36f, 0.36f, 0.2f), f.main, 0.7f);
                f.Cyl(0, 0.36f, 0.06f, 0.4f, 0.03f, f.main, 0.75f);                                           // 便座
                f.Box(new Vector3(0, 0.375f, -0.05f), new Vector3(0.38f, 0.03f, 0.2f), f.main, 0.75f);
                f.Cyl(0, 0.39f, 0.05f, 0.39f, 0.04f, new Color(0.97f, 0.97f, 0.97f), 0.8f);                   // ふた
            });
            // トイレの手洗いカウンター: ウォールナットのキャビネットに白い置き型ボウル、紙巻器のニッチ、ボウルの上に縦長の鏡。
            // 幅 (x) は壁に沿う長さ。正面から見て左 (+x) にボウル、真ん中にニッチ
            AddResizable("toilet_counter", "トイレ 手洗いカウンター", Categories[3], 1.5f, 0.8f, 0.3f, new Color(0.27f, 0.19f, 0.14f), f =>
            {
                Vector3 s = f.size;
                Color wood = f.main, whiteC = new Color(0.96f, 0.96f, 0.95f), gap = new Color(0.12f, 0.09f, 0.07f);
                Color chrome = new Color(0.82f, 0.84f, 0.86f);
                float plinth = 0.08f, topT = 0.03f, bodyH = s.y - plinth - topT;
                float x0 = s.x * 0.5f;   // ボウルの側の端 (+x: 正面から見て左)
                float bowlW = Mathf.Min(0.6f, s.x * 0.4f), nicheW = Mathf.Min(0.4f, s.x * 0.28f);
                float nicheX = x0 - bowlW - nicheW * 0.5f;
                // 台輪 (少し奥に引っ込める) と本体
                f.Box(new Vector3(0, plinth * 0.5f, -0.03f), new Vector3(s.x, plinth, s.z - 0.06f), gap);
                f.Box(new Vector3(0, plinth + bodyH * 0.5f, 0), new Vector3(s.x, bodyH, s.z), wood, 0.3f);
                f.Box(new Vector3(0, s.y - topT * 0.5f, 0.005f), new Vector3(s.x, topT, s.z + 0.01f), wood, 0.35f);
                float fz = s.z * 0.5f + 0.002f;
                // 扉・引出しの目地
                f.Box(new Vector3(x0 - bowlW, plinth + bodyH * 0.5f, fz), new Vector3(0.006f, bodyH, 0.004f), gap);
                f.Box(new Vector3(x0 - bowlW - nicheW, plinth + bodyH * 0.5f, fz), new Vector3(0.006f, bodyH, 0.004f), gap);
                f.Box(new Vector3(x0 - bowlW * 0.5f, plinth + bodyH * 0.5f, fz), new Vector3(0.006f, bodyH, 0.004f), gap);
                // 紙巻器のニッチ (白い内側、トイレットペーパー 2 個) と、その下の引出し
                float nicheH = 0.2f, nicheY = s.y - topT - 0.05f - nicheH * 0.5f;
                f.Box(new Vector3(nicheX, nicheY, s.z * 0.5f - 0.1f), new Vector3(nicheW - 0.04f, nicheH, 0.2f), whiteC, 0.3f);
                f.Box(new Vector3(nicheX, nicheY - nicheH * 0.5f - 0.01f, fz), new Vector3(nicheW, 0.006f, 0.004f), gap);
                for (int i = 0; i < 2; i++)
                {
                    float px = nicheX + (i == 0 ? -1f : 1f) * nicheW * 0.22f;
                    var roll = f.Cyl(px, nicheY - 0.06f, s.z * 0.5f - 0.02f, 0.11f, 0.11f, whiteC, 0.1f);
                    roll.localRotation = Quaternion.Euler(0, 0, 90);
                    roll.localPosition = new Vector3(px, nicheY - 0.01f, s.z * 0.5f - 0.07f);
                    f.Box(new Vector3(px, nicheY + 0.065f, s.z * 0.5f), new Vector3(0.13f, 0.01f, 0.06f), chrome, 0.9f);
                }
                // 置き型の手洗いボウルと水栓
                float bx = x0 - bowlW * 0.5f;
                f.Cyl(bx, s.y, 0.0f, Mathf.Min(0.36f, s.z + 0.04f), 0.12f, whiteC, 0.85f);
                f.Cyl(bx, s.y + 0.1f, 0.0f, Mathf.Min(0.3f, s.z - 0.02f), 0.025f, new Color(0.85f, 0.87f, 0.88f), 0.9f);
                f.Box(new Vector3(bx - 0.13f, s.y + 0.14f, -s.z * 0.5f + 0.05f), new Vector3(0.025f, 0.28f, 0.025f), chrome, 0.9f);
                f.Box(new Vector3(bx - 0.09f, s.y + 0.27f, -s.z * 0.5f + 0.05f), new Vector3(0.09f, 0.02f, 0.02f), chrome, 0.9f);
                // ボウルの上の縦長の鏡 (ウォールナットの枠)
                f.Box(new Vector3(bx, s.y + 0.82f, -s.z * 0.5f + 0.012f), new Vector3(0.46f, 0.95f, 0.024f), wood, 0.35f);
                f.Box(new Vector3(bx, s.y + 0.82f, -s.z * 0.5f + 0.026f), new Vector3(0.4f, 0.89f, 0.004f), new Color(0.78f, 0.84f, 0.88f), 0.95f);
                // 小さな額 (ニッチの上の壁)
                f.Box(new Vector3(nicheX - 0.05f, s.y + 0.65f, -s.z * 0.5f + 0.01f), new Vector3(0.3f, 0.36f, 0.02f), new Color(0.12f, 0.12f, 0.12f), 0.3f);
                f.Box(new Vector3(nicheX - 0.05f, s.y + 0.65f, -s.z * 0.5f + 0.021f), new Vector3(0.22f, 0.28f, 0.004f), new Color(0.93f, 0.92f, 0.9f), 0.2f);
            });
            Add("washbasin", "洗面台", Categories[3], 0.75f, 1.8f, 0.55f, white, f =>
            {
                f.Box(new Vector3(0, 0.4f, 0), new Vector3(0.75f, 0.8f, 0.55f), f.main);
                f.Box(new Vector3(0, 0.82f, 0), new Vector3(0.75f, 0.04f, 0.55f), white, 0.6f);
                f.Box(new Vector3(0, 0.82f, 0.04f), new Vector3(0.5f, 0.045f, 0.35f), new Color(0.85f, 0.88f, 0.9f), 0.8f);
                f.Box(new Vector3(0, 1.35f, -0.25f), new Vector3(0.7f, 0.8f, 0.04f), new Color(0.75f, 0.85f, 0.9f), 0.95f); // 鏡
            });
            // ワイドタイプ DS19-W222L: 幅 1200 (左に 300 の収納 + 900 の洗面)。上にウォールナットの吊戸棚、白い扉の三面鏡、下はウォールナットの引出し
            Add("washbasin_w222", "洗面台 ワイド W222L (幅120cm)", Categories[3], 1.2f, 2.3f, 0.55f, new Color(0.27f, 0.19f, 0.14f), f =>
            {
                Color wood = f.main, whiteC = new Color(0.95f, 0.95f, 0.94f), gap = new Color(0.12f, 0.09f, 0.07f);
                Color mirror = new Color(0.78f, 0.84f, 0.88f);
                const float W = 1.2f, D = 0.55f, colW = 0.3f;
                float colX = W * 0.5f - colW * 0.5f;           // 左の 300 の収納 (正面から見て左 = +x)
                float sinkX = -W * 0.5f + 0.45f;               // 900 の洗面
                // 台輪 (白)
                f.Box(new Vector3(0, 0.04f, 0.02f), new Vector3(W, 0.08f, D - 0.04f), whiteC);
                // 下の引出し: 洗面の下は大きな 2 段、左の収納は 2 段
                f.Box(new Vector3(sinkX, 0.08f + 0.33f, 0), new Vector3(0.9f, 0.66f, D), wood, 0.3f);
                f.Box(new Vector3(sinkX, 0.08f + 0.33f, D * 0.5f + 0.002f), new Vector3(0.9f, 0.006f, 0.004f), gap);
                f.Box(new Vector3(sinkX + 0.12f, 0.08f + 0.165f, D * 0.5f + 0.002f), new Vector3(0.006f, 0.33f, 0.004f), gap);
                f.Box(new Vector3(colX, 0.08f + 0.33f, 0), new Vector3(colW, 0.66f, D), wood, 0.3f);
                f.Box(new Vector3(colX, 0.08f + 0.3f, D * 0.5f + 0.002f), new Vector3(colW, 0.006f, 0.004f), gap);
                // 洗面カウンター (白) とボウル・水栓
                f.Box(new Vector3(sinkX, 0.82f, 0), new Vector3(0.9f, 0.16f, D), whiteC, 0.6f);
                f.Box(new Vector3(sinkX, 0.895f, 0.03f), new Vector3(0.62f, 0.012f, 0.38f), new Color(0.88f, 0.9f, 0.92f), 0.85f);
                f.Box(new Vector3(sinkX + 0.05f, 0.95f, -0.2f), new Vector3(0.04f, 0.12f, 0.04f), new Color(0.8f, 0.82f, 0.84f), 0.9f);
                f.Box(new Vector3(sinkX + 0.05f, 1.0f, -0.15f), new Vector3(0.03f, 0.03f, 0.12f), new Color(0.8f, 0.82f, 0.84f), 0.9f);
                // 左の収納の上: 白いカウンター (小物置き)
                f.Box(new Vector3(colX, 0.82f, 0), new Vector3(colW, 0.16f, D), whiteC, 0.5f);
                // ミラーキャビネット (扉 4 枚: 左の 300 は白、洗面の上は鏡 3 枚)
                float mz = -D * 0.5f + 0.08f;
                f.Box(new Vector3(0, 1.4f, mz), new Vector3(W, 0.8f, 0.16f), whiteC, 0.4f);
                f.Box(new Vector3(colX, 1.4f, mz + 0.082f), new Vector3(colW - 0.01f, 0.78f, 0.004f), whiteC, 0.5f);
                for (int i = 0; i < 3; i++)
                    f.Box(new Vector3(sinkX - 0.3f + 0.3f * i, 1.4f, mz + 0.082f), new Vector3(0.295f, 0.78f, 0.004f), mirror, 0.95f);
                f.Box(new Vector3(sinkX, 0.995f, mz + 0.06f), new Vector3(0.9f, 0.01f, 0.06f), whiteC);   // 照明の下端
                // 吊戸棚 (ウォールナット)
                f.Box(new Vector3(0, 1.85f + 0.225f, -D * 0.5f + 0.16f), new Vector3(W, 0.45f, 0.32f), wood, 0.3f);
                f.Box(new Vector3(0, 1.85f + 0.225f, -D * 0.5f + 0.322f), new Vector3(W, 0.006f, 0.004f), gap);
                f.Box(new Vector3(-0.15f, 1.85f + 0.225f, -D * 0.5f + 0.322f), new Vector3(0.006f, 0.45f, 0.004f), gap);
            });
            Add("washer", "洗濯機", Categories[3], 0.6f, 1.0f, 0.6f, white, f =>
            {
                f.Box(new Vector3(0, 0.5f, 0), new Vector3(0.6f, 1.0f, 0.6f), f.main, 0.5f);
                f.Cyl(0, 0.999f, 0.05f, 0.42f, 0.01f, new Color(0.6f, 0.65f, 0.7f), 0.8f);
            });

            // ---------------- その他 ----------------
            Add("piano", "ピアノ", Categories[4], 1.5f, 1.25f, 0.6f, dark, f =>
            {
                f.Box(new Vector3(0, 0.75f, -0.1f), new Vector3(1.5f, 1.0f, 0.4f), f.main, 0.8f);
                f.Box(new Vector3(0, 0.72f, 0.12f), new Vector3(1.4f, 0.05f, 0.25f), white);
                f.Box(new Vector3(-0.7f, 0.35f, 0.15f), new Vector3(0.06f, 0.7f, 0.06f), f.main, 0.8f);
                f.Box(new Vector3(0.7f, 0.35f, 0.15f), new Vector3(0.06f, 0.7f, 0.06f), f.main, 0.8f);
            });
            Add("box", "収納ボックス", Categories[4], 0.4f, 0.4f, 0.4f, new Color(0.85f, 0.8f, 0.7f), f =>
            {
                f.Box(new Vector3(0, 0.2f, 0), new Vector3(0.4f, 0.4f, 0.4f), f.main);
            });
            Add("car", "車", Categories[4], 1.7f, 1.5f, 4.4f, new Color(0.25f, 0.35f, 0.55f), f =>
            {
                f.Box(new Vector3(0, 0.55f, 0), new Vector3(1.7f, 0.65f, 4.4f), f.main, 0.7f);
                f.Box(new Vector3(0, 1.15f, -0.2f), new Vector3(1.5f, 0.6f, 2.2f), new Color(0.3f, 0.35f, 0.4f), 0.9f);
                for (int i = 0; i < 4; i++)
                {
                    float sx = (i & 1) == 0 ? -0.78f : 0.78f, sz = (i & 2) == 0 ? -1.4f : 1.4f;
                    var t = f.Cyl(0, 0, 0, 0.62f, 0.22f, dark);
                    t.localRotation = Quaternion.Euler(0, 0, 90);
                    t.localPosition = new Vector3(sx, 0.31f, sz);
                }
            });
            // 直階段: 奥 (+Z) に向かって上る。高さは標準の階高 (2.9m) に合わせる
            Add("stairs", "階段 (直階段)", Categories[4], 0.88f, HomeProject.DefaultStoryHeight, 2.7f, wood, f =>
            {
                const int steps = 14;
                float w = 0.88f, h = HomeProject.DefaultStoryHeight, d = 2.7f;
                float rise = h / steps, run = d / steps;
                for (int i = 0; i < steps; i++)
                {
                    float top = rise * (i + 1);
                    float z0 = -d * 0.5f + run * i;
                    // 段板 + その下を埋める箱 (下から見ても段に見えるよう、段ごとに 1 段分の厚み)
                    f.Box(new Vector3(0, top - 0.02f, z0 + run * 0.5f), new Vector3(w, 0.04f, run + 0.02f), f.main);
                    f.Box(new Vector3(0, top - rise * 0.5f - 0.02f, z0 + 0.01f), new Vector3(w - 0.02f, rise, 0.02f), white);
                }
                // 側板 (斜め)
                float len = Mathf.Sqrt(h * h + d * d);
                float ang = Mathf.Atan2(h, d) * Mathf.Rad2Deg;
                for (int s = -1; s <= 1; s += 2)
                {
                    var side = f.Box(new Vector3(s * (w * 0.5f + 0.015f), h * 0.5f - 0.1f, 0), new Vector3(0.03f, 0.3f, len), white);
                    side.localRotation = Quaternion.Euler(-ang, 0, 0);
                }
            });
            // ---- 外構 (地面に置く) ----
            Add("conifer", "針葉樹 (1.5m)", Categories[5], 0.9f, 1.5f, 0.9f, new Color(0.18f, 0.34f, 0.2f), f =>
            {
                f.Cyl(0, 0, 0, 0.09f, 0.3f, new Color(0.36f, 0.26f, 0.17f));
                // 下ほど太い葉の塊を重ねて円すい形に見せる
                f.Sphere(new Vector3(0, 0.5f, 0), new Vector3(0.9f, 0.55f, 0.9f), f.main);
                f.Sphere(new Vector3(0, 0.82f, 0), new Vector3(0.7f, 0.5f, 0.7f), f.main * 1.05f);
                f.Sphere(new Vector3(0, 1.1f, 0), new Vector3(0.5f, 0.45f, 0.5f), f.main * 1.1f);
                f.Sphere(new Vector3(0, 1.34f, 0), new Vector3(0.26f, 0.32f, 0.26f), f.main * 1.15f);
            }, outdoor: true);
        }
    }
}
