using System.Collections.Generic;
using UnityEngine;

namespace HomeMake
{
    /// <summary>
    /// 作図中の線・目印・選択枠などを LineRenderer で描く。
    /// 毎フレーム Begin() → Line()/Circle() → End() の順で呼ぶ。
    /// </summary>
    public class LineDrawer : MonoBehaviour
    {
        readonly List<LineRenderer> pool = new List<LineRenderer>();
        int used;

        public void Begin() => used = 0;

        public void End()
        {
            for (int i = used; i < pool.Count; i++)
                if (pool[i].gameObject.activeSelf) pool[i].gameObject.SetActive(false);
        }

        LineRenderer Next()
        {
            if (used >= pool.Count)
            {
                var go = new GameObject("Line");
                go.transform.SetParent(transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.sharedMaterial = MaterialLibrary.Sprite();
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.numCapVertices = 2;
                lr.numCornerVertices = 2;
                lr.alignment = LineAlignment.View;
                pool.Add(lr);
            }
            var r = pool[used++];
            if (!r.gameObject.activeSelf) r.gameObject.SetActive(true);
            return r;
        }

        public void Line(IList<Vector3> pts, Color c, float width, bool loop = false)
        {
            if (pts.Count < 2) return;
            var lr = Next();
            lr.loop = loop;
            lr.positionCount = pts.Count;
            for (int i = 0; i < pts.Count; i++) lr.SetPosition(i, pts[i]);
            lr.startColor = lr.endColor = c;
            lr.startWidth = lr.endWidth = width;
            lr.sortingOrder = 10;
        }

        public void Line(Vector3 a, Vector3 b, Color c, float width)
        {
            Line(new[] { a, b }, c, width);
        }

        public void Circle(Vector3 center, float radius, Color c, float width, int seg = 20)
        {
            var pts = new Vector3[seg];
            for (int i = 0; i < seg; i++)
            {
                float t = i / (float)seg * Mathf.PI * 2f;
                pts[i] = center + new Vector3(Mathf.Cos(t) * radius, 0f, Mathf.Sin(t) * radius);
            }
            Line(pts, c, width, true);
        }
    }
}
