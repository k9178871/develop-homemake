using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace HomeMake.EditorTools
{
    /// <summary>
    /// プロジェクトを開いたときに自動で行う初期設定と、WebGL ビルドのメニュー。
    /// - Resources/HomeMake にマテリアル (シェーダーがビルドから消えないようにするため) を作る
    /// - Assets/Scenes/Main.unity を作ってビルド対象に登録する
    /// - WebGL の設定 (圧縮のフォールバックなど) を行う
    /// </summary>
    [InitializeOnLoad]
    public static class HomeMakeSetup
    {
        const string ResDir = "Assets/Resources/HomeMake";
        const string ScenePath = "Assets/Scenes/Main.unity";

        static HomeMakeSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                EnsureSetup(false);
            };
        }

        [MenuItem("HomeMake/初期設定をやり直す")]
        static void SetupMenu() => EnsureSetup(true);

        static void EnsureSetup(bool verbose)
        {
            EnsureFolder("Assets/Resources");
            EnsureFolder(ResDir);

            CreateMaterial("Lit", "Standard", m =>
            {
                m.SetFloat("_Glossiness", 0.15f);
            });
            CreateMaterial("Sprite", "Sprites/Default", null);
            CreateMaterial("Glass", "Standard", m =>
            {
                // Standard シェーダーの Transparent モード
                m.SetFloat("_Mode", 3f);
                m.SetInt("_SrcBlend", (int)BlendMode.One);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.DisableKeyword("_ALPHATEST_ON");
                m.DisableKeyword("_ALPHABLEND_ON");
                m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                m.renderQueue = 3000;
                m.color = new Color(0.7f, 0.85f, 0.95f, 0.28f);
                m.SetFloat("_Glossiness", 0.95f);
            });

            EnsureScene();

            PlayerSettings.companyName = "HomeMake";
            PlayerSettings.productName = "HomeMake";
            PlayerSettings.WebGL.decompressionFallback = true; // サーバー設定なしでも動くように
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.runInBackground = true;

            AssetDatabase.SaveAssets();
            if (verbose) Debug.Log("[HomeMake] 初期設定が完了しました");
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            string name = Path.GetFileName(path);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }

        static void CreateMaterial(string name, string shaderName, System.Action<Material> setup)
        {
            string path = $"{ResDir}/{name}.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
            var shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogError($"[HomeMake] シェーダー {shaderName} が見つかりません。Built-in Render Pipeline のプロジェクトか確認してください。");
                return;
            }
            var m = new Material(shader) { name = name };
            setup?.Invoke(m);
            AssetDatabase.CreateAsset(m, path);
        }

        static void EnsureScene()
        {
            if (!File.Exists(ScenePath))
            {
                EnsureFolder("Assets/Scenes");
                var active = EditorSceneManager.GetActiveScene();
                bool canReplace = string.IsNullOrEmpty(active.path) && !active.isDirty;
                if (canReplace)
                {
                    var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                    EditorSceneManager.SaveScene(scene, ScenePath);
                }
                else
                {
                    var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                    EditorSceneManager.SaveScene(scene, ScenePath);
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
            var scenes = EditorBuildSettings.scenes;
            bool registered = false;
            foreach (var s in scenes) if (s.path == ScenePath) registered = true;
            if (!registered)
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        [MenuItem("HomeMake/WebGL でビルド")]
        static void BuildWebGL()
        {
            EnsureSetup(false);
            string outDir = "Builds/WebGL";
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = outDir,
                target = BuildTarget.WebGL,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded)
            {
                Debug.Log($"[HomeMake] ビルド完了: {Path.GetFullPath(outDir)}");
                EditorUtility.RevealInFinder(outDir);
            }
            else
            {
                Debug.LogError("[HomeMake] ビルドに失敗しました: " + report.summary.result);
            }
        }

        [MenuItem("HomeMake/メインシーンを開く")]
        static void OpenMain()
        {
            EnsureSetup(false);
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }
    }
}
