using UdonSharp;
using UnityEngine;
using VRC.SDK3.Data;

namespace SmartVideoPlayer.Poc1
{
    /// <summary>
    /// [一部流用] DisplayMeta（videoId のみ・再生URLを持たない）を供給する。
    /// 本 PoC では「ダウンロード相当」をシーン埋め込み JSON で再現する（VRCStringDownloader は使わない = PoC-6 の範囲）。
    /// 本実装では供給源を VRCStringDownloader に差し替えるだけで、パース手順(VRCJson)はそのまま流用できる。
    /// </summary>
    public class Poc1MetaSource : UdonSharpBehaviour
    {
        [TextArea(6, 24)]
        [Tooltip("DisplayMeta の JSON。VID_X はカタログ未収録（貼付誘導の確認用）")]
        [SerializeField]
        private string metaJson =
            "{\n" +
            "  \"schemaVersion\": 1,\n" +
            "  \"items\": [\n" +
            "    { \"videoId\": \"VID_A\", \"title\": \"テストA（カタログ収録）\", \"channel\": \"Ch1\", \"durationSec\": 30 },\n" +
            "    { \"videoId\": \"VID_B\", \"title\": \"テストB（カタログ収録）\", \"channel\": \"Ch2\", \"durationSec\": 45 },\n" +
            "    { \"videoId\": \"VID_C\", \"title\": \"テストC（カタログ収録）\", \"channel\": \"Ch1\", \"durationSec\": 20 },\n" +
            "    { \"videoId\": \"VID_X\", \"title\": \"未収録X（貼付誘導の確認）\", \"channel\": \"Ch9\", \"durationSec\": 60 }\n" +
            "  ]\n" +
            "}";

        private DataList _items;
        private bool _ready;

        public bool IsReady() { return _ready; }
        public int Count() { return _ready ? _items.Count : 0; }

        void Start()
        {
            Parse();
        }

        /// <summary>idempotent。</summary>
        public void Parse()
        {
            _ready = false;

            if (!VRCJson.TryDeserializeFromJson(metaJson, out DataToken root))
            {
                Debug.LogError("[PoC1] MetaSource: JSON parse failed");
                return;
            }
            if (root.TokenType != TokenType.DataDictionary)
            {
                Debug.LogError("[PoC1] MetaSource: root is not object");
                return;
            }
            if (!root.DataDictionary.TryGetValue("items", TokenType.DataList, out DataToken itemsTok))
            {
                Debug.LogError("[PoC1] MetaSource: 'items' not found");
                return;
            }

            _items = itemsTok.DataList;
            _ready = true;
            Debug.Log("[PoC1] MetaSource: parsed " + _items.Count + " items");
        }

        public string GetVideoId(int i) { return GetField(i, "videoId"); }
        public string GetTitle(int i)   { return GetField(i, "title"); }

        private string GetField(int i, string key)
        {
            if (!_ready || i < 0 || i >= _items.Count) return "";
            DataToken item = _items[i];
            if (item.TokenType != TokenType.DataDictionary) return "";
            if (item.DataDictionary.TryGetValue(key, TokenType.String, out DataToken v)) return v.String;
            return "";
        }
    }
}
