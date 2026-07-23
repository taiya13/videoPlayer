#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UdonSharp;
using UdonSharpEditor;

namespace SmartVideoPlayer.Poc1.EditorTools
{
    /// <summary>
    /// [PoC専用・破棄 / 但し思想は本実装 CatalogService エディタへ流用]
    /// YamaPlayer 風に「URLをコピペで流し込める」カスタムインスペクタ。
    /// URL から videoId を自動抽出し、catalogUrls(VRCUrl[]) と catalogVideoIds(string[]) を同時に埋める。
    /// 任意で MetaSource を指定すると、対応する metaJson(表示メタ) も同時生成する
    /// （＝分離構造を保ったまま、1回のペーストで再生実体と表示メタの両方を用意できる）。
    /// </summary>
    [CustomEditor(typeof(Poc1CatalogStore))]
    public class Poc1CatalogStoreEditor : Editor
    {
        private string _pasteText = "";
        private Poc1MetaSource _metaSource;   // 任意（あればメタも生成）
        private bool _showRaw;

        public override void OnInspectorGUI()
        {
            // UdonSharp のヘッダを描く（これが無いとU#として正しく動かない）
            if (UdonSharpGUI.DrawDefaultUdonSharpBehaviourHeader(target)) return;

            var store = (Poc1CatalogStore)target;
            serializedObject.Update();
            var urlsProp = serializedObject.FindProperty("catalogUrls");
            var idsProp = serializedObject.FindProperty("catalogVideoIds");

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("カタログ（再生実体）URL貼り付け", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "1行に1URL。任意で「URL | タイトル」。\n" +
                "YouTube等のURLから videoId を自動抽出して登録します。\n" +
                "例: https://www.youtube.com/watch?v=xxxxxxxxxxx | 曲名",
                MessageType.Info);

            _pasteText = EditorGUILayout.TextArea(_pasteText, GUILayout.MinHeight(90));

            _metaSource = (Poc1MetaSource)EditorGUILayout.ObjectField(
                new GUIContent("MetaSource(任意)", "指定すると表示メタJSONも同時生成"),
                _metaSource, typeof(Poc1MetaSource), true);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("置き換えて取り込む"))
                    Import(store, urlsProp, idsProp, replace: true);
                if (GUILayout.Button("末尾に追加"))
                    Import(store, urlsProp, idsProp, replace: false);
            }

            EditorGUILayout.Space();
            int count = urlsProp != null ? urlsProp.arraySize : 0;
            EditorGUILayout.LabelField("登録済み: " + count + " 件", EditorStyles.boldLabel);

            // 一覧（id | url）＋個別削除
            int removeAt = -1;
            for (int i = 0; i < count; i++)
            {
                string id = (idsProp != null && i < idsProp.arraySize)
                    ? idsProp.GetArrayElementAtIndex(i).stringValue : "?";
                string url = GetUrlString(urlsProp, i);
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(id, GUILayout.Width(120));
                    EditorGUILayout.LabelField(url);
                    if (GUILayout.Button("×", GUILayout.Width(24))) removeAt = i;
                }
            }
            if (removeAt >= 0)
            {
                RemoveAt(urlsProp, idsProp, removeAt);
                Apply(store);
                if (_metaSource != null) RegenerateMeta(urlsProp, idsProp);
            }

            EditorGUILayout.Space();
            if (GUILayout.Button("すべて消去"))
            {
                if (urlsProp != null) urlsProp.arraySize = 0;
                if (idsProp != null) idsProp.arraySize = 0;
                Apply(store);
            }

            _showRaw = EditorGUILayout.Foldout(_showRaw, "詳細（生配列を直接編集）");
            if (_showRaw)
            {
                EditorGUILayout.PropertyField(urlsProp, true);
                EditorGUILayout.PropertyField(idsProp, true);
                serializedObject.ApplyModifiedProperties();
                UdonSharpEditorUtility.CopyProxyToUdon(store);
            }
        }

        // ---------------- import ----------------

        private void Import(Poc1CatalogStore store, SerializedProperty urlsProp, SerializedProperty idsProp, bool replace)
        {
            if (urlsProp == null || idsProp == null)
            {
                Debug.LogError("[PoC1] catalogUrls / catalogVideoIds が見つかりません");
                return;
            }

            var urls = new List<string>();
            var ids = new List<string>();
            var titles = new List<string>();

            if (!replace)
            {
                for (int i = 0; i < urlsProp.arraySize; i++)
                {
                    urls.Add(GetUrlString(urlsProp, i));
                    ids.Add(i < idsProp.arraySize ? idsProp.GetArrayElementAtIndex(i).stringValue : "");
                    titles.Add(""); // 既存タイトルは保持しない（メタ再生成時のみ利用）
                }
            }

            string[] lines = _pasteText.Split('\n');
            foreach (var raw in lines)
            {
                string line = raw.Trim();
                if (string.IsNullOrEmpty(line)) continue;

                string url = line;
                string title = "";
                int sep = line.IndexOf('|');
                if (sep < 0) sep = line.IndexOf('\t');
                if (sep >= 0)
                {
                    url = line.Substring(0, sep).Trim();
                    title = line.Substring(sep + 1).Trim();
                }
                if (string.IsNullOrEmpty(url)) continue;

                string id = ExtractVideoId(url);
                urls.Add(url);
                ids.Add(id);
                titles.Add(string.IsNullOrEmpty(title) ? id : title);
            }

            // 反映
            urlsProp.arraySize = urls.Count;
            idsProp.arraySize = ids.Count;
            for (int i = 0; i < urls.Count; i++)
            {
                SetUrlString(urlsProp, i, urls[i]);
                idsProp.GetArrayElementAtIndex(i).stringValue = ids[i];
            }
            Apply(store);

            if (_metaSource != null) WriteMeta(ids, titles);

            _pasteText = "";
            Debug.Log("[PoC1] imported " + urls.Count + " entries" + (_metaSource != null ? " (+meta)" : ""));
        }

        // ---------------- meta ----------------

        private void RegenerateMeta(SerializedProperty urlsProp, SerializedProperty idsProp)
        {
            var ids = new List<string>();
            var titles = new List<string>();
            for (int i = 0; i < idsProp.arraySize; i++)
            {
                string id = idsProp.GetArrayElementAtIndex(i).stringValue;
                ids.Add(id);
                titles.Add(id);
            }
            WriteMeta(ids, titles);
        }

        private void WriteMeta(List<string> ids, List<string> titles)
        {
            if (_metaSource == null) return;
            var sb = new StringBuilder();
            sb.Append("{\n  \"schemaVersion\": 1,\n  \"items\": [\n");
            for (int i = 0; i < ids.Count; i++)
            {
                string t = (i < titles.Count && !string.IsNullOrEmpty(titles[i])) ? titles[i] : ids[i];
                sb.Append("    { \"videoId\": \"").Append(Esc(ids[i]))
                  .Append("\", \"title\": \"").Append(Esc(t)).Append("\" }");
                sb.Append(i < ids.Count - 1 ? ",\n" : "\n");
            }
            sb.Append("  ]\n}");

            var so = new SerializedObject(_metaSource);
            var p = so.FindProperty("metaJson");
            if (p != null)
            {
                p.stringValue = sb.ToString();
                so.ApplyModifiedPropertiesWithoutUndo();
                UdonSharpEditorUtility.CopyProxyToUdon(_metaSource);
            }
        }

        private static string Esc(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        // ---------------- helpers ----------------

        private void Apply(Poc1CatalogStore store)
        {
            serializedObject.ApplyModifiedProperties();
            UdonSharpEditorUtility.CopyProxyToUdon(store);
        }

        private static string GetUrlString(SerializedProperty urlsProp, int i)
        {
            if (urlsProp == null || i >= urlsProp.arraySize) return "";
            var el = urlsProp.GetArrayElementAtIndex(i);
            var inner = el.FindPropertyRelative("url");
            return inner != null ? inner.stringValue : "(url field?)";
        }

        private static void SetUrlString(SerializedProperty urlsProp, int i, string value)
        {
            var el = urlsProp.GetArrayElementAtIndex(i);
            var inner = el.FindPropertyRelative("url");
            if (inner != null) inner.stringValue = value;
            else Debug.LogWarning("[PoC1] VRCUrl inner field 'url' not found; SDK差の可能性");
        }

        private static void RemoveAt(SerializedProperty urlsProp, SerializedProperty idsProp, int index)
        {
            if (urlsProp != null && index < urlsProp.arraySize) urlsProp.DeleteArrayElementAtIndex(index);
            if (idsProp != null && index < idsProp.arraySize) idsProp.DeleteArrayElementAtIndex(index);
        }

        /// <summary>YouTube等のURLから videoId を抽出。取れなければURL全体をIDにする。</summary>
        public static string ExtractVideoId(string url)
        {
            if (string.IsNullOrEmpty(url)) return "";
            url = url.Trim();

            Match m = Regex.Match(url, @"youtu\.be/([A-Za-z0-9_-]{11})");
            if (m.Success) return m.Groups[1].Value;

            m = Regex.Match(url, @"[?&]v=([A-Za-z0-9_-]{11})");
            if (m.Success) return m.Groups[1].Value;

            m = Regex.Match(url, @"(?:shorts|embed|live)/([A-Za-z0-9_-]{11})");
            if (m.Success) return m.Groups[1].Value;

            return url; // 非YouTube等はURLそのものをIDに（メタと突合できれば再生可）
        }
    }
}
#endif
