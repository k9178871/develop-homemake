using System;
using System.Collections.Generic;
using UnityEngine;

namespace HomeMake
{
    // 図面上の座標はすべてメートル単位。Vector2 の x = ワールド X、y = ワールド Z。

    public enum OpeningType
    {
        Door = 0,        // 開き戸
        SlidingDoor = 1, // 引き戸
        Window = 2,      // 腰窓
        TallWindow = 3,  // 掃き出し窓
        FoldingDoor = 4, // 折れ戸
    }

    /// <summary>引き戸の種類 (一条工務店の上吊り引き戸。床にレールはない)</summary>
    public enum SlideStyle
    {
        Inset = 0,        // インセット: 扉が寄る部分の壁を片面だけ薄くし (約 6.5cm)、そのへこみに扉が収まる
        Outset = 1,       // アウトセット: 壁の厚みはそのまま、壁の面に付けた箱型レールから扉を吊って壁に沿って動かす
        SlitSlider = 2,   // スリットスライダー: アウトセットの 2 枚引き分け、スリット (ガラス) 入りの扉
    }

    [Serializable]
    public class Opening
    {
        public int type;
        public float offset;      // 壁の始点から開口部の中心までの距離 (m)
        public float width = 0.8f;
        public float height = 2.0f;
        public float sill;        // 床から開口部下端までの高さ (m)
        public bool flip;         // ドア: 壁の反対側の面に開く / 引き戸: 扉が壁の反対側の面にある
        public int slideStyle;    // 引き戸の種類 (SlideStyle)
        public bool slideToEnd;   // 引き戸: 開けたとき扉が壁の終点側に寄る (false なら始点側)
        public bool hingeEnd;     // ドア: 吊り元 (蝶番) を壁の終点側にする
        public bool glass;       // ドア: 扉を半透明 (くもりガラス) にする

        public OpeningType Type => (OpeningType)type;

        public Opening Clone() => (Opening)MemberwiseClone();
    }

    [Serializable]
    public class Wall
    {
        public int id;
        public int floor;         // 何階か (0 = 1F)
        public Vector2 a;
        public Vector2 b;
        public float thickness = 0.12f;
        public float height = 2.4f;
        public Color color = new Color(0.95f, 0.94f, 0.91f);
        public int pattern;       // 室内側の仕上げ
        public string exterior = "";   // 外側の仕上げ (ExteriorFinishes の id)。空なら家全体の外壁 (HomeProject.exteriorFinish)
        public List<Opening> openings = new List<Opening>();

        public float Length => Vector2.Distance(a, b);
        public Vector2 Dir => Length > 1e-5f ? (b - a) / Length : Vector2.right;
    }

    [Serializable]
    public class Room
    {
        public int id;
        public int floor;
        public string name = "部屋";
        public List<Vector2> points = new List<Vector2>();
        public Color color = new Color(0.78f, 0.62f, 0.45f);
        public int pattern = (int)SurfacePattern.Wood;
        public string finish = "";    // タイル仕上げ (ExteriorFinishes の id、玄関土間など)。空なら color と pattern

        public float Area
        {
            get
            {
                float s = 0f;
                for (int i = 0; i < points.Count; i++)
                {
                    Vector2 p = points[i];
                    Vector2 q = points[(i + 1) % points.Count];
                    s += p.x * q.y - q.x * p.y;
                }
                return Mathf.Abs(s) * 0.5f;
            }
        }

        public Vector2 Centroid
        {
            get
            {
                float a = 0f, cx = 0f, cy = 0f;
                for (int i = 0; i < points.Count; i++)
                {
                    Vector2 p = points[i];
                    Vector2 q = points[(i + 1) % points.Count];
                    float cr = p.x * q.y - q.x * p.y;
                    a += cr;
                    cx += (p.x + q.x) * cr;
                    cy += (p.y + q.y) * cr;
                }
                if (Mathf.Abs(a) < 1e-6f)
                {
                    Vector2 avg = Vector2.zero;
                    foreach (var p in points) avg += p;
                    return points.Count > 0 ? avg / points.Count : Vector2.zero;
                }
                a *= 0.5f;
                return new Vector2(cx / (6f * a), cy / (6f * a));
            }
        }
    }

    [Serializable]
    public class FurnitureItem
    {
        public int id;
        public int floor;
        public string type;
        public Vector2 pos;
        public float rotation;   // Y 軸回転 (度)
        public Color color;
        public Vector3 size;     // 大きさ (幅・高さ・奥行)。0 なら家具の種類の標準の大きさ (大きさを変えられる家具だけ使う)
    }

    [Serializable]
    public class BackgroundInfo
    {
        public bool hasImage;
        public Vector2 origin;      // 画像左下のワールド座標
        public float width = 10f;   // 画像の幅 (m)
        public float opacity = 0.6f;
        public bool visible = true;
    }

    /// <summary>
    /// 屋根 (平らな板を傾けたもの。片流れ屋根。切妻は 2 枚で表せる)。
    /// 下面の高さ = height + (p - origin)・slopeDir × pitch  (m, 地面からの高さ)
    /// </summary>
    [Serializable]
    public class Roof
    {
        public int id;
        public int floor;                 // どの階の上に載るか (この階を 3D で見ているときに表示)
        public string name = "屋根";
        public List<Vector2> points = new List<Vector2>(); // 軒の出を含む外形
        public float height = 5.6f;       // origin での下面の高さ
        public Vector2 origin;
        public Vector2 slopeDir = Vector2.right; // 上る向き (長さ 1)
        public float pitch = 0.15f;       // 勾配 (1.5/10 なら 0.15)
        public float thickness = 0.2f;
        public Color color = new Color(0.27f, 0.29f, 0.32f);
        public int pattern;
        public bool solar;                // 屋根一体型の太陽光パネル (屋根の上面がすべてパネル)

        public float BottomAt(Vector2 p) => height + Vector2.Dot(p - origin, slopeDir.normalized) * pitch;
        public Vector2 Gradient => slopeDir.normalized * pitch;
    }

    /// <summary>地面の区画 (敷地・道路・庭・駐車場など)。地面の高さに平らに描く。後に並ぶものほど上に重なる。</summary>
    [Serializable]
    public class GroundArea
    {
        public int id;
        public string name = "敷地";
        public List<Vector2> points = new List<Vector2>();
        public Color color = new Color(0.74f, 0.67f, 0.55f);
        public int pattern;
        public float height;                 // 0 なら地面に敷くだけ。ポーチや段は上面の高さ (m)
        public string finish = "";           // タイル仕上げ (ExteriorFinishes の id、ポーチなど)。空なら color と pattern

        public float Area => Mathf.Abs(Triangulator.SignedArea(points));
    }

    /// <summary>
    /// カーポート。柱は左右 (幅の両端) に前後 2 本ずつ。屋根は幅の向きに少しアーチになった半透明の板。
    /// rotation は奥行の向き (前→後ろ) を表す: 0° なら奥行が +z。
    /// </summary>
    [Serializable]
    public class Carport
    {
        public int id;
        public string name = "カーポート";
        public Vector2 center;
        public float rotation;
        public float width = 7.2f;
        public float depth = 5.027f;
        public float height = 2.5f;          // 有効高 (地面から梁の下まで)
        public float rise = 0.18f;           // 屋根のアーチの高さ
        public Color frameColor = new Color(0.76f, 0.77f, 0.78f);           // サンシルバー
        public Color roofColor = new Color(0.42f, 0.55f, 0.68f, 0.45f);     // ブルースモーク
    }

    /// <summary>塀 (下がブロック、上が目隠しフェンス)。points は折れ線 (閉じない)。</summary>
    [Serializable]
    public class Fence
    {
        public int id;
        public string name = "塀";
        public List<Vector2> points = new List<Vector2>();
        public float blockHeight = 1.0f;     // ブロック積みの高さ (m)
        public float fenceHeight = 1.0f;     // その上の目隠しフェンスの高さ (m)。0 ならブロックだけ
        public float blockThickness = 0.12f;
        public Color blockColor = new Color(0.72f, 0.71f, 0.68f);
        public int blockPattern = 6;         // SurfacePattern.Brick (目地を見せる)
        public Color fenceColor = new Color(0.33f, 0.27f, 0.22f);

        public float Length
        {
            get { float l = 0f; for (int i = 1; i < points.Count; i++) l += Vector2.Distance(points[i - 1], points[i]); return l; }
        }
    }

    /// <summary>階 (1F, 2F …)。elevation はその階の床の高さ (m)。</summary>
    [Serializable]
    public class Level
    {
        public string name = "1F";
        public float elevation;
    }

    [Serializable]
    public class HomeProject
    {
        public const float DefaultStoryHeight = 2.9f; // 階高 (天井高 2.4m + 床・天井のふところ)
        public const float SlabThickness = 0.25f;     // 2 階以上の床の厚み (見た目用)

        public int version = 2;
        public int nextId = 1;
        public List<Level> levels = new List<Level>();
        public List<Wall> walls = new List<Wall>();
        public List<Room> rooms = new List<Room>();
        public List<FurnitureItem> furniture = new List<FurnitureItem>();
        public List<Roof> roofs = new List<Roof>();
        public List<GroundArea> ground = new List<GroundArea>();
        public List<Fence> fences = new List<Fence>();
        public List<Carport> carports = new List<Carport>();
        public BackgroundInfo background = new BackgroundInfo();
        public string exteriorFinish = ExteriorFinishes.DefaultId;   // 家全体の外壁

        public int NewId() => nextId++;

        /// <summary>古いデータ (階の情報なし) を読み込んだときにも 1F があるようにする。</summary>
        public void EnsureLevels()
        {
            if (levels == null) levels = new List<Level>();
            if (levels.Count == 0) levels.Add(new Level { name = "1F", elevation = 0f });
            int max = levels.Count - 1;
            foreach (var w in walls) w.floor = Mathf.Clamp(w.floor, 0, max);
            foreach (var r in rooms) r.floor = Mathf.Clamp(r.floor, 0, max);
            foreach (var f in furniture) f.floor = Mathf.Clamp(f.floor, 0, max);
            if (roofs == null) roofs = new List<Roof>();
            foreach (var r in roofs) r.floor = Mathf.Clamp(r.floor, 0, max);
            if (ground == null) ground = new List<GroundArea>();
            if (fences == null) fences = new List<Fence>();
            if (carports == null) carports = new List<Carport>();
            if (ExteriorFinishes.Get(exteriorFinish) == null) exteriorFinish = ExteriorFinishes.DefaultId;
            foreach (var w in walls) if (w.exterior == null) w.exterior = "";
        }

        public float Elevation(int floor)
        {
            if (levels == null || levels.Count == 0) return 0f;
            return levels[Mathf.Clamp(floor, 0, levels.Count - 1)].elevation;
        }

        public Wall FindWall(int id) => walls.Find(w => w.id == id);
        public Room FindRoom(int id) => rooms.Find(r => r.id == id);
        public FurnitureItem FindFurniture(int id) => furniture.Find(f => f.id == id);
        public Roof FindRoof(int id) => roofs?.Find(r => r.id == id);
        public GroundArea FindGround(int id) => ground?.Find(g => g.id == id);
        public Fence FindFence(int id) => fences?.Find(f => f.id == id);
        public Carport FindCarport(int id) => carports?.Find(c => c.id == id);

        public bool TryGetBounds(out Bounds bounds)
        {
            bool any = false;
            var b = new Bounds();
            void Add(Vector2 p)
            {
                var v = new Vector3(p.x, 0f, p.y);
                if (!any) { b = new Bounds(v, Vector3.zero); any = true; }
                else b.Encapsulate(v);
            }
            foreach (var w in walls) { Add(w.a); Add(w.b); }
            foreach (var r in rooms) foreach (var p in r.points) Add(p);
            foreach (var f in furniture) Add(f.pos);
            if (ground != null) foreach (var g in ground) foreach (var p in g.points) Add(p);
            if (fences != null) foreach (var fc in fences) foreach (var p in fc.points) Add(p);
            if (any) b.Encapsulate(new Vector3(b.center.x, Elevation(int.MaxValue) + 2.4f, b.center.z));
            bounds = b;
            return any;
        }
    }

    // プロジェクトをファイルへ書き出すときの入れ物 (下絵画像も含む)
    [Serializable]
    public class ProjectFile
    {
        public string app = "HomeMake";
        public HomeProject project;
        public string backgroundImageBase64;
    }
}
