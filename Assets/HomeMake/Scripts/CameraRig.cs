using UnityEngine;

namespace HomeMake
{
    public enum ViewMode
    {
        Plan,   // 真上から見た平面図
        Orbit,  // 3D で周りから見る
        Walk,   // 室内を歩いて見る
    }

    /// <summary>平面図 / 3D / ウォークスルーのカメラ操作。</summary>
    public class CameraRig : MonoBehaviour
    {
        public Camera cam;
        public ViewMode mode = ViewMode.Orbit;

        public Vector3 target = new Vector3(4.5f, 0.5f, 3.6f);
        public float yaw = 35f;
        public float pitch = 50f;
        public float distance = 16f;
        public float orthoSize = 6f;

        // ウォークスルー
        public Vector3 eye = new Vector3(2f, 1.5f, 2f);
        public float walkYaw = 0f;
        public float walkPitch = 0f;
        public const float EyeHeight = 1.5f;

        /// <summary>今見ている階の床の高さ。タップ位置の計算や歩くときの目の高さに使う。</summary>
        public float groundY;

        void Awake()
        {
            if (cam == null) cam = GetComponent<Camera>();
        }

        public void SetMode(ViewMode m)
        {
            if (m == ViewMode.Walk && mode != ViewMode.Walk)
            {
                // 今見ている中心付近に立つ
                eye = new Vector3(target.x, groundY + EyeHeight, target.z);
                walkYaw = mode == ViewMode.Orbit ? yaw : 0f;
                walkPitch = 0f;
            }
            mode = m;
            Apply();
        }

        void LateUpdate() => Apply();

        public void Apply()
        {
            if (cam == null) return;
            switch (mode)
            {
                case ViewMode.Plan:
                    cam.orthographic = true;
                    cam.orthographicSize = orthoSize;
                    cam.nearClipPlane = 0.1f;
                    cam.farClipPlane = 200f;
                    transform.SetPositionAndRotation(new Vector3(target.x, 60f, target.z), Quaternion.Euler(90f, 0f, 0f));
                    break;
                case ViewMode.Orbit:
                    cam.orthographic = false;
                    cam.fieldOfView = 45f;
                    cam.nearClipPlane = 0.05f;
                    cam.farClipPlane = 500f;
                    pitch = Mathf.Clamp(pitch, 5f, 89f);
                    distance = Mathf.Clamp(distance, 1.5f, 120f);
                    var rot = Quaternion.Euler(pitch, yaw, 0f);
                    transform.SetPositionAndRotation(target + rot * new Vector3(0f, 0f, -distance), rot);
                    break;
                case ViewMode.Walk:
                    cam.orthographic = false;
                    cam.fieldOfView = 65f;
                    cam.nearClipPlane = 0.05f;
                    cam.farClipPlane = 200f;
                    walkPitch = Mathf.Clamp(walkPitch, -70f, 70f);
                    transform.SetPositionAndRotation(eye, Quaternion.Euler(walkPitch, walkYaw, 0f));
                    break;
            }
        }

        /// <summary>画面上の 1 ピクセルが地面上で何メートルか (おおよそ)</summary>
        public float WorldPerPixel
        {
            get
            {
                if (mode == ViewMode.Plan) return 2f * orthoSize / Mathf.Max(1, Screen.height);
                float d = mode == ViewMode.Orbit ? distance : 3f;
                return 2f * d * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Max(1, Screen.height);
            }
        }

        public Ray ScreenRay(Vector2 screen) => cam.ScreenPointToRay(screen);

        public bool ScreenToGround(Vector2 screen, out Vector3 hit, float y = float.NaN)
        {
            if (float.IsNaN(y)) y = groundY;
            var ray = ScreenRay(screen);
            var plane = new Plane(Vector3.up, new Vector3(0f, y, 0f));
            if (plane.Raycast(ray, out float t) && t < 1000f)
            {
                hit = ray.GetPoint(t);
                return true;
            }
            hit = Vector3.zero;
            return false;
        }

        public Vector2 WorldToScreen(Vector3 p) => cam.WorldToScreenPoint(p);

        public bool IsInFront(Vector3 p) => cam.WorldToScreenPoint(p).z > 0f;

        // ---------------- 操作 ----------------

        public void Rotate(Vector2 deltaPixels)
        {
            float k = 0.25f;
            if (mode == ViewMode.Orbit)
            {
                yaw += deltaPixels.x * k;
                pitch -= deltaPixels.y * k;
            }
            else if (mode == ViewMode.Walk)
            {
                walkYaw += deltaPixels.x * k;
                walkPitch -= deltaPixels.y * k;
            }
        }

        public void Pan(Vector2 deltaPixels)
        {
            float wpp = WorldPerPixel;
            if (mode == ViewMode.Plan)
            {
                target -= new Vector3(deltaPixels.x * wpp, 0f, deltaPixels.y * wpp);
            }
            else if (mode == ViewMode.Orbit)
            {
                Vector3 right = transform.right; right.y = 0f; right.Normalize();
                Vector3 fwd = Vector3.Cross(right, Vector3.up); // 画面の上方向に対応する地面上の向き
                target -= (right * deltaPixels.x + fwd * deltaPixels.y) * wpp;
            }
            else
            {
                Move(new Vector2(-deltaPixels.x, -deltaPixels.y) * 0.01f);
            }
        }

        /// <summary>factor &gt; 1 で拡大 (近づく)</summary>
        public void Zoom(float factor)
        {
            factor = Mathf.Clamp(factor, 0.2f, 5f);
            if (mode == ViewMode.Plan) orthoSize = Mathf.Clamp(orthoSize / factor, 0.5f, 80f);
            else if (mode == ViewMode.Orbit) distance = Mathf.Clamp(distance / factor, 1.5f, 120f);
            else
            {
                cam.fieldOfView = Mathf.Clamp(cam.fieldOfView / factor, 30f, 90f);
            }
        }

        /// <summary>
        /// 指定した画面位置を中心にズームする (指の下・マウスの下にある場所が画面上で動かない)。
        /// 平面図と 3D で使う。歩くモードは画角を変えるだけ。
        /// </summary>
        public void ZoomAt(Vector2 screen, float factor)
        {
            if (mode == ViewMode.Plan && ScreenToGround(screen, out var before))
            {
                Zoom(factor);
                Apply();
                if (ScreenToGround(screen, out var after))
                    target += before - after;
            }
            else if (mode == ViewMode.Orbit && TryGetZoomPoint(screen, out var p))
            {
                factor = Mathf.Clamp(factor, 0.2f, 5f);
                float newDist = Mathf.Clamp(distance / factor, 1.5f, 120f);
                float k = newDist / distance; // 実際の縮小率 (距離の上限・下限で頭打ちになる)
                if (Mathf.Approximately(k, 1f)) return;

                // 点 p を中心にカメラを相似に動かすと、向きが同じなので p は画面上の同じ位置に残る
                Vector3 camPos = transform.position;
                Vector3 newCam = p + (camPos - p) * k;
                Vector3 fwd = transform.forward;

                // 回転の中心 (target) は今の階の床付近に置き直す。床が前方に無ければ相似のまま
                float pivotY = groundY + 0.5f;
                float t = fwd.y < -0.05f ? (pivotY - newCam.y) / fwd.y : -1f;
                if (t > 1.5f && t < 120f)
                {
                    target = newCam + fwd * t;
                    distance = t;
                }
                else
                {
                    target = p + (target - p) * k;
                    distance = newDist;
                }
                Apply();
            }
            else Zoom(factor);
        }

        /// <summary>ズームの中心にする 3D の点。壁・床・家具に当たればその点、なければ今の階の床の高さの平面。</summary>
        bool TryGetZoomPoint(Vector2 screen, out Vector3 p)
        {
            var ray = ScreenRay(screen);
            if (Physics.Raycast(ray, out var hit, 500f)) { p = hit.point; return true; }
            return ScreenToGround(screen, out p);
        }

        /// <summary>
        /// 高さと向きはそのままで、水平に動かす (十字ボタン)。dir.x: 画面の右, dir.y: 画面の奥 (平面図では上)。
        /// 速さは見ている範囲の広さに合わせる。
        /// </summary>
        public void Slide(Vector2 dir, float dt)
        {
            if (mode == ViewMode.Walk) { Move(dir * 1.4f * dt); return; }
            float speed = Mathf.Clamp(WorldPerPixel * 400f, 1.0f, 40f) * dt;
            if (mode == ViewMode.Plan)
            {
                target += new Vector3(dir.x, 0f, dir.y) * speed;
                return;
            }
            Vector3 right = transform.right; right.y = 0f; right.Normalize();
            Vector3 fwd = Vector3.Cross(right, Vector3.up);   // 画面の奥に対応する地面上の向き
            target += (right * dir.x + fwd * dir.y) * speed;
        }

        /// <summary>ウォークスルーで移動 (x: 横, y: 前)</summary>
        public void Move(Vector2 local)
        {
            var rot = Quaternion.Euler(0f, walkYaw, 0f);
            eye += rot * new Vector3(local.x, 0f, local.y);
            eye.y = groundY + EyeHeight;
        }

        /// <summary>見る階を変えたときに、カメラの高さを合わせる。</summary>
        public void SetGround(float y)
        {
            groundY = y;
            target.y = y + 0.5f;
            eye.y = y + EyeHeight;
            Apply();
        }

        public void Frame(Bounds b)
        {
            target = new Vector3(b.center.x, groundY + 0.5f, b.center.z);
            float size = Mathf.Max(b.size.x, b.size.z, 3f);
            float aspect = Mathf.Max(0.3f, cam.aspect);
            orthoSize = Mathf.Max(b.size.z * 0.5f, b.size.x * 0.5f / aspect) * 1.35f + 0.5f;
            distance = size * 1.4f / Mathf.Min(1f, aspect) + 2f;
            if (mode == ViewMode.Walk)
                eye = new Vector3(b.center.x, groundY + EyeHeight, b.center.z);
            Apply();
        }
    }
}
