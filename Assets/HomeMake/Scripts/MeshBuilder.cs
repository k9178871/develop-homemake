using System.Collections.Generic;
using UnityEngine;

namespace HomeMake
{
    /// <summary>
    /// 箱や多角形の床からメッシュを組み立てる。UV はメートル単位
    /// (柄テクスチャが実寸どおりに貼られるように)。
    /// </summary>
    public class MeshBuilder
    {
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<int> tris = new List<int>();

        public int VertexCount => verts.Count;

        // 各面の法線 n と、Cross(u, v) = -n となる面内の軸 u, v (Unity の表面判定に合わせる)
        static readonly Vector3[] FaceN = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back, Vector3.up, Vector3.down };
        static readonly Vector3[] FaceU = { Vector3.forward, Vector3.back, Vector3.left, Vector3.right, Vector3.right, Vector3.right };
        static readonly Vector3[] FaceV = { Vector3.up, Vector3.up, Vector3.up, Vector3.up, Vector3.forward, Vector3.back };

        /// <summary>軸に沿った箱を追加する (座標はこのメッシュのローカル座標)。</summary>
        public void AddBox(Vector3 center, Vector3 size, bool skipBottom = false)
        {
            Vector3 h = size * 0.5f;
            for (int f = 0; f < 6; f++)
            {
                if (skipBottom && f == 5) continue;
                Vector3 n = FaceN[f], u = FaceU[f], v = FaceV[f];
                float hn = Mathf.Abs(Vector3.Dot(h, n));
                float hu = Mathf.Abs(Vector3.Dot(h, u));
                float hv = Mathf.Abs(Vector3.Dot(h, v));
                Vector3 c = center + n * hn;
                Vector3 p0 = c - u * hu - v * hv;
                Vector3 p1 = c - u * hu + v * hv;
                Vector3 p2 = c + u * hu + v * hv;
                Vector3 p3 = c + u * hu - v * hv;
                int i = verts.Count;
                verts.Add(p0); verts.Add(p1); verts.Add(p2); verts.Add(p3);
                for (int k = 0; k < 4; k++) normals.Add(n);
                uvs.Add(new Vector2(Vector3.Dot(p0, u), Vector3.Dot(p0, v)));
                uvs.Add(new Vector2(Vector3.Dot(p1, u), Vector3.Dot(p1, v)));
                uvs.Add(new Vector2(Vector3.Dot(p2, u), Vector3.Dot(p2, v)));
                uvs.Add(new Vector2(Vector3.Dot(p3, u), Vector3.Dot(p3, v)));
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
                tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
            }
        }

        /// <summary>XZ 平面上の多角形を、指定の高さに上向き (と必要なら側面付き) で追加する。</summary>
        public bool AddFloor(IList<Vector2> poly, float top, float thickness)
        {
            var tri = Triangulator.Triangulate(poly);
            if (tri == null) return false;
            int baseIndex = verts.Count;
            foreach (var p in poly)
            {
                verts.Add(new Vector3(p.x, top, p.y));
                normals.Add(Vector3.up);
                uvs.Add(new Vector2(p.x, p.y));
            }
            tris.AddRange(OffsetIndices(tri, baseIndex));

            if (thickness > 0f)
            {
                float bottom = top - thickness;
                bool ccw = Triangulator.SignedArea(poly) > 0f;
                for (int i = 0; i < poly.Count; i++)
                {
                    Vector2 a = poly[i], b = poly[(i + 1) % poly.Count];
                    Vector2 d = (b - a);
                    if (d.sqrMagnitude < 1e-8f) continue;
                    Vector2 outward = ccw ? new Vector2(d.y, -d.x).normalized : new Vector2(-d.y, d.x).normalized;
                    Vector3 n = new Vector3(outward.x, 0f, outward.y);
                    int s = verts.Count;
                    float len = d.magnitude;
                    verts.Add(new Vector3(a.x, bottom, a.y));
                    verts.Add(new Vector3(a.x, top, a.y));
                    verts.Add(new Vector3(b.x, top, b.y));
                    verts.Add(new Vector3(b.x, bottom, b.y));
                    for (int k = 0; k < 4; k++) normals.Add(n);
                    uvs.Add(new Vector2(0, bottom)); uvs.Add(new Vector2(0, top));
                    uvs.Add(new Vector2(len, top)); uvs.Add(new Vector2(len, bottom));
                    // 外向きの面になる向きで三角形を作る
                    Vector3 cross = Vector3.Cross(verts[s + 1] - verts[s], verts[s + 2] - verts[s]);
                    // Unity では Cross(p1-p0, p2-p0) が面の表側を向く三角形が表になる
                    if (Vector3.Dot(cross, n) >= 0f)
                    {
                        tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
                        tris.Add(s); tris.Add(s + 2); tris.Add(s + 3);
                    }
                    else
                    {
                        tris.Add(s); tris.Add(s + 2); tris.Add(s + 1);
                        tris.Add(s); tris.Add(s + 3); tris.Add(s + 2);
                    }
                }
            }
            return true;
        }

        /// <summary>四角形 a-b-c-d を 1 枚追加する。outward の側が表になる。</summary>
        public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
        {
            Vector3 n = outward.normalized;
            int s = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            for (int k = 0; k < 4; k++) normals.Add(n);
            float len = (b - a).magnitude;
            uvs.Add(new Vector2(0, a.y)); uvs.Add(new Vector2(len, b.y));
            uvs.Add(new Vector2(len, c.y)); uvs.Add(new Vector2(0, d.y));
            // Cross(p1-p0, p2-p0) が表側を向くように並べる
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), n) >= 0f)
            {
                tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
                tris.Add(s); tris.Add(s + 2); tris.Add(s + 3);
            }
            else
            {
                tris.Add(s); tris.Add(s + 2); tris.Add(s + 1);
                tris.Add(s); tris.Add(s + 3); tris.Add(s + 2);
            }
        }

        /// <summary>
        /// 傾いた板 (屋根) を追加する。下面の高さは bottomAt(p) = h0 + (p - origin)・grad。
        /// </summary>
        public bool AddSlopedSlab(IList<Vector2> poly, Vector2 origin, float h0, Vector2 grad, float thickness)
        {
            var tri = Triangulator.Triangulate(poly);
            if (tri == null) return false;
            float Bottom(Vector2 p) => h0 + Vector2.Dot(p - origin, grad);
            Vector3 up = new Vector3(-grad.x, 1f, -grad.y).normalized;

            // 上面
            int top = verts.Count;
            foreach (var p in poly)
            {
                verts.Add(new Vector3(p.x, Bottom(p) + thickness, p.y));
                normals.Add(up);
                uvs.Add(new Vector2(p.x, p.y));
            }
            tris.AddRange(OffsetIndices(tri, top));

            // 下面 (裏返し)
            int bot = verts.Count;
            foreach (var p in poly)
            {
                verts.Add(new Vector3(p.x, Bottom(p), p.y));
                normals.Add(-up);
                uvs.Add(new Vector2(p.x, p.y));
            }
            for (int i = 0; i + 2 < tri.Count; i += 3)
            {
                tris.Add(bot + tri[i]); tris.Add(bot + tri[i + 2]); tris.Add(bot + tri[i + 1]);
            }

            // 側面 (軒先・けらば)
            bool ccw = Triangulator.SignedArea(poly) > 0f;
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 a = poly[i], b = poly[(i + 1) % poly.Count];
                Vector2 d = b - a;
                if (d.sqrMagnitude < 1e-8f) continue;
                Vector2 o = ccw ? new Vector2(d.y, -d.x) : new Vector2(-d.y, d.x);
                float ya = Bottom(a), yb = Bottom(b);
                AddQuad(new Vector3(a.x, ya, a.y), new Vector3(b.x, yb, b.y),
                        new Vector3(b.x, yb + thickness, b.y), new Vector3(a.x, ya + thickness, a.y),
                        new Vector3(o.x, 0f, o.y));
            }
            return true;
        }

        /// <summary>
        /// 壁のローカル座標 (壁は +X 方向、厚み方向が Z) で、上辺が斜めの壁 (屋根下までの延長部分) を追加する。
        /// x0〜x1 の範囲、下端 y0 (一定)、上端は x0 で top0、x1 で top1。
        /// </summary>
        public void AddSlopedWallTop(float x0, float x1, float y0, float top0, float top1, float t)
        {
            if (x1 - x0 < 0.001f || (top0 - y0 < 0.001f && top1 - y0 < 0.001f)) return;
            top0 = Mathf.Max(top0, y0); top1 = Mathf.Max(top1, y0);
            float h = t * 0.5f;
            Vector3 A(float x, float y, float z) => new Vector3(x, y, z);
            // 表と裏
            AddQuad(A(x0, y0, h), A(x1, y0, h), A(x1, top1, h), A(x0, top0, h), Vector3.forward);
            AddQuad(A(x0, y0, -h), A(x1, y0, -h), A(x1, top1, -h), A(x0, top0, -h), Vector3.back);
            // 上 (斜め)
            Vector3 topN = Vector3.Cross(A(x1, top1, 0) - A(x0, top0, 0), Vector3.forward);
            if (topN.y < 0f) topN = -topN;
            AddQuad(A(x0, top0, -h), A(x1, top1, -h), A(x1, top1, h), A(x0, top0, h), topN);
            // 両端
            AddQuad(A(x0, y0, -h), A(x0, y0, h), A(x0, top0, h), A(x0, top0, -h), Vector3.left);
            AddQuad(A(x1, y0, -h), A(x1, y0, h), A(x1, top1, h), A(x1, top1, -h), Vector3.right);
        }

        static IEnumerable<int> OffsetIndices(List<int> tri, int offset)
        {
            foreach (int t in tri) yield return t + offset;
        }

        public Mesh ToMesh(string name = "HM_Mesh")
        {
            var m = new Mesh { name = name };
            if (verts.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(verts);
            m.SetNormals(normals);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }
    }

    public static class Triangulator
    {
        public static float SignedArea(IList<Vector2> p)
        {
            float s = 0f;
            for (int i = 0; i < p.Count; i++)
            {
                Vector2 a = p[i], b = p[(i + 1) % p.Count];
                s += a.x * b.y - b.x * a.y;
            }
            return s * 0.5f;
        }

        /// <summary>
        /// 耳刈り法で多角形を三角形に分割する。結果は上 (+Y) から見て表になる向き。
        /// </summary>
        public static List<int> Triangulate(IList<Vector2> pts)
        {
            int n = pts.Count;
            if (n < 3) return null;
            var idx = new List<int>(n);
            bool ccw = SignedArea(pts) > 0f;
            for (int i = 0; i < n; i++) idx.Add(i);
            if (!ccw) idx.Reverse(); // 内部処理は反時計回りで行う

            var result = new List<int>();
            int guard = 0;
            while (idx.Count > 3 && guard++ < 10000)
            {
                bool clipped = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int i0 = idx[(i + idx.Count - 1) % idx.Count];
                    int i1 = idx[i];
                    int i2 = idx[(i + 1) % idx.Count];
                    Vector2 a = pts[i0], b = pts[i1], c = pts[i2];
                    if (Cross(b - a, c - b) <= 1e-7f) continue; // 凹の頂点
                    bool inside = false;
                    for (int j = 0; j < idx.Count; j++)
                    {
                        int k = idx[j];
                        if (k == i0 || k == i1 || k == i2) continue;
                        if (PointInTri(pts[k], a, b, c)) { inside = true; break; }
                    }
                    if (inside) continue;
                    AddTri(result, i0, i1, i2);
                    idx.RemoveAt(i);
                    clipped = true;
                    break;
                }
                if (!clipped)
                {
                    // 自己交差などで耳が見つからない場合は残りを扇状に埋める
                    for (int i = 1; i < idx.Count - 1; i++) AddTri(result, idx[0], idx[i], idx[i + 1]);
                    idx.Clear();
                    break;
                }
            }
            if (idx.Count == 3) AddTri(result, idx[0], idx[1], idx[2]);
            return result;
        }

        // 反時計回り (XZ 平面で) の三角形は上から見ると裏になるので逆順で追加
        static void AddTri(List<int> r, int a, int b, int c)
        {
            r.Add(a); r.Add(c); r.Add(b);
        }

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        static bool PointInTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Cross(b - a, p - a);
            float d2 = Cross(c - b, p - b);
            float d3 = Cross(a - c, p - c);
            return d1 > 0f && d2 > 0f && d3 > 0f;
        }

        public static bool Contains(IList<Vector2> poly, Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
            {
                if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                    p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    inside = !inside;
            }
            return inside;
        }
    }
}
