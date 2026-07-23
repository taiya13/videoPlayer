# PoC-1 セットアップ & 実行ガイド

**目的（この1点だけを証明する）**
> DisplayMeta（videoIdのみ）と baked `VRCUrl[]`（再生実体）を分離した構造でも、`videoId → index → VRCUrl` を解決して正常に動画を再生できる。カタログ未登録ID（`VID_X`）は必ず「再生不可」と判定される。

このフォルダを **VRChatワールドプロジェクトの `Assets/` 配下にそのままコピー**すれば検証できます（要: VRChat Worlds SDK3 + UdonSharp + TextMeshPro）。

---

## 0. 前提

- VRChat Worlds SDK3 / UdonSharp 導入済みのUnityプロジェクト。
- TextMeshPro の Essentials をインポート済み（未なら `Window > TextMeshPro > Import TMP Essential Resources`）。
- 検証は必ず **Build & Test（実クライアント）** で実施（エディタ再生ではURL解決が再現されないため）。

---

## 1. 一番かんたんな手順（自動ビルダー）

1. このフォルダ `SmartVideoPlayer_PoC1` を `Assets/` にコピー。コンパイルが通るのを待つ。
2. 空のシーンを新規作成し、VRChat の Scene Descriptor（VRCWorld）と Spawn を配置。
3. メニュー **`SmartVideoPlayer > PoC1 > Build Test Objects (current scene)`** を実行。
   → `PoC1_Root` 以下に検証オブジェクト一式が生成・配線されます。
4. **`CatalogStore` の `catalogUrls` を実在する短い動画URL3本に差し替え**（例URLはダミー）。
   `catalogVideoIds` は `VID_A / VID_B / VID_C`（順序を対応させる）。`VID_X` はカタログに**入れない**。
5. **Build & Test** で起動。
6. ワールド内の画面ログ（StatusText）と、PCの Output Log を確認（→ §4）。

> 自動ビルダーが SDK バージョン差で一部フィールドを配線できない場合は Console に警告が出ます。その項目だけ §2 の手動手順で設定してください。

---

## 1.5 URLをコピペで入れる（カスタムインスペクタ）★おすすめ

`CatalogStore`（`Poc1CatalogStore`）を選択すると、YamaPlayer 風の**URL貼り付け欄**が出ます。

1. `CatalogStore` を選択。
2. 「カタログ（再生実体）URL貼り付け」欄に **1行1URL**で貼り付け（任意で `URL | タイトル`）:
   ```
   https://www.youtube.com/watch?v=Hh9yZWeTmVM | The Beginning
   https://www.youtube.com/watch?v=IGInsosP0Ac | Stand Out Fit In
   https://youtu.be/6YZlFdTldzM | Clock Strikes
   ```
3. 任意で **MetaSource** 欄に `MetaSource` オブジェクトをドラッグ（表示メタJSONも同時生成される）。
4. **「置き換えて取り込む」** を押す。
   → URLから **videoId が自動抽出**され、`catalogUrls` と `catalogVideoIds` が自動で埋まります（手で並行配列を揃える必要なし）。

> これで再生実体（VRCUrl）と表示メタ（JSON）が **同じ videoId で対応**します。MetaSource を指定していれば、カードにタイトルが出て、押すとそのまま再生されます。
> **YouTubeを使うなら VideoPlayer は AVPro 版（VRCAVProVideoPlayer）推奨**。`Poc1VideoBackend` は基底型で受けるのでどちらでも動きます。

> ⚠️ コンポーネントが「Program Source: None / program source reference is not valid」と出る場合は、UdonSharp のリンク切れです。その GameObject の U# コンポーネントを一度削除し、**「Add Component」からスクリプト名で足し直す**と自動でリンクされます（§2参照）。

---

## 2. 手動セットアップ（確実版 / 約10分）

ヒエラルキー:

```
PoC1_Root
├─ CatalogStore   … Poc1CatalogStore
├─ MetaSource     … Poc1MetaSource
├─ Controller     … Poc1Controller
├─ VideoPlayer    … VRCUnityVideoPlayer + AudioSource + Poc1VideoBackend   ← 同一GOに置く
└─ UI_Canvas (World Space)
   ├─ StatusText  … TextMeshProUGUI + Poc1Logger
   ├─ Card_0..4   … Image + Button + (子)Label(TMP) + Poc1Card
   ├─ Btn_SelfTest… Button（Controller.RunResolveSelfTest を呼ぶ）
   └─ Btn_Summary … Button（Controller.PrintSummary を呼ぶ）
```

配線（Inspector）:

| コンポーネント | フィールド | 設定 |
|---|---|---|
| Poc1CatalogStore | `catalogUrls` | 実URL 3本（エディタ入力） |
| | `catalogVideoIds` | `VID_A, VID_B, VID_C`（urlと同順） |
| Poc1MetaSource | `metaJson` | 既定で埋め込み済み（`VID_X` 含む）。変更不要 |
| Poc1VideoBackend | `videoPlayer` | 同じGOの VRCUnityVideoPlayer |
| | `listener` | Controller |
| Poc1Controller | `catalog/meta/backend/logger` | 各参照 |
| | `cards` | Card_0..4 |
| Poc1Logger | `target` | StatusText(TMP) |
| Poc1Card ×5 | `label` | 各カードの Label(TMP) |
| Card Button ×5 | OnClick | 対象=その Card の UdonBehaviour、`SendCustomEvent("OnCardPressed")` |
| Btn_SelfTest | OnClick | Controller の Udon、`SendCustomEvent("RunResolveSelfTest")` |
| Btn_Summary | OnClick | Controller の Udon、`SendCustomEvent("PrintSummary")` |

> **最重要**: `Poc1VideoBackend` は **VideoPlayer と同じ GameObject** に置くこと。動画イベント(`OnVideoStart` 等)は同一GOのUdonBehaviourにしか届きません。`OnVideoStart` が出ない時はまずここを疑う。

---

## 3. 制約プローブ（任意 / 検証B）

`Poc1ConstraintProbe` を空GOに付け、`VRCUrlInputField`（VRChat提供プレハブ）と3ボタンを用意すると、C1の制約を実測できます。
- `ProbePastePlay` … 貼付URLが再生できるか
- `ProbeGet` … `VRCUrl.Get()` が読めるか
- `ProbeRuntimeUrl` … 実行時 `new VRCUrl(str)` の可否（ファイル内コメント参照）

> **注意**: もし `Poc1ConstraintProbe` が `.Get()` でコンパイルできない場合、それ自体が「C1: `.Get()` 不可」という結果です。ファイルを削除し、結果として記録してください（本体PoCはこのファイル無しで成立します）。

---

## 4. 結果の読み方（成功判定）

画面ログ / Output Log に `[PoC1]` 付きで出力されます。

**起動直後（自動セルフテスト）** に次が出れば解決ロジックはOK:
```
[PoC1] self-test done: resolvedInCatalog=3 notInCatalog=1  (期待: 収録3 / 未収録1)
```

**カードを押すと**:
- `VID_A/B/C` → `resolve OK ... -> index N` → `OnVideoReady` → `VideoStart 再生開始 elapsed=○○ms <<< 再生成功`
- `VID_X` → `NOT in catalog ... 再生不可(要貼付) [想定どおりの分岐]`（再生されない）

**再生開始までの時間**は `elapsed=○○ms` で記録されます。

### 成功条件（すべて満たせば PoC 成功）
- [ ] baked VRCUrl から正常に再生（`VideoStart` が出る／画面・音でも確認）
- [ ] `videoId→index` 解決が100%成功（`resolvedInCatalog=3`）
- [ ] `VID_X` は必ず「再生不可」（`notInCatalog=1`、誤再生なし）
- [ ] 例外・エラーが出ない（`ERROR` 行なし）
- [ ] `elapsed`（再生開始時間）を記録
- [ ] runtime VRCUrl 生成可否・`.Get()` 可否をログに記録（検証B）

結果は `docs/design/poc/poc1-verification-report.md` に記入し、`docs/design/phase0-poc.md` の検証ログへ反映してください。

---

## 5. トラブルシュート

| 症状 | 原因/対処 |
|---|---|
| `OnVideoStart` が出ない | Backend が VideoPlayer と別GO / URLが無効 / Untrusted URL設定 |
| `resolve OK` は出るが再生されない | URLが実在しない・無効。実URLに差し替え |
| `self-test` が `resolvedInCatalog=0` | `catalogVideoIds` 未設定 or 長さ不一致（ERRORログ確認） |
| JSON parse failed | `metaJson` を既定に戻す |
| ビルダーが一部未配線 | Console警告に従い該当フィールドを手動設定 |
