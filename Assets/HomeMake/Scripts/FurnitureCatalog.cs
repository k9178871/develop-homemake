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

        /// <summary>家具の GameObject を作る。</summary>
        public static GameObject Create(FurnitureDef def, Color color, Transform parent)
        {
            var go = new GameObject(def.name);
            go.transform.SetParent(parent, false);
            var fb = new FurnitureBuilder { root = go.transform, main = color, size = def.size };
            def.build(fb);
            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, def.size.y * 0.5f, 0f);
            box.size = new Vector3(def.size.x, Mathf.Max(def.size.y, 0.05f), def.size.z);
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
            Add("washbasin", "洗面台", Categories[3], 0.75f, 1.8f, 0.55f, white, f =>
            {
                f.Box(new Vector3(0, 0.4f, 0), new Vector3(0.75f, 0.8f, 0.55f), f.main);
                f.Box(new Vector3(0, 0.82f, 0), new Vector3(0.75f, 0.04f, 0.55f), white, 0.6f);
                f.Box(new Vector3(0, 0.82f, 0.04f), new Vector3(0.5f, 0.045f, 0.35f), new Color(0.85f, 0.88f, 0.9f), 0.8f);
                f.Box(new Vector3(0, 1.35f, -0.25f), new Vector3(0.7f, 0.8f, 0.04f), new Color(0.75f, 0.85f, 0.9f), 0.95f); // 鏡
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
