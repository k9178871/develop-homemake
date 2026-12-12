using UnityEngine;
using UnityEngine.Rendering;

namespace HomeMake
{
    /// <summary>
    /// シーンに何も置かなくても、再生するとアプリ一式 (カメラ・ライト・地面・UI) を作る。
    /// </summary>
    public static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Start()
        {
            if (Object.FindAnyObjectByType<AppController>() != null) return;

            Application.targetFrameRate = 60;
            Input.simulateMouseWithTouches = true;

            // 既存のカメラ・ライトは使わない (シーンの初期オブジェクトと重ならないように)
            foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) c.gameObject.SetActive(false);
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) l.gameObject.SetActive(false);

            // カメラ
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.86f, 0.9f, 0.95f);
            cam.allowMSAA = true;
            var rig = camGo.AddComponent<CameraRig>();
            rig.cam = cam;
            rig.mode = ViewMode.Orbit;

            // ライト
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(52f, -35f, 0f);
            sun.intensity = 1.05f;
            sun.color = new Color(1f, 0.97f, 0.92f);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.55f;
            sun.shadowBias = 0.03f;

            var fill = new GameObject("Fill").AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.transform.rotation = Quaternion.Euler(35f, 150f, 0f);
            fill.intensity = 0.3f;
            fill.shadows = LightShadows.None;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.72f, 0.76f, 0.82f);
            RenderSettings.ambientEquatorColor = new Color(0.6f, 0.6f, 0.6f);
            RenderSettings.ambientGroundColor = new Color(0.4f, 0.38f, 0.36f);
            QualitySettings.shadowDistance = 60f;

            // 地面 (1m グリッド)
            var ground = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ground.name = "Ground";
            Object.Destroy(ground.GetComponent<Collider>());
            ground.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            ground.transform.position = new Vector3(0f, -0.005f, 0f);
            ground.transform.localScale = new Vector3(400f, 400f, 1f);
            var gm = new Material(MaterialLibrary.Lit(new Color(0.84f, 0.86f, 0.84f)));
            gm.mainTexture = GridTexture();
            gm.mainTextureScale = new Vector2(400f, 400f);
            ground.GetComponent<MeshRenderer>().sharedMaterial = gm;

            var app = new GameObject("HomeMakeApp").AddComponent<AppController>();
            app.Init(rig);
        }

        static Texture2D GridTexture()
        {
            const int n = 128;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                bool line = x < 2 || y < 2;
                bool half = x == n / 2 || y == n / 2;
                byte v = line ? (byte)175 : half ? (byte)225 : (byte)250;
                px[y * n + x] = new Color32(v, v, v, 255);
            }
            t.SetPixels32(px);
            t.Apply(true);
            return t;
        }
    }
}
