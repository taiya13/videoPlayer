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
//   DisplayMeta(videoIdのみ) と baked VRCUrl[](再生実体) を分離しても、
//   videoId -> index -> VRCUrl の解決で正常に動画を再生できる。
//   カタログ未登録ID(VID_X)は必ず「再生不可」と判定される。
//
// ★重要な設置ルール（v3で追加）:
//   このスクリプトは「動画プレイヤー(VRC AVPro/Unity Video)と同じGameObject」に
//   置くこと。動画イベント(OnVideoStart等)は同一GameObjectにしか届かないため。
//   さらに、そのGameObjectには Collider が必要（Interactのため。Cubeなら標準装備）。
//
// ★状態を "色" で報告（画面/音/ログが無くても結果が分かるように）:
//   灰 = 待機 / 青 = 再生要求中 / 緑 = 再生開始成功 / 赤 = 再生エラー
//   黄 = カタログ未登録(再生不可) / 白 = 解決OKだが再生条件不足(URL/Player未設定)
// =====================================================================
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class Poc1Main : UdonSharpBehaviour
{
    [Header("== カタログ(再生実体) : エディタでURLを入力 ==")]
    public VRCUrl[] catalogUrls;
    public string[] catalogVideoIds = new string[] { "VID_A", "VID_B", "VID_C" };

    [Header("== 表示メタ(DL相当・URLを持たない) ==")]
    public string[] displayVideoIds = new string[] { "VID_A", "VID_B", "VID_C", "VID_X" };
    public string[] displayTitles = new string[] { "Test A", "Test B", "Test C", "Mishuuroku X" };

    [Header("== 参照(任意) ==")]
    public BaseVRCVideoPlayer videoPlayer;
    public Text logText;

    private int cursor = 0;
    private float loadStartTime = 0f;
    private bool timing = false;
    private Renderer rend;

    void Start()
    {
        rend = GetComponent<Renderer>();
        SetColor(Color.gray); // 待機

        Log("==== PoC-1 start ====");
        Log("catalog: urls=" + CountUrls() + " ids=" + CountStrings(catalogVideoIds)
            + " / display: " + CountStrings(displayVideoIds));
        RunSelfTest();
        Log("Cubeをクリック(Interact)すると表示メタを順に再生。結果は色で確認:");
        Log("  aoi=saisei-youkyuu midori=seikou aka=error kiiro=misaisei-fuka");
    }

    public void RunSelfTest()
    {
        Log("---- resolve self-test ----");
        int found = 0;
        int notFound = 0;
        int n = CountStrings(displayVideoIds);
        for (int i = 0; i < n; i++)
        {
            int idx = ResolveIndex(displayVideoIds[i]);
            if (idx >= 0) { found = found + 1; Log("  " + displayVideoIds[i] + " -> index " + idx); }
            else { notFound = notFound + 1; Log("  " + displayVideoIds[i] + " -> NOT FOUND"); }
        }
        Log("self-test: resolved=" + found + " notFound=" + notFound + " (kitai: 3 / 1)");
    }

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
            SetColor(Color.yellow); // カタログ未登録 = 再生不可
            Log("NOT in catalog -> saisei fuka (soutei doori)");
            return;
        }

        Log("resolve OK -> index " + idx);

        if (videoPlayer == null || idx >= CountUrls())
        {
            SetColor(Color.white); // 解決はできたが再生条件不足
            Log("(videoPlayer mi-wariate or URL mi-nyuuryoku: saisei skip)");
            return;
        }

        SetColor(Color.blue); // 再生要求中
        loadStartTime = Time.time;
        timing = true;
        Log("PlayURL index " + idx);
        videoPlayer.PlayURL(catalogUrls[idx]);
    }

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

    // ---- video events（このスクリプトと同じGameObjectのプレイヤーからのみ届く）----

    public override void OnVideoReady()
    {
        Log("OnVideoReady");
    }

    public override void OnVideoStart()
    {
        SetColor(Color.green); // 再生開始成功
        if (timing)
        {
            int ms = (int)((Time.time - loadStartTime) * 1000f);
            timing = false;
            Log("VideoStart! elapsed=" + ms + "ms <<< SAISEI SEIKOU");
        }
        else { Log("VideoStart"); }
    }

    public override void OnVideoEnd() { Log("OnVideoEnd"); }

    public override void OnVideoError(VideoError videoError)
    {
        SetColor(Color.red); // エラー
        timing = false;
        Log("VideoError: " + VideoErrorName(videoError));
    }

    // ---- helpers ----

    private void SetColor(Color c)
    {
        if (rend != null) rend.material.color = c;
    }

    private string VideoErrorName(VideoError e)
    {
        if (e == VideoError.InvalidURL) return "InvalidURL";
        if (e == VideoError.AccessDenied) return "AccessDenied (Untrusted URL settei?)";
        if (e == VideoError.PlayerError) return "PlayerError";
        if (e == VideoError.RateLimited) return "RateLimited (5byou cooldown)";
        return "Unknown";
    }

    private int CountUrls() { if (catalogUrls == null) return 0; return catalogUrls.Length; }
    private int CountStrings(string[] a) { if (a == null) return 0; return a.Length; }

    private void Log(string message)
    {
        Debug.Log("[PoC1] " + message);
        if (logText != null) logText.text = logText.text + message + "\n";
    }
}
