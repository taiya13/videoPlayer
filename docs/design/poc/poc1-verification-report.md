# PoC-1 検証結果レポート

> 対象: [PlayableRef / DisplayMeta 分離](./poc1-playableref-scene.md) の実証
> 実装: `Assets/SmartVideoPlayer_PoC1/`（[SETUP](../../../Assets/SmartVideoPlayer_PoC1/README_PoC1_SETUP.md)）
> **ステータス: 未実行（実行後に記入）** — 本レポートは期待値つきテンプレート。実行結果は捏造せず実測を記入する。

---

## 1. 実行メタ情報（記入）

| 項目 | 値 |
|---|---|
| 実施日 |  |
| Unityバージョン |  |
| VRChat Worlds SDK版 |  |
| UdonSharp版 |  |
| 実行方法 | Build & Test / 実クライアント台数 |
| プラットフォーム | PC / Quest |

---

## 2. 成功条件チェック（記入）

| # | 成功条件 | 期待 | 結果(OK/NG) | 実測・メモ |
|---|---------|------|:---:|-----------|
| 1 | baked VRCUrl から正常に再生 | `VideoStart` 出力＋映像/音 |  |  |
| 2 | videoId→index 解決が100%成功 | `resolvedInCatalog=3` |  |  |
| 3 | VID_X は必ず再生不可 | `notInCatalog=1`／誤再生なし |  |  |
| 4 | 例外・エラーなし | `ERROR` 行ゼロ |  |  |
| 5 | 再生開始時間を計測 | `elapsed=___ms` |  |  |
| 6 | 制約(runtime生成/.Get())を記録 | 下記§4に記入 |  |  |

**総合判定**: ☐ 成功 / ☐ 失敗（→ [phase0-poc.md PoC-1 の代替案](../phase0-poc.md)へ）

---

## 3. ログ抜粋（貼付）

```
（Output Log / 画面ログの [PoC1] 行をここに貼る）
例:
[PoC1] CatalogStore: built 3 entries
[PoC1] MetaSource: parsed 4 items
[PoC1] self-test done: resolvedInCatalog=3 notInCatalog=1  (期待: 収録3 / 未収録1)
[PoC1] click: VID_A
[PoC1] resolve OK: VID_A -> index 0
[PoC1] OnVideoReady
[PoC1] VideoStart 再生開始  elapsed=___ms  <<< 再生成功
[PoC1] click: VID_X
[PoC1] NOT in catalog: VID_X -> 再生不可(要貼付) [想定どおりの分岐]
```

---

## 4. 制約プローブ結果（検証B・記入）

| ID | 項目 | 結果 | 付録Cへの反映 |
|----|------|------|--------------|
| B-1 | 貼付URL(VRCUrlInputField)の再生 | 可/不可 |  |
| B-2 | 実行時 `new VRCUrl(str)` 生成 | コンパイル可否／再生可否 | C-U1 |
| B-3 | `VRCUrl.Get()` 読取 | 可/不可（baked/貼付それぞれ） | C-U1 |

> B-2 で「生成でき、かつ再生できた」場合は **設計の上振れ**。PlayableRef に runtime 種別を正式追加し、発見系を自由化できる可能性 → 設計書を更新。

---

## 5. 所見・設計への反映（記入）

- （分離設計は成立したか。想定と違った点。）
- （`elapsed` の実測値と、クールダウン/UXへの示唆。）
- （付録C C-U1 に反映した確定値。）
- （Phase1 実装に持ち込む決定事項。）

---

## 6. 次アクション

- ☐ 成功 → PoC-4（動画終了イベント検証）へ。`Poc1VideoBackend` の `OnVideoEnd` は本PoCで既に配線済みなので、PoC-4はこのBackendを流用して最短で着手可能。
- ☐ 失敗 → 該当代替案へ分岐し、設計書（§0.2 / §4 / 付録C）を更新。
