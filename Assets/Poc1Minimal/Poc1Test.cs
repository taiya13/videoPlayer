using UdonSharp;
using UnityEngine;

// PoC-1 診断版（依存を極限まで削減）
// 使う名前空間は UnityEngine と UdonSharp だけ。TMPro・動画・VRCUrl を一切使わない。
// これでも "Unable to find valid U# program asset" が出るなら、原因はスクリプトではなく
// UdonSharp/プロジェクト側（コンパイルエラー or UdonSharp本体の状態）。
public class Poc1Test : UdonSharpBehaviour
{
    void Start()
    {
        // 配列は Start 内のローカルで生成（フィールド初期化子の非対応リスクも回避）
        string[] catalog = new string[] { "VID_A", "VID_B", "VID_C" };
        string[] display = new string[] { "VID_A", "VID_B", "VID_C", "VID_X" };

        Debug.Log("[PoC1] start. catalog=" + catalog.Length + " display=" + display.Length);

        int ok = 0, ng = 0;
        for (int i = 0; i < display.Length; i++)
        {
            int idx = ResolveIndex(catalog, display[i]);
            if (idx >= 0) { ok++; Debug.Log("[PoC1] " + display[i] + " -> index " + idx); }
            else { ng++; Debug.Log("[PoC1] " + display[i] + " -> NOT FOUND (再生不可)"); }
        }
        Debug.Log("[PoC1] self-test resolved=" + ok + " notFound=" + ng + "  (期待: 3 / 1)");
    }

    private int ResolveIndex(string[] catalog, string id)
    {
        if (string.IsNullOrEmpty(id)) return -1;
        for (int i = 0; i < catalog.Length; i++)
            if (catalog[i] == id) return i;
        return -1;
    }
}
