using System.Collections.Generic;
using UnityEngine;

namespace HomeMake
{
    // レイキャストで「何に当たったか」を判別するための目印
    public class WallRef : MonoBehaviour { public int wallId; }
    public class OpeningRef : MonoBehaviour { public int wallId; public int index; }
    public class RoomRef : MonoBehaviour { public int roomId; }
    public class FurnitureRef : MonoBehaviour { public int furnitureId; }
    public class RoofRef : MonoBehaviour { public int roofId; }
    public class GroundRef : MonoBehaviour { public int groundId; }
    public class FenceRef : MonoBehaviour { public int fenceId; }
    public class CarportRef : MonoBehaviour { public int carportId; }

    /// <summary>
    /// HomeProject (図面データ) から 3D の GameObject を組み立てる。
    /// データが変わるたびに作り直す単純な方式。
    /// </summary>
    public class HomeBuilder : MonoBehaviour
    {
        public const float FloorTop = 0.02f;
        static readonly Color FoundationColor = new Color(0.62f, 0.62f, 0.6f);

        /// <summary>家具を置く高さ。屋外の物 (木など) は地面、それ以外はその階の床の上。</summary>
        public static float FurnitureBaseY(HomeProject p, FurnitureItem f)
        {
            var def = FurnitureCatalog.Get(f.type);
            if (def != null && def.outdoor) return 0f;
            return (p != null ? p.Elevation(f.floor) : 0f) + FloorTop;
        }

        Transform wallsRoot, roomsRoot, furnitureRoot, roofsRoot, groundRoot;

        /// <summary>屋根を表示するか (「屋根」を選んでいるとき。壁を低くしているときは出さない)</summary>
        public bool showRoofs;

        bool RoofVisible(Roof r) => showRoofs && wallCutHeight <= 0f && r.floor <= activeFloor && r.points.Count >= 3;
        GameObject background;
        Texture2D backgroundTex;

        /// <summary>壁を低く切って表示する (室内を見やすくする) 場合の高さ。0 以下なら切らない。</summary>
        public float wallCutHeight = 0f;

        public readonly Dictionary<int, GameObject> furnitureObjects = new Dictionary<int, GameObject>();

        /// <summary>今見ている階。平面図ではこの階だけ、3D ではこの階とその下の階を表示する。</summary>
        public int activeFloor;

        HomeProject current;

        public bool IsFloorVisible(int floor) => isPlanView ? floor == activeFloor : floor <= activeFloor;

        float Elev(int floor) => current != null ? current.Elevation(floor) : 0f;

        void EnsureRoots()
        {
            if (wallsRoot == null) wallsRoot = new GameObject("Walls").transform;
            if (roomsRoot == null) roomsRoot = new GameObject("Rooms").transform;
            if (furnitureRoot == null) furnitureRoot = new GameObject("Furniture").transform;
            if (roofsRoot == null) roofsRoot = new GameObject("Roofs").transform;
            if (groundRoot == null) groundRoot = new GameObject("Ground").transform;
            roofsRoot.SetParent(transform, false);
            groundRoot.SetParent(transform, false);
            wallsRoot.SetParent(transform, false);
            roomsRoot.SetParent(transform, false);
            furnitureRoot.SetParent(transform, false);
        }

        static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                var c = t.GetChild(i).gameObject;
                c.SetActive(false);
                Destroy(c);
            }
        }

        public void Rebuild(HomeProject p)
        {
            EnsureRoots();
            Clear(wallsRoot);
            Clear(roomsRoot);
            Clear(furnitureRoot);
            Clear(roofsRoot);
            Clear(groundRoot);
            furnitureObjects.Clear();
            current = p;

            if (p.ground != null)
                for (int i = 0; i < p.ground.Count; i++) BuildGround(p.ground[i], i);
            // 塀は地面にあるので、平面図では 1F と屋根の表示のときだけ出す (2F の平面図では邪魔になる)
            if (!isPlanView || activeFloor == 0 || showRoofs)
            {
                if (p.fences != null) foreach (var f in p.fences) BuildFence(f);
                if (p.carports != null) foreach (var c in p.carports) BuildCarport(c);
            }

            foreach (var r in p.rooms) if (IsFloorVisible(r.floor)) BuildRoom(r);
            foreach (var w in p.walls) if (IsFloorVisible(w.floor)) BuildWall(w);
            if (p.roofs != null) foreach (var rf in p.roofs) if (RoofVisible(rf)) BuildRoof(rf);
            foreach (var f in p.furniture) if (IsFloorVisible(f.floor)) BuildFurniture(f);
            UpdateBackground(p.background);
        }

        // ---------------- 床 ----------------

        void BuildRoom(Room r)
        {
            if (r.points.Count < 3) return;
            var mb = new MeshBuilder();
            // 2 階以上は下から見ても床に見えるよう厚みを付ける
            // 1F は床下 (地面との間) を埋める
            float thick = r.floor > 0 ? HomeProject.SlabThickness : Elev(0) + FloorTop + 0.01f;
            if (!mb.AddFloor(r.points, FloorTop, thick)) return;
            var go = new GameObject("Room_" + r.id);
            go.transform.SetParent(roomsRoot, false);
            go.transform.localPosition = new Vector3(0f, Elev(r.floor), 0f);
            var mesh = mb.ToMesh("Room_" + r.id);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var pat = (SurfacePattern)r.pattern;
            mr.sharedMaterial = MaterialLibrary.Lit(r.color, pat, pat == SurfacePattern.Wood || pat == SurfacePattern.Stone ? 0.35f : 0.1f);
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            go.AddComponent<RoomRef>().roomId = r.id;
        }

        // ---------------- 壁・建具 ----------------

        public static Quaternion WallRotation(Wall w)
        {
            Vector2 d = w.Dir;
            return Quaternion.Euler(0f, -Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, 0f);
        }

        void BuildWall(Wall w)
        {
            float len = w.Length;
            if (len < 0.01f) return;
            float H = w.height;
            if (w.floor < activeFloor && current != null && w.floor + 1 < current.levels.Count)
            {
                // 上の階も表示しているときは、上の階の床の下まで壁を伸ばして隙間をなくす
                float gap = Elev(w.floor + 1) - Elev(w.floor) + FloorTop - HomeProject.SlabThickness;
                H = Mathf.Max(H, gap);
            }
            if (wallCutHeight > 0f && w.floor == activeFloor) H = Mathf.Min(H, wallCutHeight);
            float t = w.thickness;
            float ext = t * 0.5f; // 角がつながるように両端を壁厚の半分だけ延ばす

            var go = new GameObject("Wall_" + w.id);
            go.transform.SetParent(wallsRoot, false);
            go.transform.localPosition = new Vector3(w.a.x, Elev(w.floor), w.a.y);
            go.transform.localRotation = WallRotation(w);
            go.AddComponent<WallRef>().wallId = w.id;

            // 開口部の区間を整理
            var ops = new List<(float s, float e, Opening o, int idx)>();
            for (int i = 0; i < w.openings.Count; i++)
            {
                var o = w.openings[i];
                float s = Mathf.Clamp(o.offset - o.width * 0.5f, 0f, len);
                float e = Mathf.Clamp(o.offset + o.width * 0.5f, 0f, len);
                if (e - s > 0.01f) ops.Add((s, e, o, i));
            }
            ops.Sort((x, y) => x.s.CompareTo(y.s));

            var mb = new MeshBuilder();
            float cursor = -ext;
            foreach (var op in ops)
            {
                float s = Mathf.Max(op.s, cursor);
                if (s - cursor > 0.001f) Segment(mb, cursor, s, 0f, H, t);
                float e = Mathf.Max(op.e, s);
                float sill = Mathf.Clamp(op.o.sill, 0f, w.height);
                float top = Mathf.Clamp(op.o.sill + op.o.height, sill, w.height);
                if (sill > 0.001f) Segment(mb, s, e, 0f, Mathf.Min(sill, H), t);
                if (H - top > 0.001f) Segment(mb, s, e, top, H, t);
                BuildOpening(go.transform, w, op.o, op.idx, s, e, sill, Mathf.Min(top, H));
                cursor = Mathf.Max(cursor, e);
            }
            if (len + ext - cursor > 0.001f) Segment(mb, cursor, len + ext, 0f, H, t);

            // 屋根の下にある (天井まである) 壁は、屋根の下面まで伸ばして隙間をなくす
            var roof = RoofAbove(w);
            if (roof != null && Mathf.Approximately(H, w.height))
            {
                float elev = Elev(w.floor);
                Vector2 d = w.Dir;
                float top0 = roof.BottomAt(w.a + d * -ext) - elev;
                float top1 = roof.BottomAt(w.a + d * (len + ext)) - elev;
                mb.AddSlopedWallTop(-ext, len + ext, H, top0, top1, t);
            }

            // 1F が地面より高いときは、外壁 (厚い壁) の下に基礎 (コンクリート) を見せる
            float baseH = w.floor == 0 ? Elev(0) : 0f;
            if (baseH > 0.001f && t >= 0.14f)
            {
                var fb = new MeshBuilder();
                Segment(fb, -ext - 0.01f, len + ext + 0.01f, -baseH, 0f, t + 0.02f);
                AddPart(go.transform, "Foundation", fb, MaterialLibrary.Lit(FoundationColor, SurfacePattern.Plain, 0.05f));
            }

            var mesh = mb.ToMesh("Wall_" + w.id);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = MaterialLibrary.Lit(w.color, (SurfacePattern)w.pattern, 0.1f);
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        /// <summary>この壁の真上にある (表示中の) 屋根。低い壁 (手すりなど) は対象外。</summary>
        Roof RoofAbove(Wall w)
        {
            if (current?.roofs == null || w.height < 2.0f) return null;
            Vector2 mid = (w.a + w.b) * 0.5f;
            foreach (var r in current.roofs)
                if (r.floor == w.floor && RoofVisible(r) && Triangulator.Contains(r.points, mid)) return r;
            return null;
        }

        // ---------------- 地面 (敷地・道路・庭) ----------------

        void BuildGround(GroundArea g, int order)
        {
            if (g.points.Count < 3) return;
            // 後の区画ほど少し上に置いて重なりのちらつきを防ぐ。床 (FloorTop) より上には出さない
            float top = Mathf.Min(0.001f * (order + 1), FloorTop - 0.005f);
            float thick = 0f;
            if (g.height > 0.001f) { top = g.height; thick = g.height + 0.01f; }   // ポーチ・段など、高さのある区画は地面まで埋める
            var mb = new MeshBuilder();
            if (!mb.AddFloor(g.points, top, thick)) return;
            var go = new GameObject("Ground_" + g.id);
            go.transform.SetParent(groundRoot, false);
            var mesh = mb.ToMesh("Ground_" + g.id);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = MaterialLibrary.Lit(g.color, (SurfacePattern)g.pattern, 0.05f);
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            go.AddComponent<GroundRef>().groundId = g.id;
        }

        // ---------------- 塀 (ブロック + 目隠しフェンス) ----------------

        const float PostSize = 0.06f, PostSpan = 2.0f, BoardH = 0.1f, BoardGap = 0.02f, BoardT = 0.018f;

        void BuildFence(Fence f)
        {
            if (f.points.Count < 2) return;
            var root = new GameObject("Fence_" + f.id);
            root.transform.SetParent(groundRoot, false);
            root.AddComponent<FenceRef>().fenceId = f.id;
            float t = Mathf.Max(0.05f, f.blockThickness);
            float bh = Mathf.Max(0f, f.blockHeight), fh = Mathf.Max(0f, f.fenceHeight);
            // 壁を低くしているときは塀も低くする (中が見えるように)
            if (wallCutHeight > 0f) { bh = Mathf.Min(bh, wallCutHeight * 0.5f); fh = 0f; }
            var blockMat = MaterialLibrary.Lit(f.blockColor, (SurfacePattern)f.blockPattern, 0.05f);
            var fenceMat = MaterialLibrary.Lit(f.fenceColor, SurfacePattern.Plain, 0.2f);

            for (int i = 1; i < f.points.Count; i++)
            {
                Vector2 a = f.points[i - 1], b = f.points[i];
                Vector2 d = b - a;
                float len = d.magnitude;
                if (len < 1e-3f) continue;
                // 角では隣の区間と重ねてすき間をなくす
                float e0 = i > 1 ? t * 0.5f : 0f, e1 = i < f.points.Count - 1 ? t * 0.5f : 0f;
                var seg = new GameObject("Seg" + i);
                seg.transform.SetParent(root.transform, false);
                seg.transform.localPosition = new Vector3(a.x, 0f, a.y);
                seg.transform.localRotation = Quaternion.LookRotation(new Vector3(d.x, 0f, d.y));   // ローカル +z が塀の向き

                if (bh > 0f)
                {
                    var mb = new MeshBuilder();
                    mb.AddBox(new Vector3(0f, bh * 0.5f, (len + e1 - e0) * 0.5f), new Vector3(t, bh, len + e0 + e1), true);
                    AddPart(seg.transform, "Block", mb, blockMat);
                }
                if (fh > 0f)
                {
                    var mb = new MeshBuilder();
                    // 柱 (2m おき程度)
                    int posts = Mathf.Max(1, Mathf.CeilToInt(len / PostSpan));
                    for (int k = 0; k <= posts; k++)
                    {
                        if (k == 0 && i > 1) continue;   // 角の柱は前の区間が立てている
                        float z = len * k / posts;
                        mb.AddBox(new Vector3(0f, bh + fh * 0.5f, z), new Vector3(PostSize, fh, PostSize));
                    }
                    // 横板 (上から詰めて並べる。すき間は 2cm)
                    int boards = Mathf.Max(1, Mathf.FloorToInt((fh + BoardGap) / (BoardH + BoardGap)));
                    for (int k = 0; k < boards; k++)
                    {
                        float top = bh + fh - k * (BoardH + BoardGap);
                        mb.AddBox(new Vector3(0f, top - BoardH * 0.5f, (len + e1 - e0) * 0.5f), new Vector3(BoardT, BoardH, len + e0 + e1));
                    }
                    AddPart(seg.transform, "Fence", mb, fenceMat);
                }
            }
        }

        // ---------------- カーポート ----------------

        const int CarportArcSegments = 16;
        static readonly Dictionary<Color, Material> tintedGlass = new Dictionary<Color, Material>();
        static readonly Color FrostedGlassColor = new Color(0.88f, 0.9f, 0.92f, 0.5f);   // 浴室ドアなどのくもりガラス

        void BuildCarport(Carport c)
        {
            float W = Mathf.Max(1f, c.width), D = Mathf.Max(1f, c.depth), H = Mathf.Max(1.5f, c.height);
            var root = new GameObject("Carport_" + c.id);
            root.transform.SetParent(groundRoot, false);
            root.transform.localPosition = new Vector3(c.center.x, 0f, c.center.y);
            root.transform.localRotation = Quaternion.Euler(0f, c.rotation, 0f);   // ローカル x = 幅, z = 奥行
            root.AddComponent<CarportRef>().carportId = c.id;

            const float post = 0.1f, beamW = 0.08f, beamH = 0.16f, edgeH = 0.08f;
            float px = W * 0.5f - 0.3f;              // 柱は両端から少し内側
            float pz = D * 0.5f - 0.45f;
            float beamTop = H + beamH;
            // 屋根の高さ: 幅の中央で rise だけ高いアーチ (両端は梁の上)
            float Y(float x) { float r = x / (W * 0.5f); return beamTop + c.rise * (1f - r * r); }

            var frame = new MeshBuilder();
            foreach (float sx in new[] { -px, px })
            {
                foreach (float sz in new[] { -pz, pz })
                    frame.AddBox(new Vector3(sx, H * 0.5f, sz), new Vector3(post, H, post));
                frame.AddBox(new Vector3(sx, H + beamH * 0.5f, 0f), new Vector3(beamW, beamH, D));   // 桁 (前後に通る梁)
            }
            // 前枠・後枠 (アーチに沿った帯) と、屋根を受ける垂木 (約 0.9m おき)
            int rafters = Mathf.Max(2, Mathf.RoundToInt(D / 0.9f));
            for (int k = 0; k <= rafters; k++)
            {
                float z = -D * 0.5f + D * k / rafters;
                bool edge = k == 0 || k == rafters;
                float h = edge ? edgeH : 0.04f, t = edge ? 0.05f : 0.03f;
                for (int i = 0; i < CarportArcSegments; i++)
                {
                    float x0 = -W * 0.5f + W * i / CarportArcSegments, x1 = -W * 0.5f + W * (i + 1) / CarportArcSegments;
                    float y0 = Y(x0), y1 = Y(x1);
                    foreach (float side in new[] { -t * 0.5f, t * 0.5f })
                        frame.AddQuad(new Vector3(x0, y0 - h, z + side), new Vector3(x1, y1 - h, z + side),
                                      new Vector3(x1, y1, z + side), new Vector3(x0, y0, z + side), new Vector3(0f, 0f, Mathf.Sign(side)));
                    frame.AddQuad(new Vector3(x0, y0 - h, z - t * 0.5f), new Vector3(x1, y1 - h, z - t * 0.5f),
                                  new Vector3(x1, y1 - h, z + t * 0.5f), new Vector3(x0, y0 - h, z + t * 0.5f), Vector3.down);
                }
            }
            AddPart(root.transform, "Frame", frame, MaterialLibrary.Lit(c.frameColor, SurfacePattern.Plain, 0.45f));

            // 屋根板 (ポリカーボネート): 表裏の両面を張る
            var roof = new MeshBuilder();
            for (int i = 0; i < CarportArcSegments; i++)
            {
                float x0 = -W * 0.5f + W * i / CarportArcSegments, x1 = -W * 0.5f + W * (i + 1) / CarportArcSegments;
                Vector3 a = new Vector3(x0, Y(x0), -D * 0.5f), b = new Vector3(x1, Y(x1), -D * 0.5f);
                Vector3 cc = new Vector3(x1, Y(x1), D * 0.5f), d = new Vector3(x0, Y(x0), D * 0.5f);
                Vector3 up = Vector3.Cross(new Vector3(0f, 0f, 1f), b - a).normalized;   // アーチの外向き
                if (up.y < 0f) up = -up;
                roof.AddQuad(a, b, cc, d, up);
                roof.AddQuad(a, b, cc, d, -up);
            }
            // Play を止めると素材は破棄される (static の辞書には残る) ので、破棄済みなら作り直す
            if (!tintedGlass.TryGetValue(c.roofColor, out var roofMat) || roofMat == null)
                tintedGlass[c.roofColor] = roofMat = new Material(MaterialLibrary.Glass) { color = c.roofColor };
            AddPart(root.transform, "Roof", roof, roofMat);
        }

        static void AddPart(Transform parent, string name, MeshBuilder mb, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mesh = mb.ToMesh(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        // ---------------- 屋根 ----------------

        void BuildRoof(Roof r)
        {
            var mb = new MeshBuilder();
            if (!mb.AddSlopedSlab(r.points, r.origin, r.height, r.Gradient, r.thickness)) return;
            var go = new GameObject("Roof_" + r.id);
            go.transform.SetParent(roofsRoot, false);
            var mesh = mb.ToMesh("Roof_" + r.id);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = MaterialLibrary.Lit(r.color, (SurfacePattern)r.pattern, 0.25f);
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            go.AddComponent<RoofRef>().roofId = r.id;
        }

        static void Segment(MeshBuilder mb, float x0, float x1, float y0, float y1, float t)
        {
            if (x1 - x0 < 0.001f || y1 - y0 < 0.001f) return;
            mb.AddBox(new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, 0f), new Vector3(x1 - x0, y1 - y0, t));
        }

        void BuildOpening(Transform wall, Wall w, Opening o, int index, float s, float e, float sill, float top)
        {
            if (top - sill < 0.05f) return;
            var go = new GameObject("Opening_" + index);
            go.transform.SetParent(wall, false);
            var orf = go.AddComponent<OpeningRef>();
            orf.wallId = w.id;
            orf.index = index;
            float width = e - s, height = top - sill, cx = (s + e) * 0.5f, cy = (sill + top) * 0.5f;
            float t = w.thickness;

            var frameColor = new Color(0.35f, 0.33f, 0.31f);
            var doorColor = new Color(0.62f, 0.47f, 0.33f);
            var mbFrame = new MeshBuilder();
            float f = 0.03f;

            switch (o.Type)
            {
                case OpeningType.Door:
                {
                    // 枠 + 少し開いた扉
                    mbFrame.AddBox(new Vector3(s + f * 0.5f, cy, 0), new Vector3(f, height, t + 0.01f));
                    mbFrame.AddBox(new Vector3(e - f * 0.5f, cy, 0), new Vector3(f, height, t + 0.01f));
                    mbFrame.AddBox(new Vector3(cx, top - f * 0.5f, 0), new Vector3(width, f, t + 0.01f));
                    float leaf = width - f * 2f;
                    float side = o.flip ? -1f : 1f;   // 開く面 (+z 側 / -z 側)
                    float hx = o.hingeEnd ? -1f : 1f; // 吊り元 (蝶番): 始点側 / 終点側
                    float lh = height - f;
                    var panel = new GameObject("Leaf");
                    panel.transform.SetParent(go.transform, false);
                    panel.transform.localPosition = new Vector3(o.hingeEnd ? e - f : s + f, sill, side * t * 0.5f);
                    panel.transform.localRotation = Quaternion.Euler(0, -25f * side * hx, 0);
                    var mbLeaf = new MeshBuilder();
                    if (o.glass)
                    {
                        // アルミの框 + くもりガラス
                        float fw = 0.05f;
                        mbLeaf.AddBox(new Vector3(hx * (fw * 0.5f), lh * 0.5f, side * 0.02f), new Vector3(fw, lh, 0.035f));
                        mbLeaf.AddBox(new Vector3(hx * (leaf - fw * 0.5f), lh * 0.5f, side * 0.02f), new Vector3(fw, lh, 0.035f));
                        mbLeaf.AddBox(new Vector3(hx * (leaf * 0.5f), fw * 0.5f, side * 0.02f), new Vector3(leaf, fw, 0.035f));
                        mbLeaf.AddBox(new Vector3(hx * (leaf * 0.5f), lh - fw * 0.5f, side * 0.02f), new Vector3(leaf, fw, 0.035f));
                        mbLeaf.AddBox(new Vector3(hx * (leaf - 0.08f), 1.0f, side * 0.06f), new Vector3(0.12f, 0.02f, 0.03f)); // 取っ手
                        AddMesh(panel, mbLeaf, MaterialLibrary.Lit(new Color(0.85f, 0.86f, 0.87f), SurfacePattern.Plain, 0.6f));
                        var pane = new GameObject("Glass");
                        pane.transform.SetParent(panel.transform, false);
                        var mbPane = new MeshBuilder();
                        mbPane.AddBox(new Vector3(hx * (leaf * 0.5f), lh * 0.5f, side * 0.02f), new Vector3(leaf - fw * 2f, lh - fw * 2f, 0.01f));
                        if (!tintedGlass.TryGetValue(FrostedGlassColor, out var paneMat) || paneMat == null)
                            tintedGlass[FrostedGlassColor] = paneMat = new Material(MaterialLibrary.Glass) { color = FrostedGlassColor };
                        AddMesh(pane, mbPane, paneMat, false);
                    }
                    else
                    {
                        mbLeaf.AddBox(new Vector3(hx * (leaf * 0.5f), lh * 0.5f, side * 0.02f), new Vector3(leaf, lh, 0.035f));
                        mbLeaf.AddBox(new Vector3(hx * (leaf - 0.08f), 1.0f, side * 0.06f), new Vector3(0.12f, 0.02f, 0.03f)); // 取っ手
                        AddMesh(panel, mbLeaf, MaterialLibrary.Lit(doorColor, SurfacePattern.Panel, 0.3f));
                    }
                    break;
                }
                case OpeningType.SlidingDoor:
                {
                    mbFrame.AddBox(new Vector3(cx, top - f * 0.5f, 0), new Vector3(width, f, t + 0.01f));
                    mbFrame.AddBox(new Vector3(cx, sill + 0.005f, 0), new Vector3(width, 0.01f, t + 0.01f));
                    float half = width * 0.5f + 0.02f;
                    var mbLeaf = new MeshBuilder();
                    mbLeaf.AddBox(new Vector3(s + half * 0.5f, cy, -0.02f), new Vector3(half, height - f, 0.03f));
                    mbLeaf.AddBox(new Vector3(e - half * 0.5f, cy, 0.02f), new Vector3(half, height - f, 0.03f));
                    var leaf = new GameObject("Leaf");
                    leaf.transform.SetParent(go.transform, false);
                    AddMesh(leaf, mbLeaf, MaterialLibrary.Lit(doorColor * 1.15f, SurfacePattern.Panel, 0.3f));
                    break;
                }
                default:
                {
                    // 窓: 枠 + 中桟 + ガラス
                    mbFrame.AddBox(new Vector3(s + f * 0.5f, cy, 0), new Vector3(f, height, t + 0.01f));
                    mbFrame.AddBox(new Vector3(e - f * 0.5f, cy, 0), new Vector3(f, height, t + 0.01f));
                    mbFrame.AddBox(new Vector3(cx, top - f * 0.5f, 0), new Vector3(width, f, t + 0.01f));
                    mbFrame.AddBox(new Vector3(cx, sill + f * 0.5f, 0), new Vector3(width, f, t + 0.01f));
                    mbFrame.AddBox(new Vector3(cx, cy, 0), new Vector3(0.025f, height, 0.04f));
                    var glass = new GameObject("Glass");
                    glass.transform.SetParent(go.transform, false);
                    var mbGlass = new MeshBuilder();
                    mbGlass.AddBox(new Vector3(cx, cy, 0), new Vector3(width - f, height - f, 0.008f));
                    AddMesh(glass, mbGlass, MaterialLibrary.Glass, false);
                    break;
                }
            }
            AddMesh(go, mbFrame, MaterialLibrary.Lit(frameColor, SurfacePattern.Plain, 0.4f));

            // 選択用の当たり判定
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(cx, cy, 0);
            col.size = new Vector3(width, height, t + 0.04f);
        }

        static void AddMesh(GameObject go, MeshBuilder mb, Material m, bool shadows = true)
        {
            if (mb.VertexCount == 0) return;
            go.AddComponent<MeshFilter>().sharedMesh = mb.ToMesh(go.name);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            if (!shadows) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ---------------- 家具 ----------------

        public GameObject BuildFurniture(FurnitureItem f)
        {
            var def = FurnitureCatalog.Get(f.type);
            if (def == null) return null;
            EnsureRoots();
            var go = FurnitureCatalog.Create(def, f.color, furnitureRoot);
            go.name = "Furniture_" + f.id + "_" + def.id;
            go.transform.localPosition = new Vector3(f.pos.x, FurnitureBaseY(current, f), f.pos.y);
            go.transform.localRotation = Quaternion.Euler(0f, f.rotation, 0f);
            go.AddComponent<FurnitureRef>().furnitureId = f.id;
            furnitureObjects[f.id] = go;
            return go;
        }

        // ---------------- 下絵 ----------------

        public void SetBackgroundTexture(Texture2D tex)
        {
            backgroundTex = tex;
        }

        public Texture2D BackgroundTexture => backgroundTex;

        public float BackgroundAspect => backgroundTex != null && backgroundTex.width > 0 ? (float)backgroundTex.height / backgroundTex.width : 1f;

        public bool showBackgroundIn3D;
        public bool isPlanView = true;

        public void UpdateBackground(BackgroundInfo info)
        {
            bool show = info.hasImage && info.visible && backgroundTex != null && (isPlanView || showBackgroundIn3D);
            if (!show)
            {
                if (background != null) background.SetActive(false);
                return;
            }
            if (background == null)
            {
                background = new GameObject("BackgroundImage");
                background.transform.SetParent(transform, false);
                background.AddComponent<MeshFilter>();
                var mr = background.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            background.SetActive(true);
            float w = info.width, h = info.width * BackgroundAspect;
            var mesh = new Mesh { name = "Background" };
            float y = FloorTop + 0.012f;
            mesh.vertices = new[]
            {
                new Vector3(0, y, 0), new Vector3(0, y, h), new Vector3(w, y, h), new Vector3(w, y, 0),
            };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            var c = new Color(1, 1, 1, info.opacity);
            mesh.colors = new[] { c, c, c, c };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var mf = background.GetComponent<MeshFilter>();
            if (mf.sharedMesh != null) Destroy(mf.sharedMesh);
            mf.sharedMesh = mesh;
            background.GetComponent<MeshRenderer>().sharedMaterial = MaterialLibrary.Sprite(backgroundTex);
            background.transform.localPosition = new Vector3(info.origin.x, Elev(activeFloor), info.origin.y);
        }
    }
}
