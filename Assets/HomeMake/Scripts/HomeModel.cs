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
    }

    [Serializable]
    public class Opening
    {
        public int type;
        public float offset;      // 壁の始点から開口部の中心までの距離 (m)
        public float width = 0.8f;
        public float height = 2.0f;
        public float sill;        // 床から開口部下端までの高さ (m)

        public OpeningType Type => (OpeningType)type;

        public Opening Clone() => (Opening)MemberwiseClone();
    }

    [Serializable]
    public class Wall
    {
        public int id;
        public Vector2 a;
        public Vector2 b;
        public float thickness = 0.12f;
        public float height = 2.4f;
        public Color color = new Color(0.95f, 0.94f, 0.91f);
        public int pattern;
        public List<Opening> openings = new List<Opening>();

        public float Length => Vector2.Distance(a, b);
        public Vector2 Dir => Length > 1e-5f ? (b - a) / Length : Vector2.right;
    }

    [Serializable]
    public class Room
    {
        public int id;
        public string name = "部屋";
        public List<Vector2> points = new List<Vector2>();
        public Color color = new Color(0.78f, 0.62f, 0.45f);
        public int pattern = (int)SurfacePattern.Wood;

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
        public string type;
        public Vector2 pos;
        public float rotation;   // Y 軸回転 (度)
        public Color color;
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

    [Serializable]
    public class HomeProject
    {
        public int version = 1;
        public int nextId = 1;
        public List<Wall> walls = new List<Wall>();
        public List<Room> rooms = new List<Room>();
        public List<FurnitureItem> furniture = new List<FurnitureItem>();
        public BackgroundInfo background = new BackgroundInfo();

        public int NewId() => nextId++;

        public Wall FindWall(int id) => walls.Find(w => w.id == id);
        public Room FindRoom(int id) => rooms.Find(r => r.id == id);
        public FurnitureItem FindFurniture(int id) => furniture.Find(f => f.id == id);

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
            if (any) b.Encapsulate(new Vector3(b.center.x, 2.4f, b.center.z));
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
