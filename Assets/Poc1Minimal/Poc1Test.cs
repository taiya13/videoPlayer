using UdonSharp;
using UnityEngine;
using TMPro;
using VRC.SDKBase;
using VRC.SDK3.Video.Components.Base;
using VRC.SDK3.Components.Video;

namespace SmartVideoPlayerMinimal
{
    /// <summary>
    /// PoC-1 単一スクリプト版（最小・依存ゼロ）。
    /// PlayableRef / DisplayMeta 分離の実証をこの1コンポーネントだけで行う。
    /// - 他 UdonSharp への参照なし / DataDictionary なし / カスタムEditor なし
    /// - 追加設定ゼロでも Start の自動セルフテストで解決ロジックを確認できる
    ///   （文字列配列に初期値を入れてあるため、Add Component して再生するだけで結果が出る）
    /// 再生まで確認するには catalogUrls に実URLを入れ、videoPlayer を割り当てる。
    /// </summary>
    public class Poc1Test : UdonSharpBehaviour
    {
        [Header("■ 再生実体（カタログ側）: エディタでURLを入力")]
        [Tooltip("再生できる実体。実行時に文字列から作れないため必ずエディタで入力")]
        [SerializeField] private VRCUrl[] catalogUrls;
        [Tooltip("catalogUrls と同順・同数の videoId（既定: VID_A/B/C）")]
        [SerializeField] private string[] catalogVideoIds = new string[] { "VID_A", "VID_B", "VID_C" };

        [Header("■ 表示メタ（DL相当・別データ・URLを持たない）")]
        [Tooltip("VID_X はカタログに無い＝再生不可の分岐確認用")]
        [SerializeField] private string[] displayVideoIds = new string[] { "VID_A", "VID_B", "VID_C", "VID_X" };
        [SerializeField] private string[] displayTitles = new string[] { "テストA", "テストB", "テストC", "未収録X" };

        [Header("■ 参照（任意: 再生確認に使用）")]
        [SerializeField] private BaseVRCVideoPlayer videoPlayer; // YouTubeなら AVPro 版推奨
        [SerializeField] private TextMeshProUGUI log;

        private int _cursor;
        private float _loadStart;
        private bool _timing;

        void Start()
        {
            Line("==== PoC-1 (single) start ====");
            Line("catalog urls=" + Len(catalogUrls) + " ids=" + Len(catalogVideoIds)
                 + " / display=" + Len(displayVideoIds));
            RunSelfTest();
            Line("この物体をクリック(Interact)で表示メタを順に再生（要: Collider＋videoPlayer＋実URL）");
        }

        /// <summary>再生を伴わない解決テスト（PoC-1の主目的）。追加設定ゼロで動く。</summary>
        public void RunSelfTest()
        {
            Line("---- resolve self-test ----");
            int ok = 0, ng = 0;
            int n = Len(displayVideoIds);
            for (int i = 0; i < n; i++)
            {
                int idx = ResolveIndex(displayVideoIds[i]);
                if (idx >= 0) { ok++; Line("  " + displayVideoIds[i] + " -> index " + idx); }
                else { ng++; Line("  " + displayVideoIds[i] + " -> NOT FOUND (再生不可)"); }
            }
            Line("self-test: resolved=" + ok + " notFound=" + ng + "  (期待: 収録3 / 未収録1)");
        }

        /// <summary>クリックで表示メタを1つずつ再生（カタログに在れば再生、無ければ貼付誘導）。</summary>
        public override void Interact()
        {
            int n = Len(displayVideoIds);
            if (n == 0) return;
            if (_cursor >= n) _cursor = 0;

            string id = displayVideoIds[_cursor];
            string title = (_cursor < Len(displayTitles)) ? displayTitles[_cursor] : id;
            _cursor++;

            Line("click: " + title + " (" + id + ")");
            int idx = ResolveIndex(id);
            if (idx >= 0)
            {
                Line("resolve OK -> index " + idx);
                if (videoPlayer != null && idx < Len(catalogUrls))
                {
                    _loadStart = Time.time; _timing = true;
                    videoPlayer.LoadURL(catalogUrls[idx]);
                }
                else Line("(videoPlayer未割当 or URL未入力のため再生スキップ)");
            }
            else
            {
                Line("NOT in catalog -> 再生不可(要貼付) [想定どおりの分岐]");
            }
        }

        // 線形探索（DataDictionary不使用でUdon互換性を最大化）
        private int ResolveIndex(string videoId)
        {
            if (string.IsNullOrEmpty(videoId)) return -1;
            int n = Len(catalogVideoIds);
            for (int i = 0; i < n; i++)
                if (catalogVideoIds[i] == videoId) return i;
            return -1;
        }

        // ---- video events ----
        public override void OnVideoReady() { Line("OnVideoReady"); }
        public override void OnVideoStart()
        {
            float e = _timing ? (Time.time - _loadStart) : -1f; _timing = false;
            Line("VideoStart 再生開始 elapsed=" + (int)(e * 1000f) + "ms <<< 再生成功");
        }
        public override void OnVideoEnd() { Line("OnVideoEnd"); }
        public override void OnVideoError(VideoError e) { Line("VideoError: " + ErrStr(e)); }

        // ---- helpers ----
        private int Len(VRCUrl[] a) { return a == null ? 0 : a.Length; }
        private int Len(string[] a) { return a == null ? 0 : a.Length; }

        private string ErrStr(VideoError e)
        {
            switch (e)
            {
                case VideoError.InvalidURL:   return "InvalidURL";
                case VideoError.AccessDenied: return "AccessDenied";
                case VideoError.PlayerError:  return "PlayerError";
                case VideoError.RateLimited:  return "RateLimited";
                default:                      return "Unknown";
            }
        }

        private void Line(string s)
        {
            Debug.Log("[PoC1] " + s);
            if (log != null) log.text = log.text + s + "\n";
        }
    }
}
