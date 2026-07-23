using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.SDK3.Video.Components.Base;
using VRC.SDK3.Components.Video;

namespace SmartVideoPlayer.Poc1
{
    /// <summary>
    /// [一部流用] 本実装 BackendAdapter の種。
    /// 上位(Controller)は VideoPlayer に直接触れず、この Backend 越しにのみ操作する（依存の一点集約）。
    /// 動画エンジンは基底型 BaseVRCVideoPlayer で保持するため、Unity/AVPro を差し替えても上位は無改変。
    ///
    /// 【設置ルール】このスクリプトは VideoPlayer コンポーネント（VRCUnityVideoPlayer 等）と
    /// 同じ GameObject に置くこと。動画イベント(OnVideoStart 等)は同一 GameObject の UdonBehaviour に届く。
    /// </summary>
    public class Poc1VideoBackend : UdonSharpBehaviour
    {
        [Tooltip("Unity/AVPro どちらでも可。基底型で受ける")]
        [SerializeField] private BaseVRCVideoPlayer videoPlayer;

        [Tooltip("通知先（ログ・計測・状態遷移）。BackendはUIやロジックを知らず、listenerに投げるだけ")]
        [SerializeField] private Poc1Controller listener;

        private float _loadStartTime = -1f;
        private bool _timing;

        /// <summary>唯一の再生入口。上位はこれだけを呼ぶ。</summary>
        public void LoadAndPlay(VRCUrl url)
        {
            if (videoPlayer == null)
            {
                Notify(true, "videoPlayer reference is null");
                return;
            }
            _loadStartTime = Time.time;
            _timing = true;
            Notify(false, "LoadURL called");
            videoPlayer.LoadURL(url); // Ready後に自動再生
        }

        public void StopPlayback()
        {
            if (videoPlayer != null) videoPlayer.Stop();
        }

        public bool IsPlaying()
        {
            return videoPlayer != null && videoPlayer.IsPlaying;
        }

        // ---------- VideoPlayer events（同一 GameObject に届く）----------

        public override void OnVideoReady()
        {
            Notify(false, "OnVideoReady");
        }

        public override void OnVideoStart()
        {
            float elapsed = _timing ? (Time.time - _loadStartTime) : -1f;
            _timing = false;
            if (listener != null) listener.OnBackendStarted(elapsed);
        }

        public override void OnVideoEnd()
        {
            Notify(false, "OnVideoEnd");
        }

        public override void OnVideoError(VideoError videoError)
        {
            _timing = false;
            Notify(true, "OnVideoError: " + ErrToStr(videoError));
        }

        public override void OnVideoLoop()  { Notify(false, "OnVideoLoop"); }
        public override void OnVideoPause() { Notify(false, "OnVideoPause"); }
        public override void OnVideoPlay()  { Notify(false, "OnVideoPlay"); }

        // ---------- helpers ----------

        private void Notify(bool isError, string msg)
        {
            if (listener == null) { Debug.Log("[PoC1] backend(no listener): " + msg); return; }
            if (isError) listener.OnBackendError(msg);
            else listener.OnBackendLog(msg);
        }

        // enum.ToString() は Udon で不安定なため switch で文字列化
        private string ErrToStr(VideoError e)
        {
            switch (e)
            {
                case VideoError.Unknown:     return "Unknown";
                case VideoError.InvalidURL:  return "InvalidURL";
                case VideoError.AccessDenied:return "AccessDenied";
                case VideoError.PlayerError: return "PlayerError";
                case VideoError.RateLimited: return "RateLimited";
                default:                     return "Other";
            }
        }
    }
}
