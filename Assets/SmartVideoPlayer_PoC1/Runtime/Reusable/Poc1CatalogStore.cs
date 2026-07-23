using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.SDK3.Data;

namespace SmartVideoPlayer.Poc1
{
    /// <summary>
    /// [流用候補] 本実装 CatalogService の中核。
    /// 「再生実体(baked VRCUrl[])」と「videoId[]」を並行配列で保持し、videoId -> index を解決する。
    /// C1（実行時に文字列から VRCUrl を生成できない）を前提に、再生できるのは baked された URL のみ。
    /// PoC専用要素は一切持たない（ここが分離設計の心臓部）。
    /// </summary>
    public class Poc1CatalogStore : UdonSharpBehaviour
    {
        [Tooltip("再生実体。エディタでURLを入力する（実行時に文字列からは作れない）")]
        [SerializeField] private VRCUrl[] catalogUrls;

        [Tooltip("catalogUrls と同順・同数の videoId")]
        [SerializeField] private string[] catalogVideoIds;

        private DataDictionary _idToIndex; // videoId(string) -> index(int)
        private bool _ready;

        public bool IsReady() { return _ready; }
        public int Count() { return catalogUrls == null ? 0 : catalogUrls.Length; }

        void Start()
        {
            BuildIndex();
        }

        /// <summary>idempotent。Start順序に依存しないよう Controller からも呼べる。</summary>
        public void BuildIndex()
        {
            _ready = false;

            if (catalogUrls == null || catalogVideoIds == null)
            {
                Debug.LogError("[PoC1] CatalogStore: arrays are null");
                return;
            }
            if (catalogUrls.Length != catalogVideoIds.Length)
            {
                Debug.LogError("[PoC1] CatalogStore: length mismatch urls=" + catalogUrls.Length
                               + " ids=" + catalogVideoIds.Length);
                return;
            }

            _idToIndex = new DataDictionary();
            for (int i = 0; i < catalogVideoIds.Length; i++)
            {
                string id = catalogVideoIds[i];
                if (string.IsNullOrEmpty(id)) continue;
                _idToIndex.SetValue(id, i);
            }

            _ready = true;
            Debug.Log("[PoC1] CatalogStore: built " + catalogUrls.Length + " entries");
        }

        /// <summary>見つからなければ -1（= カタログ外 = 再生不可）。</summary>
        public int ResolveIndex(string videoId)
        {
            if (!_ready || string.IsNullOrEmpty(videoId)) return -1;
            if (_idToIndex.TryGetValue(videoId, TokenType.Int, out DataToken t))
            {
                return t.Int;
            }
            return -1;
        }

        public VRCUrl GetUrl(int index)
        {
            // 範囲外は null（VRCUrl.Empty は環境により Udon 非対応のため使わない）
            if (index < 0 || index >= catalogUrls.Length) return null;
            return catalogUrls[index];
        }

        public string GetVideoId(int index)
        {
            if (index < 0 || index >= catalogVideoIds.Length) return "";
            return catalogVideoIds[index];
        }
    }
}
