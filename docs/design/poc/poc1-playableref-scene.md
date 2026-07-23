# PoC-1 検証シーン設計: PlayableRef / DisplayMeta 分離

> 親: [phase0-poc.md](../phase0-poc.md) の **PoC-1（★最優先 P0）**
> 目的: **実装ではなく、設計の根幹がVRChat/UdonSharp上で成立することの確認**
> ステータス: **シーン設計 v0.1（実装前）** — 本書のコードは「設計スケッチ」で、実装は検証時に行う

---

## 0. このシーンで証明すること（1文）

> **「表示用メタ（DisplayMeta, videoIdのみ・再生URLを持たない）」と「再生実体（baked `VRCUrl[]`）」を分離しても、実行時に `videoId → index` を解決して正しい動画を再生できる。** そして、カタログに無いIDは「再生不可（貼り付け誘導）」と正しく判定できる。

これが成立すれば、§0.2(C1) を前提とした発見系・共有体験の設計が有効であると確認できる。

---

## 1. 検証の構成（A=主 / B=確認）

| 区分 | 目的 | 必須度 | 内容 |
|------|------|:---:|------|
| **検証A: 分離の成立** | 設計の根幹（＝本PoCの主目的） | **必須** | メタ(JSON)のvideoId → baked index 解決 → 再生。未収録IDの分岐も確認 |
| **検証B: 制約プローブ** | C1の制約を実測（成功条件の「実測が取れている」を満たす） | 推奨 | runtime `VRCUrl` 生成の可否 / `VRCUrlInputField` 貼付再生 / `VRCUrl.Get()` 可否 |

> **スコープ厳守**: 本シーンは `VRCStringDownloader`（ネット取得）を**使わない**。DisplayMeta は**シーンに埋め込んだJSON文字列**を `VRCJson` でパースする。ネット取得は PoC-6 の関心事であり、ここで混ぜると切り分けができなくなるため。

---

## 2. Unityシーン構成 / GameObject一覧

### 2.1 シーン
- ファイル: `PoC1_PlayableRefSeparation.unity`（検証専用・使い捨て）
- VRChat必須: Scene Descriptor（VRCWorld）, Spawn, ライト等の最小ワールド要素。
- 検証は必ず **Build & Test（実クライアント）** で行う（エディタ再生ではURL解決等が正しく再現されない）。

### 2.2 ヒエラルキー

```
PoC1_Scene
├─ [_World]                     … VRCSceneDescriptor / Spawn / Light（VRChat最小要素）
├─ Core
│  ├─ CatalogStore             … PoC1_CatalogStore   （baked VRCUrl[] ＋ videoId[]）
│  ├─ MetaSource               … PoC1_MetaSource      （埋め込みDisplayMeta JSON）
│  └─ Controller               … PoC1_Controller      （配線・分岐・画面ログ）
├─ Playback
│  ├─ VideoPlayer              … VRCUnityVideoPlayer ＋ PoC1_PlaybackTest
│  ├─ Screen                   … Quad ＋ RenderTexture マテリアル（映像表示）
│  └─ AudioSource              … 音声出力
└─ UI  (World-Space Canvas)
   ├─ CardList                 … Vertical Layout Group（カードを縦並び）
   │  ├─ Card_0 … Card_4       … Button ＋ TMP_Text ＋ PoC1_Card（固定5枚・プールしない）
   ├─ StatusText               … TMP_Text（画面内ログ＝VRで見える）
   └─ Probe  (検証B・任意)
      ├─ UrlInput              … VRCUrlInputField
      ├─ Btn_PlayPasted        … Button →「貼付URLを再生」
      ├─ Btn_TryRuntimeUrl     … Button →「runtime生成URLを試す」
      └─ Btn_TestGet           … Button →「.Get() 可否を試す」
```

### 2.3 GameObject一覧（役割）

| GameObject | コンポーネント | 役割 | 検証区分 |
|-----------|---------------|------|:---:|
| CatalogStore | PoC1_CatalogStore | 再生実体(baked URL)とID表、`videoId→index`解決 | A |
| MetaSource | PoC1_MetaSource | 埋め込みDisplayMeta JSONの保持・パース | A |
| Controller | PoC1_Controller | カード生成・クリック分岐・画面ログ | A |
| VideoPlayer | VRCUnityVideoPlayer + PoC1_PlaybackTest | 動画ロード・再生・イベント受信 | A/B |
| Screen / AudioSource | Renderer / AudioSource | 映像・音声出力（再生成功の目視確認） | A |
| Card_0..4 | Button + TMP + PoC1_Card | 1枚=1メタ項目。クリックでvideoId送出 | A |
| StatusText | TMP_Text | 画面内ログ（VR内で結果を読む） | A/B |
| UrlInput / Btn_* | VRCUrlInputField / Button | 制約プローブ用 | B |

> **最小化の判断**: カードは**固定5枚を直置き**（プーリング/Instantiateはしない＝それは性能PoCの範囲）。メタが5件を超えても本PoCの証明には影響しない。

---

## 3. 必要なUdonSharpスクリプト一覧

| スクリプト | 責務 | 本実装の対応 | 流用可否 |
|-----------|------|-------------|:---:|
| `PoC1_CatalogStore` | baked `VRCUrl[]`＋`videoId[]` 管理、`ResolveIndex`/`GetUrl` | `CatalogService` の中核 | **流用** |
| `PoC1_MetaSource` | 埋め込みJSONを`VRCJson`でパースしメタ提供 | メタ取り込み（`RecommendService`/`CatalogService`） | 一部流用（パース手順） |
| `PoC1_PlaybackTest` | VideoPlayerのLoad/再生・イベント受信 | `BackendAdapter` の種 | 一部流用（イベント配線） |
| `PoC1_Controller` | メタ→カード束縛、クリック分岐、ログ | `AppController` の配線思想 | 思想のみ流用 |
| `PoC1_Card` | 1カード（videoId保持・クリック送出） | `VideoCard` の種 | 一部流用 |
| `PoC1_ConstraintProbe`（任意/B） | runtime VRCUrl・貼付・`.Get()`の実測 | 検証専用 | **破棄** |

計 **5〜6 スクリプト**（Bを除けば5）。いずれも数十行規模の最小実装を想定。

---

## 4. クラス構成（設計スケッチ）

> 下記は**シグネチャと意図のみ**の設計スケッチ。実装は検証時。UdonSharpの制約（generics/interface無し・`DataDictionary`使用）に沿う。

### 4.1 `PoC1_CatalogStore`（★最重要・流用コア）

```csharp
public class PoC1_CatalogStore : UdonSharpBehaviour
{
    [SerializeField] private VRCUrl[] catalogUrls;     // 再生実体（baked・Inspectorで設定）
    [SerializeField] private string[] catalogVideoIds; // 並行配列（同順・同数）
    private DataDictionary idToIndex;                  // videoId(string) -> index(int)

    void Start()
    {
        // 1) 長さ不一致を検査してログ（運用ミスの早期検知）
        // 2) idToIndex を構築： for i in ids: idToIndex[ids[i]] = i
    }

    // 見つからなければ -1（＝カタログ外＝再生不可）
    public int ResolveIndex(string videoId) { /* TryGetValue → index or -1 */ return -1; }

    public VRCUrl GetUrl(int index) { return catalogUrls[index]; }
    public int Count { get { return catalogUrls.Length; } }
}
```

### 4.2 `PoC1_MetaSource`（DisplayMeta＝"ダウンロード相当"を埋め込みで再現）

```csharp
public class PoC1_MetaSource : UdonSharpBehaviour
{
    [TextArea(5,20)]
    [SerializeField] private string metaJson;  // §7のJSONを貼る（videoIdのみ・URLを持たない）
    private DataList items;                     // パース結果

    void Start()
    {
        // VRCJson.TryDeserializeFromJson(metaJson, out token) → token.DataDictionary["items"].DataList
    }

    public int Count { get { return items != null ? items.Count : 0; } }
    public string GetVideoId(int i) { /* items[i]["videoId"].String */ return ""; }
    public string GetTitle(int i)   { /* items[i]["title"].String   */ return ""; }
}
```

### 4.3 `PoC1_PlaybackTest`（BackendAdapterの種）

```csharp
public class PoC1_PlaybackTest : UdonSharpBehaviour
{
    [SerializeField] private VRCUnityVideoPlayer videoPlayer; // AVProでも可（切替検証も歓迎）
    [SerializeField] private PoC1_Controller controller;      // ログ用

    public void PlayUrl(VRCUrl url) { videoPlayer.LoadURL(url); } // ロード→Ready→自動Play

    public override void OnVideoReady() { /* controller.Log("VideoReady") */ }
    public override void OnVideoStart() { /* controller.Log("VideoStart 再生開始") */ }
    public override void OnVideoEnd()   { /* controller.Log("VideoEnd") */ }
    public override void OnVideoError(VideoError e) { /* controller.Log("VideoError: "+e) */ }
}
```

### 4.4 `PoC1_Controller`（配線・分岐・ログ）

```csharp
public class PoC1_Controller : UdonSharpBehaviour
{
    [SerializeField] private PoC1_CatalogStore catalog;
    [SerializeField] private PoC1_MetaSource meta;
    [SerializeField] private PoC1_PlaybackTest playback;
    [SerializeField] private PoC1_Card[] cards;          // 固定5枚
    [SerializeField] private TMPro.TextMeshProUGUI statusText;

    void Start()
    {
        // カードにメタを束縛： for i in cards: cards[i].Setup(meta.GetVideoId(i), meta.GetTitle(i))
        //   ＝「DisplayMetaでUIを作る」ことの確認
    }

    // カードクリックの入口（分離の核心分岐）
    public void OnCardClicked(string videoId)
    {
        int idx = catalog.ResolveIndex(videoId);
        if (idx >= 0) { Log("resolve OK: "+videoId+" -> index "+idx); playback.PlayUrl(catalog.GetUrl(idx)); }
        else          { Log("NOT in catalog: "+videoId+" → 要ユーザー貼付（想定どおりの分岐）"); }
    }

    public void Log(string s) { /* Debug.Log("[PoC1] "+s); statusText.text += 行追加 */ }
}
```

### 4.5 `PoC1_Card`（VideoCardの種）

```csharp
public class PoC1_Card : UdonSharpBehaviour
{
    [SerializeField] private PoC1_Controller controller;
    [SerializeField] private TMPro.TextMeshProUGUI label;
    private string videoId;

    public void Setup(string id, string title) { videoId = id; label.text = title; }

    // UI Button の onClick(Udonイベント) から SendCustomEvent で呼ばれる
    public void OnClick() { controller.OnCardClicked(videoId); }
}
```

### 4.6 `PoC1_ConstraintProbe`（検証B・任意・破棄）

```csharp
public class PoC1_ConstraintProbe : UdonSharpBehaviour
{
    [SerializeField] private VRCUrlInputField urlInput;
    [SerializeField] private PoC1_PlaybackTest playback;
    [SerializeField] private VRCUrl bakedSample;   // Inspector設定の既知URL
    [SerializeField] private PoC1_Controller ctl;  // ログ用

    // B-1 貼付URLは再生できるか（できる想定）
    public void PlayPasted() { VRCUrl u = urlInput.GetUrl(); playback.PlayUrl(u); /* Log */ }

    // B-2 runtime生成URLは再生できるか（ブロック想定）※ new VRCUrl(str) がU#で通るかも実測
    public void TryRuntimeUrl() { /* 可能なら生成→PlayUrl→ブロック有無をLog */ }

    // B-3 .Get() は読めるか（bakedと貼付の両方で試す）
    public void TestGet() { /* bakedSample.Get() / urlInput.GetUrl().Get() をtry→結果Log */ }
}
```

---

## 5. Inspector設定項目

| コンポーネント | フィールド | 設定内容 |
|---------------|-----------|---------|
| PoC1_CatalogStore | `catalogUrls` | 短い動作確認用URLを **3本**（例: 30秒程度の安定した動画）。要素順を固定 |
| | `catalogVideoIds` | `["VID_A","VID_B","VID_C"]`（`catalogUrls` と**同順・同数**） |
| PoC1_MetaSource | `metaJson` | §7 のJSONを貼付（`VID_X` を意図的に含む＝カタログ未収録） |
| PoC1_PlaybackTest | `videoPlayer` | VideoPlayerオブジェクト参照。VideoPlayerの **Event Target を PoC1_PlaybackTest** に設定 |
| | `controller` | Controller参照 |
| PoC1_Controller | `catalog/meta/playback` | 各参照 |
| | `cards` | Card_0..4 を配列に登録 |
| | `statusText` | StatusText参照 |
| PoC1_Card ×5 | `controller` | Controller参照 |
| | `label` | 各カードのTMP_Text |
| Card Button(UI) | OnClick(Udon) | 対象= 各 PoC1_Card、実行= `OnClick`（SendCustomEvent） |
| PoC1_ConstraintProbe | `urlInput/playback/bakedSample/ctl` | 各参照＋既知URL |

> **重要な設定注意**: VideoPlayer（`VRCUnityVideoPlayer`/`VRCAVProVideoPlayer`）の **イベント送信先(Event Target)** を `PoC1_PlaybackTest` にしないと `OnVideoStart/End/Error` が飛んでこない。

---

## 6. VRCUrl配列の管理方法

- **原則**: `VRCUrl` は**エディタ時にInspectorで文字列を入力**して確定する（実行時に文字列から生成できない＝C1）。よって「再生できるのは baked された `catalogUrls` のみ」。
- **並行配列方式**: `catalogUrls[]`（再生実体）と `catalogVideoIds[]`（対応ID）を**同順・同数**で持つ。UdonSharpはカスタム`[Serializable]`クラス配列のInspector対応が弱いため、PoCでは**並行配列が最も確実**。
- **同期ズレ対策（PoC範囲）**: `Start()` で `catalogUrls.Length == catalogVideoIds.Length` を検査し、不一致なら `[PoC1] ERROR: array length mismatch` をログ＋処理停止。人為ミスを即検知する。
- **本実装での改善（メモ）**: 将来は **カスタムEditor** で「videoId ↔ VRCUrl のペア」をGUI編集し、内部は並行配列に保存する形にすると保守性が上がる（本PoCでは作らない）。

---

## 7. DisplayMeta テストデータ（埋め込みJSON）

`PoC1_MetaSource.metaJson` に貼る。**再生URLを一切含まない**（＝分離の証明）。`VID_X` はカタログ未収録で「貼付誘導」分岐の確認用。

```json
{
  "schemaVersion": 1,
  "items": [
    { "videoId": "VID_A", "title": "テストA（カタログ収録）", "channel": "Ch1", "durationSec": 30 },
    { "videoId": "VID_B", "title": "テストB（カタログ収録）", "channel": "Ch2", "durationSec": 45 },
    { "videoId": "VID_C", "title": "テストC（カタログ収録）", "channel": "Ch1", "durationSec": 20 },
    { "videoId": "VID_X", "title": "未収録X（貼付誘導の確認）", "channel": "Ch9", "durationSec": 60 }
  ]
}
```

- `VID_A/B/C` … `catalogVideoIds` に存在 → **再生成功**を期待。
- `VID_X` … カタログに無い → **「再生不可（貼付誘導）」ログ**を期待。
- メタには `title/channel/durationSec` はあるが **URLが無い**点が肝（メタだけでは再生できず、bakedと突合して初めて再生できる＝分離の本質）。

---

## 8. videoId→index 変換方法

1. `Start()` で `DataDictionary idToIndex` を構築:
   `for (i=0..ids.Length-1) idToIndex.SetValue(ids[i], i);`
2. 解決:
   `if (idToIndex.TryGetValue(videoId, TokenType.Int, out DataToken t)) return t.Int; else return -1;`
3. **規約**: 戻り値 `-1` = 「カタログ外＝再生不可」。呼び出し側はこれで分岐する。
4. 代替（辞書が使えない等の保険）: `catalogVideoIds` を線形探索。件数が少ないPoCでは実用上問題なし。

> `DataDictionary` には **index(int) のみ**を格納し、`VRCUrl` は配列側に残す（`VRCUrl`をトークン値として持たない）。これで型の相性問題を回避しつつ、本実装にもそのまま流用できる。

---

## 9. UI構成

- **World-Space Canvas**（VRのレーザーポインタで押せるサイズ・当たり判定）。
- **CardList**: Vertical Layout Group にカード5枚。各カード = `Button` ＋ `TMP_Text(title)`。クリックで `PoC1_Card.OnClick`。
- **StatusText**: 画面内ログ。**VR内で結果を読める**ようにする（PC logを都度見るのは非現実的）。直近N行を表示。
- **Screen ＋ AudioSource**: 再生成功を**目と耳で確認**（映像が出て音が鳴る＝成功の最終証拠）。
- **Probe領域（B・任意）**: `VRCUrlInputField` ＋ 3ボタン（貼付再生 / runtime生成 / .Get()）。

```
┌───────────────── UI (World Space) ─────────────────┐
│  ▶ Screen（映像）           StatusText（画面内ログ）│
│                             [PoC1] resolve OK ...   │
│  ── Cards ──                [PoC1] VideoStart ...   │
│  [ テストA（収録） ]                                 │
│  [ テストB（収録） ]        ── Probe(任意) ──         │
│  [ テストC（収録） ]        [URL入力____] (貼付再生)  │
│  [ 未収録X（誘導） ]        (runtime生成) (.Get試験) │
└─────────────────────────────────────────────────────┘
```

---

## 10. シーケンス図（ボタン押下 → 再生）

```mermaid
sequenceDiagram
  participant U as ユーザー
  participant Btn as Card Button(UI)
  participant Card as PoC1_Card
  participant Ctl as PoC1_Controller
  participant Cat as PoC1_CatalogStore
  participant Play as PoC1_PlaybackTest
  participant VP as VRCVideoPlayer

  U->>Btn: クリック
  Btn->>Card: OnClick (SendCustomEvent)
  Card->>Ctl: OnCardClicked(videoId)
  Ctl->>Cat: ResolveIndex(videoId)
  alt カタログに存在 (index >= 0)
    Cat-->>Ctl: index
    Ctl->>Ctl: Log("resolve OK: videoId -> index")
    Ctl->>Play: PlayUrl(Cat.GetUrl(index))
    Play->>VP: LoadURL(bakedUrl)
    VP-->>Play: OnVideoReady → (自動)Play
    VP-->>Play: OnVideoStart
    Play->>Ctl: Log("VideoStart 再生開始") ＝成功
  else カタログに無い (index == -1)
    Cat-->>Ctl: -1
    Ctl->>Ctl: Log("NOT in catalog → 要貼付") ＝分岐確認
  end
  opt 再生失敗
    VP-->>Play: OnVideoError(e)
    Play->>Ctl: Log("VideoError: e")
  end
```

---

## 11. ログ出力内容

すべて `[PoC1]` プレフィックス。**PC log（Debug.Log）と画面内StatusTextの両方**へ出す。

| タイミング | ログ例 | 何を確認するか |
|-----------|-------|---------------|
| Start（Catalog） | `[PoC1] catalog built: 3 urls / 3 ids` or `ERROR: length mismatch` | 並行配列の整合 |
| Start（Meta） | `[PoC1] meta parsed: 4 items` or `ERROR: json parse failed` | JSONパース成立 |
| Start（束縛） | `[PoC1] card[i] = VID_A / テストA` | メタ→UI束縛 |
| クリック | `[PoC1] click: VID_A` | 入口到達 |
| 解決成功 | `[PoC1] resolve OK: VID_A -> index 0` | **videoId→index成立** |
| 解決失敗 | `[PoC1] NOT in catalog: VID_X → 要貼付` | **未収録分岐成立** |
| 再生 | `[PoC1] LoadURL(index 0)` → `VideoReady` → `VideoStart 再生開始` | **baked再生成立** |
| エラー | `[PoC1] VideoError: <code>` | 失敗要因の記録 |
| B-1 貼付 | `[PoC1][B] paste play: started / error` | 貼付URLの可否 |
| B-2 runtime | `[PoC1][B] runtime VRCUrl: compiled? / blocked?` | **C1核心の実測** |
| B-3 Get | `[PoC1][B] baked.Get()="..."／input.Get()=readable?` | `.Get()`可否の実測 |

> 併せて記録: 解決したindex、`GetUrl(index)` が指すURL（`.Get()`が読めれば文字列も）、再生開始までの体感時間。

---

## 12. 成功条件・失敗条件

### 成功条件（検証A＝主）
- ✅ `VID_A/B/C` クリックで **`resolve OK` → `VideoStart`** となり、**画面に映像が出て音が鳴る**。
- ✅ `VID_X` クリックで **`NOT in catalog → 要貼付`** が出る（誤って再生しない）。
- ✅ メタ(JSON, URL無し)だけからUIが作られ、**再生はbakedとの突合で成立**している（＝分離が機能）。

### 成功条件（検証B＝確認）
- ✅ runtime `VRCUrl` 生成・再生の可否が**実測できた**（ブロックされる想定。もし再生できたら"上振れ"）。
- ✅ `VRCUrlInputField` 貼付URLは再生できる。
- ✅ `VRCUrl.Get()` の可否が判明した。

### 失敗条件（いずれかで A 失敗 → 代替へ）
- ❌ baked `catalogUrls[index]` が実行時index指定で再生できない。
- ❌ `videoId→index` 解決が機能しない（DataDictionary/線形どちらでも不可）。
- ❌ 未収録IDが検出できず、誤再生やクラッシュが起きる。
- ❌ JSONパースが実用にならない（Aの主眼ではないが、メタ供給が破綻）。

### 失敗時の分岐（[phase0-poc.md](../phase0-poc.md) PoC-1と対応）
- baked index 再生不可 → 発見系を「作者固定ボタン（メタ表示なし）」に縮小、任意再生は貼付のみ。
- runtime生成が可能だった → **設計を上振れ更新**（JSONのURL直接再生）。付録C C-U1 を改訂。

---

## 13. 検証B: 制約プローブ詳細（3テスト）

| ID | 操作 | 期待（想定） | 記録すべきこと |
|----|------|-------------|---------------|
| B-1 | UrlInputに実URLを貼り「貼付再生」 | 再生できる | 貼付runtime `VRCUrl` は再生可の裏取り |
| B-2 | 「runtime生成」ボタン | `new VRCUrl(str)` がU#でコンパイル不可、または再生ブロック | **どの層で止まるか**（コンパイル/ロード時）を明記 |
| B-3 | 「.Get()試験」ボタン | baked/貼付それぞれで読める/読めない | `.Get()` の実挙動（設計の同期・保存方針に影響） |

> B-2/B-3の結果は付録C（C-U1）へ反映。結果次第で「貼付URLの同期・保存が可能か」が変わり、共有体験（Phase2）の設計に波及する。

---

## 14. 検証後: 削除するコード vs 本実装へ流用するコード

| 対象 | 区分 | 理由・流用先 |
|------|------|------|
| `PoC1_CatalogStore` の `ResolveIndex` / `GetUrl` / `idToIndex`構築 / 並行配列＋長さ検査 | **流用** | `CatalogService` の中核ロジックそのもの |
| `videoId→index`（DataDictionary, -1規約） | **流用** | 本実装の解決規約として採用 |
| `PoC1_MetaSource` のJSON→メタ抽出手順 | **一部流用** | 供給源をStringDownloaderに差し替えれば `RecommendService`/メタ取込で再利用 |
| `PoC1_PlaybackTest` のVideoイベント配線（Ready/Start/End/Error） | **一部流用** | `BackendAdapter` のイベント橋渡しに転用 |
| Controllerの「クリック→解決→再生 or 貼付誘導」分岐の**思想** | **流用（思想）** | `AppController` のCommand分岐設計へ |
| 埋め込みテストJSON（`VID_X`含む） | **削除** | 本番はサーバー/カタログから供給 |
| ハードコードのテストURL・`bakedSample` | **削除** | 本番カタログに置換 |
| `PoC1_ConstraintProbe`（B一式） | **削除** | 制約実測専用。知見だけ付録Cへ残す |
| 画面内Logger（StatusTextへの追記） | **削除** | 本番は`Toast`/正式ログへ置換 |
| 固定5枚カード・PoC専用UIレイアウト | **削除** | 本番はプール対応の`VideoCard`/`ListPool`へ |
| `PoC1_` プレフィックスの配線・シーン | **削除** | 使い捨てシーンごと破棄 |

> 方針: **ロジック（解決・イベント配線・分岐思想）は残し、データ・UI・プローブ・配線は捨てる。**

---

## 15. 実施手順チェックリスト

1. [ ] シーン `PoC1_PlayableRefSeparation.unity` を作成（VRChat最小要素）。
2. [ ] §2.2 のGameObjectを配置。
3. [ ] 6スクリプト（Bは任意）を作成（§4のスケッチを最小実装）。
4. [ ] Inspector設定（§5）。特に **VideoPlayerのEvent Target** を忘れず。
5. [ ] `catalogUrls`(3本)＋`catalogVideoIds`(A/B/C)＋`metaJson`(§7)を設定。
6. [ ] **Build & Test** で起動（エディタ再生ではなく実クライアント）。
7. [ ] A: `VID_A/B/C`→再生成功、`VID_X`→貼付誘導 をログと目視で確認。
8. [ ] B: 3プローブを実行し実測を記録。
9. [ ] 結果を [phase0-poc.md の検証結果ログ](../phase0-poc.md#8-検証結果ログ記入用) と付録C(C-U1)へ反映。
10. [ ] 成功なら Phase0 の残り（PoC-4/5/3/2…）へ。失敗なら §12 の代替へ分岐。

---

*本書は検証シーンの設計であり、実装コードは含みません（スケッチのみ）。検証の目的は「PlayableRef / DisplayMeta 分離の成立確認」の一点に絞っています。*
