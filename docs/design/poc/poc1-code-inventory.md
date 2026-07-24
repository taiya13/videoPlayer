# PoC-1 コード一覧: 流用 / 破棄

> **【v2で更新】** v1 実装（`Assets/SmartVideoPlayer_PoC1/`, 多クラス＋Editor拡張）は
> UdonSharp の ProgramAsset 生成問題により**全ファイル削除済み**。
> 現行実装は **`Assets/PoC1/Poc1Main.cs` 1本**（単一クラス・Editor拡張なし）。
> - 流用対象: `Poc1Main` 内の `ResolveIndex`（線形探索・-1規約）と Video イベント配線 → 本実装 `CatalogService` / `BackendAdapter` へ
> - 破棄対象: `Poc1Main` そのもの（PoC完了後）
> 以下は v1 時点の記録（参考として保持）。

> 方針: **ロジック（解決・イベント配線・分岐思想）は残し、データ・UI・プローブ・配線は捨てる。**

---

## 本実装へ流用するコード

| ファイル | 流用範囲 | 本実装での行き先 | 備考 |
|---------|---------|-----------------|------|
| `Runtime/Reusable/Poc1CatalogStore.cs` | `ResolveIndex` / `GetUrl` / `idToIndex`構築 / 並行配列＋長さ検査 | `CatalogService`（Runtime/Services） | ほぼそのまま移植可。命名を `Poc1` から正式名へ |
| `Runtime/Reusable/Poc1MetaSource.cs` | `VRCJson` パース手順・メタ取り出し | メタ取込（`RecommendService`/`CatalogService`） | 供給源を埋め込みJSON→`VRCStringDownloader` に差し替え |
| `Runtime/Reusable/Poc1VideoBackend.cs` | Videoイベント配線・`LoadAndPlay`・時間計測・listener通知 | `BackendAdapter`（Runtime/Playback） | 基底型`BaseVRCVideoPlayer`保持の抽象化はそのまま流用。**PoC-4/5でも再利用** |
| （思想）`Poc1Controller.OnCardClicked` の分岐 | 「解決→再生 or 貼付誘導」の分岐設計 | `AppController` の Command 分岐 | コードは破棄、設計思想のみ |

---

## PoC終了後に削除するコード

| ファイル | 理由 |
|---------|------|
| `Runtime/PoCOnly/Poc1Controller.cs` | 検証用の配線・集計。本実装は `AppController` を別途作る |
| `Runtime/PoCOnly/Poc1Card.cs` | 本実装は プール対応の `VideoCard`/`ListPool` に置換 |
| `Runtime/PoCOnly/Poc1Logger.cs` | 本実装は `Toast`/正式ログに置換 |
| `Runtime/PoCOnly/Poc1ConstraintProbe.cs` | 制約実測専用。知見は付録Cへ残す |
| `Editor/Poc1SceneBuilder.cs` | 検証シーン生成の使い捨て補助 |
| `Data/meta_sample.json` | 本番はサーバー/カタログから供給 |
| `README_PoC1_SETUP.md` | 検証手順。役目終了で破棄 |
| 例URL・`VID_*` テストデータ | 本番カタログに置換 |
| `PoC1_Root` シーンオブジェクト一式 | 使い捨てシーンごと破棄 |

---

## 移行時の注意

- `Reusable/` の3ファイルは「移植候補」であって、命名（`Poc1`接頭辞除去）・namespace・エラーハンドリング強化を行ってから本実装 `Packages/com.taiya.smartvideoplayer/Runtime/` へ移す。
- `Poc1VideoBackend` は **PoC-4（動画終了イベント）でも流用**するため、PoC-1完了後すぐには消さない（Phase0内で使い回す）。
