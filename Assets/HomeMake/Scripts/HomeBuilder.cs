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

    /// <summary>
    /// HomeProject (図面データ) から 3D の GameObject を組み立てる。
    /// データが変わるたびに作り直す単純な方式。
    /// </summary>
    public class HomeBuilder : MonoBehaviour
    {
        public const float FloorTop = 0.02f;

        Transform wallsRoot, roomsRoot, furnitureRoot, roofsRoot;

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
            roofsRoot.SetParent(transform, false);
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
            furnitureObjects.Clear();
            current = p;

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
            float thick = r.floor > 0 ? HomeProject.SlabThickness : FloorTop + 0.01f;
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
                    var panel = new GameObject("Leaf");
                    panel.transform.SetParent(go.transform, false);
                    panel.transform.localPosition = new Vector3(s + f, sill, t * 0.5f);
                    panel.transform.localRotation = Quaternion.Euler(0, -25f, 0);
                    var mbLeaf = new MeshBuilder();
                    mbLeaf.AddBox(new Vector3(leaf * 0.5f, (height - f) * 0.5f, 0.02f), new Vector3(leaf, height - f, 0.035f));
                    mbLeaf.AddBox(new Vector3(leaf - 0.08f, 1.0f, 0.06f), new Vector3(0.12f, 0.02f, 0.03f)); // 取っ手
                    AddMesh(panel, mbLeaf, MaterialLibrary.Lit(doorColor, SurfacePattern.Panel, 0.3f));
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
            go.transform.localPosition = new Vector3(f.pos.x, Elev(f.floor) + FloorTop, f.pos.y);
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
