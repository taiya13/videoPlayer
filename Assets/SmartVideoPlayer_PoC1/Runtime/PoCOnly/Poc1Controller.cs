using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

namespace SmartVideoPlayer.Poc1
{
    /// <summary>
    /// [PoC専用・破棄] 検証の配線・分岐・結果集約。
    /// 「クリック -> videoId解決 -> 再生 or 貼付誘導」という分岐の“思想”のみ本実装(AppController)へ流用する。
    /// このクラス自体は使い捨て。
    /// </summary>
    public class Poc1Controller : UdonSharpBehaviour
    {
        [SerializeField] private Poc1CatalogStore catalog;
        [SerializeField] private Poc1MetaSource meta;
        [SerializeField] private Poc1VideoBackend backend;
        [SerializeField] private Poc1Card[] cards;
        [SerializeField] private Poc1Logger logger;

        // 検証統計
        private int _resolveTries;
        private int _resolveInCatalog;
        private int _notInCatalog;
        private int _playStarted;
        private int _errors;

        void Start()
        {
            // Start順序に依存しないよう、依存先を明示的に初期化してから使う
            if (catalog != null) catalog.BuildIndex();
            if (meta != null) meta.Parse();

            Log("==== PoC-1 start ====");
            BindCards();
            RunResolveSelfTest(); // 起動直後に解決の自動検証を実行
        }

        private void BindCards()
        {
            if (cards == null || meta == null) return;
            int n = meta.Count();
            for (int i = 0; i < cards.Length; i++)
            {
                if (cards[i] == null) continue;
                if (i < n) cards[i].Setup(meta.GetVideoId(i), meta.GetTitle(i), this);
                else cards[i].Hide();
            }
            Log("cards bound: " + (n < cards.Length ? n : cards.Length));
        }

        /// <summary>カード押下の入口（分離設計の核心分岐）。</summary>
        public void OnCardClicked(string videoId)
        {
            _resolveTries++;
            Log("click: " + videoId);

            int idx = catalog.ResolveIndex(videoId);
            if (idx >= 0)
            {
                _resolveInCatalog++;
                Log("resolve OK: " + videoId + " -> index " + idx);
                VRCUrl url = catalog.GetUrl(idx);
                backend.LoadAndPlay(url);
            }
            else
            {
                _notInCatalog++;
                Log("NOT in catalog: " + videoId + " -> 再生不可(要貼付) [想定どおりの分岐]");
            }
        }

        /// <summary>再生を伴わない解決の自動検証。成功条件「解決100%」「VID_Xは再生不可」を機械判定。</summary>
        public void RunResolveSelfTest()
        {
            Log("---- resolve self-test ----");
            int ok = 0, notfound = 0;
            int n = meta != null ? meta.Count() : 0;
            for (int i = 0; i < n; i++)
            {
                string id = meta.GetVideoId(i);
                int idx = catalog.ResolveIndex(id);
                if (idx >= 0) { ok++; Log("  " + id + " -> " + idx); }
                else { notfound++; Log("  " + id + " -> NOT FOUND"); }
            }
            Log("self-test done: resolvedInCatalog=" + ok + " notInCatalog=" + notfound
                + "  (期待: 収録3 / 未収録1)");
        }

        // ---- backend callbacks ----
        public void OnBackendLog(string s) { Log(s); }

        public void OnBackendStarted(float elapsed)
        {
            _playStarted++;
            int ms = (int)(elapsed * 1000f);
            Log("VideoStart 再生開始  elapsed=" + ms + "ms  <<< 再生成功");
        }

        public void OnBackendError(string s)
        {
            _errors++;
            Log("ERROR " + s);
        }

        /// <summary>UIボタンから呼ぶ想定：現在の集計を出力。</summary>
        public void PrintSummary()
        {
            Log("==== SUMMARY ====");
            Log("resolveTries=" + _resolveTries
                + " inCatalog=" + _resolveInCatalog
                + " notInCatalog=" + _notInCatalog);
            Log("playStarted=" + _playStarted + " errors=" + _errors);
        }

        private void Log(string s)
        {
            Debug.Log("[PoC1] " + s);
            if (logger != null) logger.Append(s);
        }
    }
}
