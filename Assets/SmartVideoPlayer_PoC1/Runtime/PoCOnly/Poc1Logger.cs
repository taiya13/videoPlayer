using UdonSharp;
using UnityEngine;
using TMPro;

namespace SmartVideoPlayer.Poc1
{
    /// <summary>
    /// [PoC専用・破棄] 画面内ログ。VR内で結果を読めるようにするための簡易表示。
    /// 本実装では Toast / 正式ログに置き換える。
    /// </summary>
    public class Poc1Logger : UdonSharpBehaviour
    {
        [SerializeField] private TextMeshProUGUI target;
        [SerializeField] private int maxLines = 20;

        private string[] _lines;
        private int _count;

        void Start()
        {
            _lines = new string[maxLines];
            _count = 0;
            if (target != null) target.text = "";
        }

        public void Append(string s)
        {
            if (_lines == null) { _lines = new string[maxLines]; _count = 0; }

            if (_count < maxLines)
            {
                _lines[_count] = s;
                _count++;
            }
            else
            {
                for (int i = 1; i < maxLines; i++) _lines[i - 1] = _lines[i];
                _lines[maxLines - 1] = s;
            }
            Render();
        }

        private void Render()
        {
            if (target == null) return;
            string outp = "";
            for (int i = 0; i < _count; i++) outp = outp + _lines[i] + "\n";
            target.text = outp;
        }
    }
}
