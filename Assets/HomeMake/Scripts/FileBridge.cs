using System;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace HomeMake
{
    /// <summary>
    /// ファイルの読み込み・書き出しと、ブラウザ内への保存。
    /// WebGL では Plugins/WebGL/HomeMakeFile.jslib の JavaScript を呼ぶ。
    /// </summary>
    public class FileBridge : MonoBehaviour
    {
        public const string ObjectName = "HomeMakeFileBridge";

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void HM_RequestFilePicker(string gameObjectName, string method, string accept);
        [DllImport("__Internal")] static extern void HM_DownloadText(string fileName, string text);
        [DllImport("__Internal")] static extern void HM_SyncFS();
#endif

        Action<byte[], string> pending;

        public static bool IsWebGL
        {
            get
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }

        /// <summary>
        /// ファイル選択を開く。WebGL ではブラウザの制約で、ボタンを「押した瞬間」に呼び、
        /// 指を離したときにダイアログが開くようにしている。
        /// </summary>
        public void PickFile(string accept, Action<byte[], string> onLoaded)
        {
            pending = onLoaded;
#if UNITY_WEBGL && !UNITY_EDITOR
            HM_RequestFilePicker(ObjectName, nameof(OnFilePicked), accept);
#elif UNITY_EDITOR
            string ext = accept.Contains("json") ? "json" : "png,jpg,jpeg";
            string path = UnityEditor.EditorUtility.OpenFilePanel("ファイルを選択", "", ext);
            if (!string.IsNullOrEmpty(path)) Deliver(File.ReadAllBytes(path), Path.GetFileName(path));
#else
            Debug.LogWarning("このプラットフォームではファイル選択に未対応です");
#endif
        }

        // JavaScript から SendMessage で呼ばれる。"ファイル名|base64" の形式
        public void OnFilePicked(string payload)
        {
            int bar = payload.IndexOf('|');
            string name = bar >= 0 ? payload.Substring(0, bar) : "file";
            string b64 = bar >= 0 ? payload.Substring(bar + 1) : payload;
            try
            {
                Deliver(Convert.FromBase64String(b64), name);
            }
            catch (Exception e)
            {
                Debug.LogError("[HomeMake] ファイルの読み込みに失敗: " + e.Message);
            }
        }

        void Deliver(byte[] bytes, string name)
        {
            var cb = pending;
            pending = null;
            cb?.Invoke(bytes, name);
        }

        /// <summary>テキストをファイルとしてダウンロード (WebGL) / 保存 (エディタ)。保存先の説明を返す。</summary>
        public string SaveText(string fileName, string text)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            HM_DownloadText(fileName, text);
            return "ダウンロードしました: " + fileName;
#elif UNITY_EDITOR
            string path = UnityEditor.EditorUtility.SaveFilePanel("書き出し", "", fileName, "json");
            if (string.IsNullOrEmpty(path)) return null;
            File.WriteAllText(path, text);
            return "保存しました: " + path;
#else
            string path = Path.Combine(Application.persistentDataPath, fileName);
            File.WriteAllText(path, text);
            return "保存しました: " + path;
#endif
        }

        // ---------------- ブラウザ内 (端末内) への保存 ----------------

        static string DataDir => Application.persistentDataPath;
        static string ProjectPath => Path.Combine(DataDir, "home.json");
        static string ImagePath => Path.Combine(DataDir, "background.bin");

        public static bool HasLocalSave => File.Exists(ProjectPath);

        public static void SaveLocal(string json, byte[] backgroundImage, bool imageChanged)
        {
            try
            {
                Directory.CreateDirectory(DataDir);
                File.WriteAllText(ProjectPath, json);
                if (imageChanged)
                {
                    if (backgroundImage != null) File.WriteAllBytes(ImagePath, backgroundImage);
                    else if (File.Exists(ImagePath)) File.Delete(ImagePath);
                }
#if UNITY_WEBGL && !UNITY_EDITOR
                HM_SyncFS();
#endif
            }
            catch (Exception e)
            {
                Debug.LogError("[HomeMake] 保存に失敗: " + e.Message);
            }
        }

        public static bool LoadLocal(out string json, out byte[] backgroundImage)
        {
            json = null;
            backgroundImage = null;
            try
            {
                if (!File.Exists(ProjectPath)) return false;
                json = File.ReadAllText(ProjectPath);
                if (File.Exists(ImagePath)) backgroundImage = File.ReadAllBytes(ImagePath);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[HomeMake] 読み込みに失敗: " + e.Message);
                return false;
            }
        }
    }
}
