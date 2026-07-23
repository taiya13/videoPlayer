using UdonSharp;
using UnityEngine;
using TMPro;

namespace SmartVideoPlayer.Poc1
{
    /// <summary>
    /// [PoC専用・破棄] 1枚のカード。videoId を保持し、押下で Controller に videoId を送る。
    /// 本実装 VideoCard の種（プーリング/サムネ等は本実装で作る）。
    /// </summary>
    public class Poc1Card : UdonSharpBehaviour
    {
        [SerializeField] private TextMeshProUGUI label;

        private Poc1Controller _controller;
        private string _videoId;
        private bool _bound;

        public void Setup(string videoId, string title, Poc1Controller controller)
        {
            _videoId = videoId;
            _controller = controller;
            _bound = true;
            if (label != null) label.text = title;
            gameObject.SetActive(true);
        }

        public void Hide()
        {
            _bound = false;
            gameObject.SetActive(false);
        }

        /// <summary>UI Button の OnClick(Udon) から SendCustomEvent で呼ばれる。</summary>
        public void OnCardPressed()
        {
            if (_bound && _controller != null) _controller.OnCardClicked(_videoId);
        }
    }
}
