using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.SDK3.Components.Video;
using VRC.SDK3.Video.Components.Base;

// =====================================================================
// PoC-1 : PlayableRef / DisplayMeta 分離の検証（単一スクリプト・最小構成）
//
// 証明すること:
//   DisplayMeta(videoIdのみ・URLを持たない) と baked VRCUrl[](再生実体) を
//   分離しても、videoId -> index -> VRCUrl の解決で正常に動画を再生できる。
//   カタログ未登録ID(VID_X)は必ず「再生不可」と判定される。
//
// UdonSharp互換性のための方針:
//   - namespace なし / 1ファイル1クラス / ファイル名=クラス名 (Poc1Main)
//   - Editor拡張なし / TMProなし / DataDictionaryなし / switchなし
//   - public フィールド + 基本型配列 + for ループ + Debug.Log のみ
//   - 動画プレイヤーは基底型 BaseVRCVideoPlayer で参照 (Unity/AVPro両対応)
// =====================================================================
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class Poc1Main : UdonSharpBehaviour
{
    [Header("== カタログ(再生実体) : エディタでURLを入力 ==")]
    [Tooltip("再生できる実体。実行時に文字列から生成できないため、必ずエディタで入力する")]
    public VRCUrl[] catalogUrls;

    [Tooltip("catalogUrls と同順・同数の videoId")]
    public string[] catalogVideoIds = new string[] { "VID_A", "VID_B", "VID_C" };

    [Header("== 表示メタ(DL相当・URLを持たない) ==")]
    [Tooltip("VID_X はカタログ未登録 = 再生不可分岐の確認用")]
    public string[] displayVideoIds = new string[] { "VID_A", "VID_B", "VID_C", "VID_X" };
    public string[] displayTitles = new string[] { "Test A", "Test B", "Test C", "Mishuuroku X" };

    [Header("== 参照(任意) ==")]
    [Tooltip("VRCUnityVideoPlayer または VRCAVProVideoPlayer をドラッグ。未設定なら解決テストのみ実行")]
    public BaseVRCVideoPlayer videoPlayer;

    [Tooltip("画面内ログ(任意)。uGUIのTextをドラッグ。未設定ならConsoleのみ")]
    public Text logText;

    private int cursor = 0;
    private float loadStartTime = 0f;
    private bool timing = false;

    void Start()
    {
        Log("==== PoC-1 start ====");
        Log("catalog: urls=" + CountUrls() + " ids=" + CountStrings(catalogVideoIds)
            + " / display: " + CountStrings(displayVideoIds));

        if (CountUrls() != CountStrings(catalogVideoIds))
        {
            Log("WARN: catalogUrls と catalogVideoIds の数が一致していません");
        }

        RunSelfTest();
        Log("このオブジェクトをクリック(Interact)すると表示メタを順に再生します");
    }

    // 再生を伴わない解決テスト。URL未設定・videoPlayer未設定でも動く。
    public void RunSelfTest()
    {
        Log("---- resolve self-test ----");
        int found = 0;
        int notFound = 0;
        int n = CountStrings(displayVideoIds);
        for (int i = 0; i < n; i++)
        {
            string id = displayVideoIds[i];
            int idx = ResolveIndex(id);
            if (idx >= 0)
            {
                found = found + 1;
                Log("  " + id + " -> index " + idx);
            }
            else
            {
                notFound = notFound + 1;
                Log("  " + id + " -> NOT FOUND (saisei fuka)");
            }
        }
        Log("self-test: resolved=" + found + " notFound=" + notFound + " (kitai: 3 / 1)");
    }

    // クリックするたびに表示メタを1件ずつ処理(A -> B -> C -> X -> A ...)
    public override void Interact()
    {
        int n = CountStrings(displayVideoIds);
        if (n == 0) return;
        if (cursor >= n) cursor = 0;

        string id = displayVideoIds[cursor];
        string title = id;
        if (cursor < CountStrings(displayTitles)) title = displayTitles[cursor];
        cursor = cursor + 1;

        Log("click: " + title + " (" + id + ")");

        int idx = ResolveIndex(id);
        if (idx < 0)
        {
            Log("NOT in catalog -> saisei fuka (you-harituke) [soutei doori]");
            return;
        }

        Log("resolve OK -> index " + idx);

        if (videoPlayer == null)
        {
            Log("(videoPlayer mi-wariate: saisei skip)");
            return;
        }
        if (idx >= CountUrls())
        {
            Log("(URL mi-nyuuryoku: saisei skip)");
            return;
        }

        loadStartTime = Time.time;
        timing = true;
        Log("PlayURL index " + idx);
        videoPlayer.PlayURL(catalogUrls[idx]);
    }

    // videoId -> index。見つからなければ -1 (= カタログ外 = 再生不可)
    private int ResolveIndex(string videoId)
    {
        if (videoId == null) return -1;
        if (videoId.Length == 0) return -1;
        int n = CountStrings(catalogVideoIds);
        for (int i = 0; i < n; i++)
        {
            if (catalogVideoIds[i] == videoId) return i;
        }
        return -1;
    }

    // ---- video events (同じGameObjectのVideoPlayerからは自動で届く。
    //      別GameObjectに置く場合はREADMEの手順で問題なし: 本PoCは同一GO推奨) ----

    public override void OnVideoReady()
    {
        Log("OnVideoReady");
    }

    public override void OnVideoStart()
    {
        if (timing)
        {
            float elapsed = Time.time - loadStartTime;
            int ms = (int)(elapsed * 1000f);
            timing = false;
            Log("VideoStart! elapsed=" + ms + "ms <<< SAISEI SEIKOU");
        }
        else
        {
            Log("VideoStart");
        }
    }

    public override void OnVideoEnd()
    {
        Log("OnVideoEnd");
    }

    public override void OnVideoError(VideoError videoError)
    {
        timing = false;
        Log("VideoError: " + VideoErrorName(videoError));
    }

    // ---- helpers ----

    private string VideoErrorName(VideoError e)
    {
        if (e == VideoError.InvalidURL) return "InvalidURL";
        if (e == VideoError.AccessDenied) return "AccessDenied (Untrusted URL settei?)";
        if (e == VideoError.PlayerError) return "PlayerError";
        if (e == VideoError.RateLimited) return "RateLimited (5byou cooldown)";
        return "Unknown";
    }

    private int CountUrls()
    {
        if (catalogUrls == null) return 0;
        return catalogUrls.Length;
    }

    private int CountStrings(string[] a)
    {
        if (a == null) return 0;
        return a.Length;
    }

    private void Log(string message)
    {
        Debug.Log("[PoC1] " + message);
        if (logText != null)
        {
            logText.text = logText.text + message + "\n";
        }
    }
}
