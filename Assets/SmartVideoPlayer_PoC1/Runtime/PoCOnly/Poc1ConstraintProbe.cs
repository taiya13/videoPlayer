using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.SDK3.Components;
using TMPro;

namespace SmartVideoPlayer.Poc1
{
    /// <summary>
    /// [PoC専用・破棄 / 任意] C1 の制約を“実測”する。成功条件「制約をログとして残す」を満たすための計測。
    ///
    /// 【重要】このファイルは任意。もし .Get() が Udon で未対応でコンパイルに失敗する場合、
    ///   それ自体が「C1: .Get() 不可」という検証結果である。→ このファイルを削除して結果として記録すること。
    /// </summary>
    public class Poc1ConstraintProbe : UdonSharpBehaviour
    {
        [SerializeField] private VRCUrlInputField urlInput;
        [SerializeField] private Poc1VideoBackend backend;
        [Tooltip("既知の baked URL（.Get() 読取テスト用）")]
        [SerializeField] private VRCUrl bakedSample;
        [SerializeField] private Poc1Logger logger;

        private void Log(string s)
        {
            Debug.Log("[PoC1][B] " + s);
            if (logger != null) logger.Append("[B] " + s);
        }

        /// <summary>B-1: 貼付URL（VRCUrlInputField 由来の runtime VRCUrl）は再生できるか（できる想定）。</summary>
        public void ProbePastePlay()
        {
            if (urlInput == null) { Log("urlInput is null"); return; }
            VRCUrl u = urlInput.GetUrl();
            if (u == null) { Log("input.GetUrl() returned null (未入力?)"); return; }
            Log("paste play attempt (input.GetUrl() ok)");
            if (backend != null) backend.LoadAndPlay(u);
        }

        /// <summary>
        /// B-3: VRCUrl.Get() は読めるか（同期・保存方針に影響）。
        /// 【既定で無効化】.Get() が未対応の環境だと U# コンパイルが失敗し、
        /// プロジェクト全体が「program source not valid」になるため、既定ではコメントアウト。
        /// 検証したいときだけ下のコメントを外す（外してコンパイルが通れば .Get() 可、通らなければ .Get() 不可）。
        /// </summary>
        public void ProbeGet()
        {
            Log("ProbeGet: 既定で無効。ソース内のコメントを外して .Get() の可否を検証してください");
            // string b = "(bakedSample null)";
            // if (bakedSample != null) b = bakedSample.Get();
            // Log("baked.Get() = " + b);
            //
            // if (urlInput != null)
            // {
            //     VRCUrl u = urlInput.GetUrl();
            //     string ig = (u == null) ? "(null)" : u.Get();
            //     Log("input.Get() = " + ig);
            // }
        }

        /// <summary>
        /// B-2: 実行時に文字列から VRCUrl を生成できるか（できない想定 = C1）。
        /// 下の1行のコメントを外してコンパイル可否／再生可否を確認する。
        ///  - コンパイルが通らない  -> 「runtime生成はU#で不可」
        ///  - 通るが再生されない    -> 「生成はできるがロードで弾かれる」
        ///  - 通って再生される      -> ★上振れ。設計を更新できる（付録C C-U1）
        /// </summary>
        public void ProbeRuntimeUrl()
        {
            Log("runtime VRCUrl probe: 下記コメント行を外して再検証してください");
            // VRCUrl runtime = new VRCUrl("https://example.com/test.mp4");
            // if (backend != null) backend.LoadAndPlay(runtime);
        }
    }
}
