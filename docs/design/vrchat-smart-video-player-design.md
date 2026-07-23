# VRChat Smart Video Player — 企画・設計書

> ステータス: **設計レビュー用ドラフト v0.2**（実装前 / Phase0 技術検証を追加）
> 対象: VRChat Worlds SDK3 / UdonSharp
> このドキュメントはコードを含みません。**Phase0（技術検証）→ Phase1（MVP実装）** の順で進めます。
> 技術検証の詳細計画: [phase0-poc.md](./phase0-poc.md)
>
> **v0.2 の変更点**: プロダクトビジョンを「メディアプラットフォーム」として明文化（§0.0）／機能判断の3基準を追加／**Phase0 技術検証(PoC)** を追加（別紙）／MVP後の優先を「VR共有体験」に改訂（§7）。

---

## 目次

0. [エグゼクティブサマリ（結論先出し）](#0-エグゼクティブサマリ結論先出し)
1. [システム全体アーキテクチャ](#1-システム全体アーキテクチャ)
2. [ディレクトリ構成](#2-ディレクトリ構成)
3. [クラス設計](#3-クラス設計)
4. [データ構造](#4-データ構造)
5. [通信設計](#5-通信設計)
6. [UI設計](#6-ui設計)
7. [フェーズ別開発ロードマップ](#7-フェーズ別開発ロードマップ)
8. [技術的リスクと対策](#8-技術的リスクと対策)
9. [MVPとして最初に実装すべき最小機能](#9-mvpとして最初に実装すべき最小機能)
10. [将来的な拡張案](#10-将来的な拡張案)
- [付録A. 既存VRChat VideoPlayerとの互換性方針](#付録a-既存vrchat-videoplayerとの互換性方針)
- [付録B. 用語集](#付録b-用語集)
- [付録C. 要検証事項（SDKバージョン依存）](#付録c-要検証事項sdkバージョン依存)
- [付録D. 未決定事項・レビュー論点](#付録d-未決定事項レビュー論点)

---

## 0. エグゼクティブサマリ（結論先出し）

### 0.0 プロダクトビジョン（このプロジェクトが目指すもの）

このプロジェクトの目的は「**高機能なVideoPlayerを作ること**」では**ない**。

> **目指すのは、VRChatで動画・音楽を"一緒に楽しみ"、新しいコンテンツを"発見し続けられる"「メディアプラットフォーム」である。**

「1本再生して終わり」ではなく、「**複数人で共有し、次を発見し、参加できる**」体験を作る。VideoPlayerはその土台にすぎない。この視点が、以降のすべての設計判断の上位にある。

#### 機能判断の3基準（迷ったら必ずこれで決める）

今後、機能追加や優先順位で迷った場合は、必ず次の3つで判断する。3つすべてに"Yes"でない機能は優先度を下げる。

1. **VRだから価値がある体験か？** — デスクトップ/Webの模倣ではなく、同じ空間に"居る"ことが効く体験か。
2. **複数人で楽しめる体験になっているか？** — 一人用の便利機能より、共有・参加・相互作用を優先する。
3. **将来の拡張性を維持できるか？** — その場しのぎでレイヤー分離やモジュール境界を壊していないか。

#### 優先順位の方針（重要）

MVP（Phase1）ではまず**基盤**を完成させる。その後は、発見系（おすすめ/検索）よりも **VRならではの共有体験を優先**する：

> **共有キュー / リクエスト / 投票（次に何を見るかを多数決） / DJモード（進行役）** … 「みんなで作る再生体験」

この方針を受けて、ロードマップに **Phase0（技術検証）** を追加し、Phase順序を改訂した → [§7](#7-フェーズ別開発ロードマップ)。技術検証の詳細計画は別紙 **[phase0-poc.md](./phase0-poc.md)**。

### 0.1 コンセプトの再定義

「動画を再生するプレイヤー」ではなく「**動画・音楽を発見し続けられるプレイヤー**」を目指す。
ただし VRChat/Udon の制約上、YouTube/Spotify のような**完全に自由な無限discovery**はワールド内だけでは実現できない。そこで本設計では次のように具体化する：

> **キュレーション済みカタログ内でのdiscovery（おすすめ・関連・人気・カテゴリ・検索）** ＋ **ユーザーが貼り付けた任意URLの再生・キュー・履歴・お気に入り**

この2軸を「体験としてシームレスに」つなぐことが、既存プレイヤーとの差別化になる。

### 0.2 設計を規定する3つの技術的制約（最重要）

| # | 制約 | 影響 | 対策の方向性 |
|---|------|------|-------------|
| **C1** | 実行時に任意文字列から `VRCUrl` を生成できない（既知のセキュリティ制約） | ダウンロードしたJSON内のURL文字列を**そのまま再生できない**。関連/おすすめ/検索結果を「クリックして再生」が素直にはできない | **再生用参照(PlayableRef)** と **表示用メタ(DisplayMeta)** を分離。再生可能なのは「エディタ埋め込みVRCUrl（更新可能なカタログprefab）」と「ユーザー入力VRCUrl」のみ。サーバーは"再生URL"ではなく"どのカタログ項目を出すか"の指示（ID/インデックス）を返す |
| **C2** | Udonの外部通信は **HTTP GETのみ**（`VRCStringDownloader`/`VRCImageDownloader`）。POST・認証ヘッダなし | ワールド内から外部への**書き込みが原理的に困難**（人気集計・共有プレイリスト保存・テレメトリ） | 外部は**読み取り専用**を基本に。書き込みが要る機能はコンパニオンWebアプリ/Discord等の**別導線**へ分離、または割り切る |
| **C3** | 外部URL取得は **"Allow Untrusted URLs"** 設定に依存 / 動画ロードに**クールダウン**（約5秒, 要確認）/ 同期帯域・永続化容量に**上限** | 設定OFFユーザーには外部JSON・サムネが届かない。連続スキップ不可。大きいキュー/履歴が乗らない | 外部データが無くても成立する**グレースフルデグラデーション**。ID/インデックスで同期・保存し容量節約。デバウンス |

> これらは VRChat の仕様であり、コードの工夫で回避できるものではない。**設計段階で受け入れる**のが正しい。数値・細部はSDKバージョンで変わるため [付録C](#付録c-要検証事項sdkバージョン依存) で「要検証」として管理する。

### 0.3 段階戦略（サーバー要否の分岐）

- **Phase 1 (MVP)**: **サーバー完全不要**。履歴・お気に入りは VRChat の **PlayerData（永続化）** でクライアント内完結。URL再生・キュー・連続再生・同期まで実現。
- **Phase 2+**: **CDN上の静的JSON**（読み取り専用）で メタデータ/おすすめ/人気/カテゴリ を配信。動的APIサーバーは最小限、可能なら**静的生成に寄せる**。
- **Phase 4**: AIレコメンドは**バックエンドで実行**（Udon内では不可）。個人化はコンパニオンアプリ等の別導線が必要。

### 0.4 設計原則の実装方針（依頼の「設計方針」への回答）

| 原則 | UdonSharpでの実現方法 |
|------|----------------------|
| GUI とロジックの完全分離 | **View層はロジックを持たず**、`EventBus`（イベント配信）を購読して描画し、操作は`Command`としてController層に投げるだけ。ロジック層はUIへの参照を持たない（一方向依存） |
| モジュール化 | 機能ごとに独立した `UdonSharpBehaviour`（Queue/History/Favorites/Catalog/Sync/Playback…）。相互依存は`AppController`が配線し、直接参照を最小化 |
| 拡張しやすさ | サービスは**共通の呼び出し規約**（`SendCustomEvent`ベースのコマンド/イベント名）で疎結合。新機能＝新サービス＋新Viewの追加で完結 |
| 保守性・可読性 | レイヤー境界を厳守、命名規約、`enum`/定数集中管理、`Editor`にセットアップウィザードと検証を用意 |
| 既存プレイヤー互換 | 再生バックエンドを **アダプタ**で抽象化。標準の`VRCUrl`入力・RenderTexture/AudioSource出力に準拠し、USharpVideo/ProTV/VideoTXL を下位エンジンとして差し替え可能に（[付録A](#付録a-既存vrchat-videoplayerとの互換性方針)） |

---

## 1. システム全体アーキテクチャ

### 1.1 3つの実行ドメイン

システムは物理的に異なる3つの場所で動く。ここを混同しないことが設計の肝。

```mermaid
flowchart TB
  subgraph World["① ワールド内 (Udon / UdonSharp) — 唯一こちらが書くコード"]
    UI["UI層 / View（描画のみ）"]
    APP["AppController + EventBus（配線・状態）"]
    SVC["サービス層（Queue/History/Favorites/Catalog/Search/Recommend/Permission）"]
    PLAY["再生アダプタ（PlaybackCore + BackendAdapter）"]
    SYNC["同期サービス（所有権・時刻同期）"]
  end
  subgraph VRC["② VRChat 基盤（提供機能・改変不可）"]
    VP["VRCAVProVideoPlayer / Unity Video"]
    NET["Networking（同期/所有権/ネットワークイベント）"]
    PD["PlayerData（永続化）"]
    DL["VRCStringDownloader / VRCImageDownloader（GETのみ）"]
    YTDLP["URL解決（クライアント側 yt-dlp）"]
  end
  subgraph Backend["③ 外部バックエンド（任意・Phase2+・読み取り専用）"]
    CDN["CDN / 静的JSON（catalog/popular/related/category）"]
    WORKER["生成ワーカー（cron: メタ収集→JSON生成）"]
    SRC["YouTube Data API / Invidious・Piped / yt-dlp"]
    DB["DB（キュレーション・生成の作業用のみ）"]
  end

  UI --> APP --> SVC
  SVC --> PLAY --> VP
  VP --> YTDLP
  SVC --> SYNC --> NET
  SVC --> PD
  SVC --> DL --> CDN
  WORKER --> SRC
  WORKER --> DB
  WORKER --> CDN
```

- **①だけが自作コード**（UdonSharp）。②はVRChatの提供機能で、境界（GET only, 同期制約, 永続化容量）を超えられない。
- **③は完全に任意**。Phase1では存在しない。存在する場合も**VRChatからは読むだけ**。書き込み・集計は③の世界（Webアプリ/バッチ）で閉じる。

### 1.2 中核概念: PlayableRef と DisplayMeta の分離（制約C1への回答）

これが本設計で最も重要な構造。

```mermaid
flowchart LR
  subgraph Baked["エディタ時に埋め込み（更新可能なカタログprefab）"]
    VU["VRCUrl 配列（再生可能な実体）"]
  end
  subgraph JSON["ダウンロードJSON（表示・並び替えのみ）"]
    META["videoId + title/channel/duration/thumb/genre"]
  end

  VU ---|videoId で対応付け| META
  META --> CARD["VideoCard（一覧表示）"]
  CARD -->|クリック = videoId| RESOLVE["ID → baked index 解決"]
  RESOLVE --> PLAY["PlaybackCore（再生）"]
  VU --> PLAY
  USER["ユーザー入力 VRCUrl（貼り付け）"] --> PLAY
```

- **DisplayMeta**（title, サムネ, チャンネル, 長さ, ジャンル, `videoId`）は自由にダウンロード・表示できる。並び替え＝おすすめ/人気/関連の"見た目"を作れる。
- **PlayableRef**（実際に再生できるURL）は、
  1. **カタログ**（世界作者が埋め込んだ `VRCUrl[]`。prefab更新で拡張可能）… `videoId` → index で解決
  2. **ユーザー入力**（`VRCUrlInputField` から得た `VRCUrl`）… 貼り付け再生
  のいずれか**のみ**。
- サーバーが返すのは「`videoId` の並び（＝どれを人気/関連として見せるか）」であって、**再生URLそのものではない**。再生可能な母集合はあくまでカタログ。
- 効果: 「おすすめ一覧をクリックして再生」が**カタログ内で成立**する。カタログ外はユーザー貼り付けで補う。カタログは作者＋コミュニティで継続的に拡張（prefab/世界の再公開で反映）。

### 1.3 レイヤー責務（一方向依存を厳守）

```
View（UI）→ Controller（AppController/EventBus）→ Service → Platform Adapter → VRChat API
```

- 依存は**上から下の一方向**。下位は上位を知らない。上位への通知は`EventBus`経由のイベント発火のみ。
- これにより「UIを差し替えても（VR用/デスクトップ用/ミニ版）ロジックは無改変」「新サービス追加でUIは既存Viewを流用」が可能。

---

## 2. ディレクトリ構成

Unity パッケージ（UPM化してVCC配布を想定）＋ 外部バックエンド ＋ ドキュメントを1リポジトリに同居（モノレポ）。

```
videoPlayer/
├─ README.md
├─ docs/
│  └─ design/                         # ← 本設計書一式
│     ├─ README.md
│     └─ vrchat-smart-video-player-design.md
│
├─ Packages/com.taiya.smartvideoplayer/   # ← Unity側 本体（UPMパッケージ）
│  ├─ package.json                    # VCC/UPM manifest（依存: VRChat Worlds SDK）
│  ├─ Runtime/
│  │  ├─ Core/                        # 基盤: AppController, EventBus, Enums, Const, Result型
│  │  ├─ Playback/                    # PlaybackCore, BackendAdapter(抽象), TimeSync
│  │  ├─ Services/                    # QueueService, HistoryService, FavoritesService,
│  │  │                               #   CatalogService, SearchService, RecommendService,
│  │  │                               #   ThumbnailService, PermissionService
│  │  ├─ Persistence/                 # PlayerDataStore（永続化ラッパ）
│  │  ├─ Sync/                        # SyncService, OwnershipManager
│  │  ├─ Data/                        # DataModel変換ヘルパ（JSON⇄DataDictionary）, Schemaキー定義
│  │  ├─ UI/
│  │  │  ├─ Views/                    # NowPlayingView, QueueView, BrowseView, SearchView,
│  │  │  │                            #   FavoritesView, HistoryView, PlaylistView, SettingsView
│  │  │  ├─ Components/               # VideoCard, ListPool, UrlInputView, Toast, PermissionBadge, Seekbar
│  │  │  └─ Theme/                    # ThemeConfig（色/フォント/レイアウト）
│  │  └─ Compat/                      # USharpVideoAdapter, ProTVAdapter, VideoTXLAdapter（任意）
│  ├─ Editor/
│  │  ├─ SetupWizard/                 # 1クリック配置・検証
│  │  ├─ Inspectors/                  # 各Behaviourのカスタムインスペクタ
│  │  └─ Validation/                  # 参照漏れ/命名/レイヤー違反の静的チェック
│  ├─ Prefabs/                        # SmartPlayer.prefab, Catalog.prefab, UI各種
│  ├─ Runtime.asmdef / Editor.asmdef
│  ├─ Materials/ Textures/ Fonts/
│  ├─ Samples~/                       # サンプルシーン（すぐ試せる）
│  ├─ CHANGELOG.md / LICENSE
│  └─ Documentation~/                 # パッケージ同梱ドキュメント
│
├─ backend/                           # ← 外部バックエンド（Phase2+, 任意）
│  ├─ schema/                         # JSONスキーマ = クライアントとの「契約」(SSOT)
│  │  ├─ catalog.schema.json
│  │  ├─ popular.schema.json
│  │  ├─ related.schema.json
│  │  └─ category.schema.json
│  ├─ workers/                        # cron: メタ収集→検証→JSON生成
│  ├─ api/                            # 動的APIが必要な場合のみ（極力薄く）
│  ├─ generated/                      # 生成された静的JSON（→CDNへデプロイ）
│  ├─ infra/                          # IaC（CDN/Storage/cron）
│  └─ companion/                      # 個人化/書き込み用Webアプリ（Phase4, 任意）
│
└─ tools/                             # カタログ⇄メタ突合, VRCUrl[]生成補助, Lint 等
```

**ポイント**
- `Runtime/UI` と `Runtime/Services` を**物理的に分離**（GUI/ロジック分離の担保）。`asmdef`でUI→Serviceの一方向参照のみ許可し、逆参照はコンパイルで弾く。
- `backend/schema/` を**唯一の真実（SSOT）**とし、クライアントのパーサとサーバー生成物の両方がこれに従う。バージョンフィールドで前方互換。
- Compat は**別ディレクトリ**に隔離。使わないプロジェクトでは丸ごと除外できる。

---

## 3. クラス設計

### 3.1 GUI/ロジック分離のパターン（U#制約下での実装方針）

UdonSharp には **interface/generics/デリゲート/LINQ が（ほぼ）無い**。そこで古典的DIやイベントデリゲートは使えない。代替として：

- **EventBus パターン**: `EventBus` が購読者（`UdonSharpBehaviour[]`）を保持し、`Publish("OnQueueChanged")` で各購読者の同名メソッドを `SendCustomEvent` で呼ぶ。View はこれを購読して再描画。
- **Command パターン**: View からロジックへは「直接呼ぶ」のではなく、`AppController` の公開メソッド（`EnqueueById` 等）を呼ぶ。View はサービスの内部を知らない。
- **状態は下位が保持、上位は読むだけ**: View はサービスの公開フィールド（`DataList`/配列）を読み取り描画。書き込みは必ずCommand経由。

```
[View] --(command)--> [AppController] --> [Service群]
   ^                                          |
   |----------(event via EventBus)------------|
```

この規約により「ロジックはUIを知らない／UIはロジックの内部を知らない」を U# の言語制約内で成立させる。

### 3.2 レイヤーとモジュール一覧

| レイヤー | クラス（UdonSharpBehaviour） | 主責務 | 依存先 |
|---------|------------------------------|--------|--------|
| Core | `AppController` | 全モジュールの配線・初期化・Command受付 | 全Service |
| Core | `EventBus` | イベント配信（購読者管理） | なし |
| Core | `Config` / `Enums` / `Const` | 設定・列挙・定数の集中管理 | なし |
| Playback | `PlaybackCore` | 再生状態機械（load/play/pause/seek/end）、クールダウン管理 | `BackendAdapter` |
| Playback | `BackendAdapter`（抽象＋実装） | `VRCAVProVideoPlayer`/`Unity`/既存プレイヤーを統一IFで包む | VRChat VideoPlayer |
| Playback | `TimeSync` | `ServerTime` ベースで全員の再生位置を合わせる | `PlaybackCore`,`SyncService` |
| Service | `QueueService` | 次に見る動画のキュー（追加/削除/並替/自動送り） | `EventBus` |
| Service | `HistoryService` | 再生履歴（記録/取得/最近見た） | `PlayerDataStore` |
| Service | `FavoritesService` | お気に入り（追加/解除/一覧） | `PlayerDataStore` |
| Service | `CatalogService` | カタログ（baked `VRCUrl[]` ＋ DisplayMeta）管理・ID解決 | `ThumbnailService` |
| Service | `SearchService` | **ローカル検索**（ダウンロード済みカタログ内の文字列マッチ） | `CatalogService` |
| Service | `RecommendService` | おすすめ/関連/人気/カテゴリの取得（JSON→ID列） | `CatalogService`,`VRCStringDownloader` |
| Service | `ThumbnailService` | サムネの遅延DL・テクスチャプール・上限管理 | `VRCImageDownloader` |
| Service | `PermissionService` | 誰が操作可か（master/anyone/whitelist）判定 | VRChat Networking |
| Persistence | `PlayerDataStore` | PlayerData 読み書きの薄いラッパ（容量予算・シリアライズ） | VRChat PlayerData |
| Sync | `SyncService` | 現在再生/キュー/権限モードの同期（manual sync） | VRChat Networking |
| Sync | `OwnershipManager` | 所有権の取得/移譲/判定 | VRChat Networking |
| UI(View) | `NowPlayingView` ほか各View | 状態を描画・操作をCommand化 | `EventBus`,`AppController` |
| UI(Comp) | `VideoCard` / `ListPool` / `UrlInputView` / `Toast` / `Seekbar` | 再利用UI部品・プーリング | View |

### 3.3 主要クラスの責務詳細（抜粋）

**`PlaybackCore`** — 再生の状態機械
- 状態: `Idle → Loading → Ready → Playing ⇄ Paused → Ended → (次へ)`
- 公開: `LoadPlayable(ref)`, `Play/Pause/Stop`, `Seek(t)`, `SetVolume`, 現在状態フィールド
- 責務: 動画ロードの**クールダウン（約5秒）を吸収**（連打を内部キューで間引き）、`OnVideoEnd` で `QueueService` に次要求、エラー時は自動スキップ or 再試行
- **UIを一切参照しない**。状態変化は `EventBus.Publish("OnPlaybackChanged")`

**`QueueService`** — キュー
- 保持: `DataList<QueueItem>`（`videoId` と PlayableRef種別）
- 公開: `Enqueue/Dequeue/RemoveAt/Move/Clear/PeekNext`, 連続再生ON/OFF, 自動再生ON/OFF, リピート/シャッフル（Phase3）
- `OnVideoEnd` 受信 → 次を `PlaybackCore` へ。空なら「関連から自動補充」（Phase2, `RecommendService`）

**`CatalogService`** — 制約C1の実装中枢
- 保持: `VRCUrl[]`（baked, 作者設定）＋ `DataDictionary<videoId, DisplayMeta>`（DL）＋ `videoId → index` 逆引き
- 公開: `ResolvePlayable(videoId) → PlayableRef?`（bakedに在ればindex、無ければ「再生不可＝貼り付け誘導」）
- カタログJSONの読込・検証・キャッシュ

**`RecommendService`** — 表示用の並びを取得
- `VRCStringDownloader` で `popular.json`/`related/<id>.json`/`category/<c>.json` を取得 → `videoId` 列を得る → `CatalogService` でメタ解決 → View へ
- 取得失敗/設定OFF時は**カタログ既定順にフォールバック**（グレースフルデグラデーション）

**`SyncService`** — 同期（詳細は §5.2）
- `[UdonSynced]`（manual）: `currentVideoId`（or PlayableRef種別＋index）, `playState`, `seekBaseServerTime`, `queueIds[]`, `permissionMode`
- 送信は所有者のみ→`RequestSerialization()`。受信 `OnDeserialization` で全員が同じ状態へ収束

### 3.4 クラス関係図

```mermaid
flowchart TB
  AppController --> EventBus
  AppController --> PlaybackCore
  AppController --> QueueService
  AppController --> HistoryService
  AppController --> FavoritesService
  AppController --> CatalogService
  AppController --> RecommendService
  AppController --> SearchService
  AppController --> PermissionService
  AppController --> SyncService

  PlaybackCore --> BackendAdapter
  PlaybackCore --> TimeSync
  BackendAdapter --> VRCVideo["VRCAVPro/Unity/既存プレイヤー"]
  TimeSync --> SyncService

  RecommendService --> CatalogService
  SearchService --> CatalogService
  CatalogService --> ThumbnailService
  HistoryService --> PlayerDataStore
  FavoritesService --> PlayerDataStore
  SyncService --> OwnershipManager

  Views["各View / VideoCard"] -->|command| AppController
  EventBus -->|event| Views
```

---

## 4. データ構造

### 4.1 識別子: `videoId`

- カタログのbaked項目・DisplayMeta・履歴・お気に入り・同期・JSONすべてを貫く**安定キー**。
- 例: YouTubeは11桁のvideo id、その他ソースは `source:hash`。**URL文字列そのものはキーにしない**（C1・容量・PII観点）。

### 4.2 論理データモデル

```
DisplayMeta（表示用・DL可）
  videoId: string          # 安定キー
  title: string
  channel: string
  durationSec: int
  thumbnailUrl: string     # 例 https://img.youtube.com/vi/<id>/hqdefault.jpg（取得はC3の設定に依存）
  genres: string[]
  source: enum(youtube|url|other)

PlayableRef（再生用・再生可能な実体のみ）
  kind: enum(CatalogIndex | UserInput)
  catalogIndex: int        # kind=CatalogIndex のとき baked VRCUrl[] の添字
  userUrl: VRCUrl          # kind=UserInput のとき（実行時に文字列化・保存は不可）

QueueItem       { videoId, refKind, catalogIndex(任意), addedByDisplayName, addedAtServerTime }
HistoryEntry    { videoId, playedAtEpoch }              # PlayerDataに保存（compact）
Favorite        { videoId }                             # PlayerDataに集合で保存
Playlist        { id, name, ownerId, videoIds[] }       # 個人はPlayerData / 共有は§5.5参照
SyncState       { currentVideoId, refKind, catalogIndex, playState, seekBaseServerTime,
                  queueIds[], permissionMode, ownerId }  # [UdonSynced] manual
```

> 注: `PlayableRef.userUrl`（ユーザー貼り付けVRCUrl）は**永続化・同期に文字列として保存できない**（C1/C2）。共有・保存対象は原則 `videoId`＋カタログ参照。貼り付けURLの他者共有は「その場のインスタンス内同期」までが基本。

### 4.3 外部JSONスキーマ（`backend/schema/` = 契約）

すべて `schemaVersion` を持ち前方互換。**再生URLは含めない**（含めても再生できないため）。ID列＋表示メタのみ。

```jsonc
// catalog.json（DisplayMetaの辞書。bakedカタログの表示情報を補完/更新）
{
  "schemaVersion": 1,
  "generatedAt": "2026-07-23T00:00:00Z",
  "items": [
    { "videoId": "dQw4w9WgXcQ", "title": "…", "channel": "…",
      "durationSec": 213, "genres": ["music","pop"], "source": "youtube" }
  ]
}

// popular.json / category/<c>.json（並びの指示。IDのみ）
{ "schemaVersion": 1, "generatedAt": "…", "videoIds": ["id1","id2","id3"] }

// related/<videoId>.json（関連の指示。IDのみ）
{ "schemaVersion": 1, "seed": "dQw4w9WgXcQ", "videoIds": ["id2","id5","id9"] }
```

### 4.4 Udon内表現（`DataDictionary`/`DataList`）

- JSONは `VRCJson.TryDeserializeFromJson` → `DataToken` → `DataDictionary`/`DataList` で扱う（Udonに `List<T>`/`Dictionary` は無い）。
- カタログ逆引き（`videoId → index`）は `DataDictionary` に一度だけ構築しキャッシュ（毎回線形探索は重い）。
- パースは高コストなので**セッション内キャッシュ**し再取得を避ける。

### 4.5 PlayerData（永続化）キー設計と容量予算

- キー例: `svp.hist`（履歴, 直近N件のCSV/圧縮文字列）, `svp.fav`（お気に入りIDのCSV）, `svp.pl.<n>`（個人プレイリスト）, `svp.pref`（設定）。
- **容量上限あり**（プレイヤー・ワールドあたり合計 ~数十KB〜100KB程度, [要検証 C-P1](#付録c-要検証事項sdkバージョン依存)）。対策:
  - 保存は `videoId` のみ（title等は保存しない。表示時にメタ再結合）。
  - 履歴は**リングバッファ**（上限N件, 例100件）で古いものを破棄。
  - 文字列は区切り連結＋必要なら簡易圧縮。書き込みは頻度を抑える（再生開始時のみ等）。

### 4.6 同期変数のバイト予算

- 同期は**ID/インデックスで**（URL文字列を同期しない）。`queueIds[]` は上限（例50）を設け、超過はローカル保持。
- manual sync は1 behaviourあたり数KB〜（[要検証 C-S1](#付録c-要検証事項sdkバージョン依存)）。大きくなるなら behaviour を分割 or チャンク送信。

---

## 5. 通信設計

### 5.1 通信経路の全体像

| 経路 | 方向 | 手段 | 制約 | 用途 |
|------|------|------|------|------|
| Client ↔ 外部 | **読取のみ** | `VRCStringDownloader`(JSON) / `VRCImageDownloader`(サムネ) | **GETのみ**・Untrusted URL設定依存・レート制限 | catalog/popular/related/category, サムネ |
| Player ↔ Player | 双方向 | `[UdonSynced]`(manual) ＋ `SendCustomNetworkEvent` | 帯域・サイズ上限・所有権 | 現在再生/キュー/権限/操作 |
| Client ↔ 永続化 | 双方向 | `PlayerData` API | 容量上限・キー単位 | 履歴/お気に入り/個人PL/設定 |
| 外部内部（③内） | 双方向 | 通常のHTTP/DB | 制約なし（VRChat外） | メタ収集・JSON生成・（任意）書き込み |

### 5.2 プレイヤー間同期（所有権モデル）

- **所有者追従方式**（既存同期プレイヤーと同様）。操作可能者が所有権を取得 → `SyncState` を更新 → `RequestSerialization()` → 全員 `OnDeserialization` で収束。
- **時刻同期**: `Networking.GetServerTimeInSeconds()` を基準に「再生開始サーバー時刻＋経過」で各自の再生位置を算出し、ズレたらseekで補正（標準手法）。連続同期ではなく**イベント＋計算**で帯域節約。
- **遅参者(late-joiner)**: manual sync は最新値が届くので、`OnDeserialization` で現在状態を再構築＋時刻同期でその場に追いつく。
- **操作の即時反映**: skip等の単発操作は `SendCustomNetworkEvent(All, ...)` で軽く伝え、正は `SyncState` で担保。

### 5.3 外部読み取り（VRCStringDownloader / ImageDownloader）

- **GETのみ**。JSONは `OnStringLoadSuccess/Error` コールバック→`VRCJson`でパース。
- **Untrusted URL 設定**: 独自ドメインは既定で untrusted。設定OFFユーザーには届かない → **UIで設定案内**＋**外部無しでも動く**設計を必須化。
- **キャッシュ**: セッション内メモリキャッシュ、TTL、再取得デバウンス。CDN側もキャッシュ（§5.4）。
- **スキーマ契約＆バージョニング**: `schemaVersion` を検査。未知バージョンは安全にフォールバック。

### 5.4 バックエンド構成（Phase2+, 読み取り専用に寄せる）

```mermaid
flowchart LR
  subgraph Gen["生成側（VRChat外・自由）"]
    CRON["cron ワーカー"] --> SRC2["YouTube Data API / Invidious・Piped / yt-dlp"]
    CRON --> VAL["スキーマ検証"]
    VAL --> OUT["静的JSON生成"]
  end
  OUT --> STORE["オブジェクトストレージ (S3/R2)"]
  STORE --> CDNX["CDN (Cloudflare 等)"]
  CDNX -->|GET| VRChatClient["VRChatクライアント"]
```

- **静的JSON＋CDN**を基本とする（読み取り主体・高並列・低コスト・堅牢）。動的APIは極力持たない。
- **DB**（Postgres/SQLite＋Redis等）は**③内部のキュレーション作業用**のみ。VRChatが触れるのは生成済みJSONだけ。
- **メタ取得元**:
  - *YouTube Data API v3*: 公式・準拠。ただし **quota**（既定 10,000 units/日、`search.list`=100 units ≒ 100検索/日、`videos.list`=1 unit）。**関連動画 `relatedToVideoId` は廃止済み**→関連は自前ロジック（同チャンネル/タグ/共起）で作る。
  - *Invidious / Piped*: quota無し・関連も取りやすいが**可用性/規約がグレー**。自ホスト推奨。
  - *yt-dlp*: メタ抽出に有用だが**壊れやすい**（YouTube変更で頻繁に修正必要）。
- **キャッシュ戦略**: 生成はcronで定期（人気=時間毎、カタログ=日次等）。CDN edgeにTTL。クライアントもセッションキャッシュ。**三段キャッシュ**（build時 / CDN / client）。

### 5.5 「書き込み」問題への現実解（制約C2）

ワールド内から外部への書き込みは基本できない。要求機能を**現実的な選択肢**に割り当てる：

| 機能 | 素朴な期待 | 現実解 |
|------|-----------|--------|
| 人気動画（実測ベース） | 全インスタンスの再生数を集計 | **不可（in-world書込不可）**。→ キュレーション＋公開系データ（別途Webで集計）で"人気"を定義、または割り切って"編集部おすすめ" |
| 共有プレイリスト（誰でも作成） | 誰でも作って全世界に公開 | ①**インスタンス内共有**（同期のみ, その場限り）②**コード方式**（PL内容を短いコード化→ユーザーが手動共有→他者が貼付→復元。ただし中身はカタログ`videoId`に限る）③**コンパニオンWebアプリ**でログインして作成→JSON化→CDN（Phase4） |
| テレメトリ/学習データ | 履歴を自動送信 | **不可**。→ コンパニオンアプリで**明示オプトイン**したユーザーのみ（プライバシー配慮） |

> この制約は正直にプロダクト仕様へ反映する。「人気=実測」を安易に約束しない。

### 5.6 主要シーケンス

**(a) URL貼り付け再生（Phase1, サーバー不要）**
```mermaid
sequenceDiagram
  participant U as ユーザー
  participant V as UrlInputView
  participant A as AppController
  participant Q as QueueService
  participant P as PlaybackCore
  participant S as SyncService
  U->>V: URL入力(VRCUrlInputField)
  V->>A: Command: PlayUserUrl(vrcUrl)
  A->>Q: Enqueue(PlayableRef.UserInput)
  A->>P: LoadPlayable(ref)  (クールダウン考慮)
  P->>S: SetCurrent + RequestSerialization
  P-->>A: OnPlaybackChanged (event)
  A->>HistoryService: record(videoId)
```

**(b) カタログのおすすめ→再生（Phase2）**
```mermaid
sequenceDiagram
  participant R as RecommendService
  participant D as VRCStringDownloader
  participant C as CatalogService
  participant BW as BrowseView
  participant A as AppController
  participant P as PlaybackCore
  R->>D: GET popular.json
  D-->>R: videoIds[]
  R->>C: resolve meta(videoIds)
  R->>BW: render cards (event)
  BW->>A: Command: PlayById(videoId)
  A->>C: ResolvePlayable(videoId)
  C-->>A: PlayableRef.CatalogIndex
  A->>P: LoadPlayable(ref)
```

---

## 6. UI設計

### 6.1 情報設計（画面構成）

「発見し続ける」体験のため、**Now Playing を中心**に据え、周辺に発見系タブを配置。

```
┌───────────────────────────────────────────────┐
│  [ Now Playing ]  タイトル / チャンネル / シーク │
│  ▶ 映像スクリーン（RenderTexture）              │
│  ⏮ ▶⏸ ⏭   🔊──●──  ♡お気に入り  ＋キュー         │
├───────────────┬───────────────────────────────┤
│  タブ:         │  コンテンツ領域                 │
│  ● Up Next(Q) │  （選択タブの一覧をカード表示）  │
│  ● Browse     │   ┌─────┐┌─────┐┌─────┐       │
│    - Popular  │   │Card ││Card ││Card │        │
│    - Related  │   │thumb││thumb││thumb│        │
│    - Category │   │title││title││title│        │
│  ● Search     │   └─────┘└─────┘└─────┘       │
│  ● Favorites  │                                 │
│  ● History    │  [ URL貼り付け入力欄 ]  [再生]   │
│  ● Playlists  │                                 │
│  ● Settings   │                                 │
└───────────────┴───────────────────────────────┘
```

- **Up Next（キュー）**を常に近くに（"次を見続ける"の中核）。動画終了で自動的に次へ、視覚的に「次は何か」を提示。
- **Browse**＝Popular/Related/Category（Phase2）。Related は「今見ている動画の隣接」を常時サジェスト＝YouTube的体験。
- **Search**＝**ローカル検索**（DL済みカタログ内の文字列マッチ）。C1により無限Web検索は不可のため、対象を明示（"カタログ内検索"）。
- **Favorites/History**＝PlayerDataから（Phase1から可能）。
- **Settings**＝Untrusted URL案内、権限モード、音量、テーマ、Quest向け軽量化トグル。

### 6.2 コンポーネント

| コンポーネント | 役割 | 実装上の要点 |
|---------------|------|-------------|
| `VideoCard` | サムネ＋タイトル＋長さ＋♡＋＋キュー | クリックで `videoId` をCommand化。**プール必須** |
| `ListPool` | カードの再利用プール | 可視分だけ生成、スクロールで再利用（Udonは生成が重い） |
| `UrlInputView` | `VRCUrlInputField` ラップ | 貼り付け→即再生 or キュー追加。中身文字列は読めない前提 |
| `Seekbar` | シーク/進捗 | 所有者のみドラッグ可（権限）。時刻同期と連動 |
| `Toast` | 通知（クールダウン中/エラー/権限無し/設定案内） | ノンブロッキング |
| `PermissionBadge` | 現在の操作可否表示 | master/anyone/whitelist |

### 6.3 GUI↔ロジック接続（分離の担保）

- View は起動時に `EventBus` を購読、`OnXxxChanged` で**自分の担当領域だけ再描画**。
- 操作は必ず `AppController` の Command を呼ぶ（サービス直叩き禁止）。
- View はサービスの**公開読み取り専用データ**（`DataList`等）を参照して描画。ロジックはViewを一切参照しない。

### 6.4 プラットフォーム/アクセシビリティ

- **Quest/Android**: サムネ枚数・解像度を削減、AVProのバッファ設定調整、一部URL非対応を前提にエラー時スキップ。設定で自動軽量化。
- **VR/デスクトップ**: レーザーポインタ操作前提の当たり判定サイズ、テキスト可読性、コントラスト。
- **多言語(i18n)**: 文言を `Theme`/`Locale` 定数に外出し（Phase3+）。

---

## 7. フェーズ別開発ロードマップ

> **改訂 v0.2**: プロダクトビジョン（§0.0「メディアプラットフォーム」）に合わせ、(1) 冒頭に **Phase0 技術検証(PoC)** を追加、(2) MVP後の優先を「発見系」より **VRならではの共有体験** に変更した。当初依頼のPhase2（発見系）以降は1つずつ後ろへずらしている。当初の機能グループ自体は削っていない。

| Phase | スコープ | サーバー | 主要モジュール | 主リスク | 完了条件（Doneの定義） |
|------|---------|---------|---------------|---------|----------------------|
| **0 (PoC)** | 設計がUdon上で本当に成立するかの技術検証（機能追加ではない） | 一部で試験用JSON | 検証用の最小scene群 | C1 / 同期 / PlayerData / StringDownloader / Quest | 全 **P0/P1** 項目が「成功条件」を満たす、または代替案が確定 → 詳細 **[phase0-poc.md](./phase0-poc.md)** |
| **1 (MVP基盤)** | URL再生 / 履歴 / お気に入り / キュー / 連続再生 / 終了後自動再生 | **不要** | Playback, Queue, History(PlayerData), Favorites, Sync, 基本UI, BackendAdapter | クールダウン, 同期収束, PlayerData容量 | 貼付URLが**インスタンス同期で**再生・自動送りされ、履歴/お気に入りが**再入場後も保持** |
| **2 (VR共有体験 ★優先)** | 共有キュー / リクエスト / 投票（次に見る動画を多数決） / DJモード（進行役の権限委譲） | 不要（同期のみ） | Queue拡張, VoteService, DJ/PermissionService拡張, 共有UI | 同期帯域, 権限/グリーフィング, 公平性 | 複数人で**キューを共同編集**し、**投票で次が決まり**、DJ交代が破綻なく回る |
| **3 (発見系)** | 関連 / おすすめ / 人気 / カテゴリ / 最近再生(共有) | **CDN静的JSON(読取)** | Catalog, Recommend, Thumbnail, BrowseView | Untrusted URL設定OFF, サムネ, C1のID解決 | カタログ内Browseが機能、**外部無しでもデグラデーション** |
| **4 (検索/PL)** | 検索(ローカル) / プレイリスト(個人) / 共有PL(コード or 同期) / シャッフル / リピート / ランダム | 静的JSON | Search, Playlist, Queue拡張 | C1(検索はカタログ限定), 共有PLの書込制約(C2) | カタログ内検索＋個人PL＋シャッフル/リピートが動作 |
| **5 (AI)** | AIおすすめ / 履歴からの推薦 / ジャンル学習 / 時間帯おすすめ | **バックエンド＋コンパニオン(任意)** | Recommend拡張, backend/companion | 個人化の履歴取得(C2), プライバシー | 時間帯/コンテンツベースのおすすめ配信、オプトイン個人化が別導線で成立 |

**フェーズ境界の判断基準**: 「前Phaseが**外部依存無しで安定**してから次へ」。特にPhase1は完全自己完結で"単体で価値がある"状態にする。**Phase0を通過しない限りPhase1に進まない**（設計前提の崩れを早期に検知するため）。

### 7.1 なぜ「VR共有体験」を発見系より先にするのか

3基準（§0.0）に照らすと、共有キュー・投票・DJモードは「**VRだから価値がある(①)**」「**複数人で楽しめる(②)**」の両方を最も強く満たす。一方、発見系（おすすめ/検索）はWeb体験の模倣に近く①がやや弱い。メディアプラットフォームとしての差別化は**社会的体験**にあるため、そこを先に厚くする。なお発見系の同期基盤（キュー同期・権限）はPhase2で先に固まるため、Phase3の実装も楽になる。

---

## 8. 技術的リスクと対策

| ID | リスク | 影響 | 可能性 | 対策 | 関連Phase |
|----|--------|------|-------|------|-----------|
| R1 | 実行時に任意VRCUrl生成不可(C1) | DL URLを再生できない／自由検索不可 | 確実 | PlayableRef/DisplayMeta分離、bakedカタログ＋ユーザー貼付、検索はカタログ内限定 | 全 |
| R2 | 外部通信GETのみ・書込不可(C2) | 人気実測・共有保存・学習の自動化不可 | 確実 | 読取専用設計、書込はコンパニオン/コード方式へ分離、"人気=キュレーション"と定義 | 2,3,4 |
| R3 | Untrusted URL 設定OFF(C3) | 外部JSON/サムネ届かない | 高 | 設定案内UI、外部無しでも動くデグラデーション、必須データはbake | 2+ |
| R4 | yt-dlp/YouTube仕様変更で解決崩れ | 再生不能 | 中〜高 | 複数ソース対応、AVpro優先、エラー自動スキップ、カタログ更新運用 | 全 |
| R5 | 動画ロードのクールダウン(約5s) | 連続スキップ失敗 | 高 | デバウンス、内部キューで間引き、UIで残り時間提示 | 1+ |
| R6 | 同期帯域/サイズ上限 | 大キュー/PLが乗らない | 中 | ID/index同期、上限＋チャンク、behaviour分割 | 1+ |
| R7 | PlayerData容量上限 | 履歴/お気に入り欠落 | 中 | ID保存のみ、リングバッファ、書込頻度抑制 | 1+ |
| R8 | YouTube API quota / 関連API廃止 | メタ/検索/関連が限定 | 高 | 静的生成＋三段キャッシュ、自前関連ロジック、Invidious/Piped自ホスト | 2,4 |
| R9 | Udonの実行性能 | UIジャンク/フレーム落ち | 中 | イベント駆動、プーリング、JSON/サムネ数制限、Update回避 | 全 |
| R10 | Quest/Android制約 | 一部機能/URL不可、メモリ不足 | 高 | プラットフォーム分岐、軽量モード、サムネ削減 | 全 |
| R11 | 規約/著作権(スクレイピング, 共有PL) | アカBAN/法的リスク | 中 | 公式API準拠 or 自ホストInvidious、ToS順守、共有PLに通報/削除運用 | 2,3,4 |
| R12 | グリーフィング（キュー荒らし等） | 体験毀損 | 中 | 権限モード、レート制限、master override、URLブロック | 1+ |
| R13 | 既存プレイヤーとの競合/二重管理 | 音声/同期の衝突 | 中 | アダプタで下位エンジンを一元管理、同時使用ガイドライン | 全 |

---

## 9. MVPとして最初に実装すべき最小機能

### 9.1 スコープ（In / Out）

**In（Phase1）**
- `VRCUrlInputField` によるURL貼り付け再生（AVPro優先, Unity fallback）
- 再生制御: play/pause/seek/volume、**インスタンス同期**（所有者追従＋`ServerTime`時刻同期）
- **キュー**（追加/削除/並替/次へ）＋**連続再生**＋**終了後自動再生**（`OnVideoEnd`→次）
- **履歴**（PlayerDataで永続, リングバッファ）／**お気に入り**（PlayerData）
- 権限モード（master / anyone）最小版、クールダウンのデバウンス、基本UI（Now Playing＋Up Next＋Favorites/History）
- **GUI/ロジック分離**（EventBus＋Command）と**BackendAdapter**（互換の土台）を最初から入れる

**Out（Phase1では作らない）**
- 外部サーバー/JSON、関連/おすすめ/人気/カテゴリ、検索、共有プレイリスト、AI、サムネの外部DL（履歴/お気に入りは**テキスト表示**で可、サムネはカタログ導入後）

### 9.2 最小クラスセット

`AppController`, `EventBus`, `PlaybackCore`, `BackendAdapter`(AVPro/Unity), `TimeSync`, `QueueService`, `HistoryService`, `FavoritesService`, `PlayerDataStore`, `SyncService`, `OwnershipManager`, `PermissionService`(最小), `NowPlayingView`, `QueueView`, `UrlInputView`, `Toast`, `Seekbar`, `VideoCard`(テキスト主体), `ListPool`

### 9.3 受け入れ基準（Doneの定義）

1. 2人以上の同一インスタンスで、貼り付けURLが**全員同じ位置で**再生される（許容ズレ ±0.5s目安）。
2. 動画終了で**自動的にキュー次へ**進む。キュー空なら停止（or リピート設定に従う）。
3. 履歴・お気に入りが**退出→再入場後も保持**される。
4. 連打・高速スキップでクラッシュせず、クールダウン中はUIで通知。
5. UI（View）を1つ差し替えてもロジックが無改変で動く（分離の検証）。
6. 外部サーバー・外部通信を**一切使わず**上記が成立。

### 9.4 なぜこれがMVPとして正しいか

- **サーバー不要**で完結＝運用コスト0・障害点最少で"まず動く価値"を出せる。
- キュー＋連続再生＋自動再生＋履歴＋お気に入りだけで、**既存の素朴なプレイヤーを既に上回る**（"次を見続ける"の骨格が完成）。
- 分離・アダプタ・EventBus を**初手で入れる**ことで、Phase2以降の増築が"追加"だけで済む。

---

## 10. 将来的な拡張案

**VR共有体験の深化（メディアプラットフォームの核・Phase2の先）**
- 複数DJ / DJキュー交代制、リクエストボード（"みんなのリクエスト"を可視化）
- リアクション/エモートの同期、拍手・盛り上がりメーター（"今この空間の一体感"）
- 視聴ルーム/チャンネル分け、"今みんなが見ている"ライブ感の演出
- 投票の発展（スキップ投票、次ジャンル投票、"もう1回"投票）
- セッションのアーカイブ（今日流れた曲リストを履歴として振り返る）
> いずれも3基準（VR価値/複数人/拡張性, §0.0）を満たすかで採否を判断する。

**短期（発見系の延長・Phase3〜4）**
- カタログのコミュニティ拡張運用（prefab更新／作者向けカタログ編集ツール `tools/`）
- サムネ・多言語・テーマ（`Theme`外出し）、Quest自動軽量化の高度化
- ローカル検索の高度化（ジャンル/チャンネル絞り込み、ソート）

**中期**
- **プラグインAPI**: サードパーティが `IService` 相当の規約（コマンド/イベント名）に沿って独自Viewやおすすめ源を追加できる拡張点を公開
- **コンパニオンWebアプリ**（`backend/companion`）: ログインして個人プレイリスト作成→CDN配信、オプトインで履歴連携（C2の書込問題を別導線で解決）
- 共有プレイリストの「コード方式」正式化（カタログ`videoId`限定・通報/削除運用付き）

**長期（Phase5: AI）**
- **AIおすすめはバックエンドで実行**（Udon内不可）。コンテンツベース類似（メタ/ジャンル/共起）を事前計算しCDN配信。
- **時間帯おすすめ**: サーバーが時間帯別キュレーションJSONを配信（ユーザーデータ不要で実装容易＝費用対効果高）。
- **個人化（履歴ベース推薦・ジャンル学習）**: オプトインユーザーの履歴をコンパニオン経由で取得→サーバーで学習→その人向けJSON。プライバシー同意・削除権を前提。
- 音楽モード（音声のみ/歌詞/連続ミックス）、"ラジオ"的無限自動キュー補充。

---

## 付録A. 既存VRChat VideoPlayerとの互換性方針

- **抽象アダプタ `BackendAdapter`** を最初から挟み、上位（PlaybackCore以上）は具体エンジンを知らない。
- 標準に準拠: 入力は `VRCUrl`、映像出力は **RenderTexture/Material**、音声は **AudioSource**。これにより多くのワールド資産と接続可能。
- 具体アダプタ（`Compat/`, 任意）:
  - **USharpVideo**: 公式U#実装。APIを叩く/イベントを橋渡し。
  - **ProTV (Texel)**: プラグイン機構が豊富。Smart層を"UI/discoveryプラグイン"として載せる案も。
  - **VideoTXL**: 同様にソース/スクリーン管理を委譲。
- 方針: **競合を避けるため下位エンジンは常に1つ**をアダプタ経由で一元管理（R13）。同時使用時のガイドラインを文書化。

## 付録B. 用語集

| 用語 | 意味 |
|------|------|
| Udon / UdonSharp(U#) | VRChatのスクリプト基盤／C#で書いてUdonにコンパイルする仕組み |
| `VRCUrl` | VRChatのURL型。**実行時に任意文字列から生成不可**（C1の核心） |
| `VRCStringDownloader` / `VRCImageDownloader` | 文字列/画像をGETするAPI |
| `VRCJson` | UdonでJSONを`DataToken`に変換するパーサ |
| `DataList`/`DataDictionary` | Udonの動的コレクション（List/Dictの代替） |
| PlayerData | プレイヤー単位の永続化ストレージ（履歴/お気に入りに好適） |
| manual sync | 明示`RequestSerialization`で同期する方式（大きめデータ向け） |
| `ServerTime` | 全員共通の基準時刻。再生位置合わせに使用 |
| PlayableRef / DisplayMeta | 本設計独自: 再生用参照 / 表示用メタ（C1対策の分離） |

## 付録C. 要検証事項（SDKバージョン依存）

> 数値・可否はVRChat SDKの版で変わる。**実装着手時に最新SDKで再確認**する項目。

| ID | 検証項目 | 現時点の想定 |
|----|---------|-------------|
| C-U1 | 実行時 `VRCUrl` 生成の可否、`VRCUrl` 文字列読取(`.Get()`)の可否 | 生成不可・読取不可（設計はこの前提）。緩和されていれば設計を有利化できる |
| C-P1 | PlayerData 総容量・キー単位上限 | 合計 数十KB〜100KB程度 |
| C-S1 | manual sync の1 behaviour/1プレイヤーのバイト上限 | 数KB〜。超過は分割 |
| C-V1 | 動画ロードのクールダウン秒数 | 約5秒 |
| C-T1 | Untrusted URL 設定の適用範囲（video/string/image別）とVRChat trustedドメイン一覧 | 独自ドメインは要設定ON |
| C-Y1 | YouTube Data API のquota/関連API廃止状況、Quest上のURL解決対応範囲 | quota厳しい・`relatedToVideoId`廃止・Quest制限あり |

## 付録D. 未決定事項・レビュー論点

1. **カタログの運用主体**: 作者固定か、コミュニティ投稿を受けるか（後者はモデレーション設計が要る）。
2. **共有プレイリスト**: 「インスタンス同期のみ」「コード方式」「コンパニオン」のどこまでを正式サポートにするか。
3. **既存プレイヤー互換の深さ**: 独自エンジン一本化 vs 主要3プレイヤーのアダプタ提供、どこまでやるか。
4. **"人気"の定義**: 実測不可を踏まえ、キュレーション/外部集計のどちらを採るか。
5. **配布形態**: VCC(UPM)パッケージ配布か、prefab同梱の.unitypackageか、両対応か。
6. **Quest対応の優先度**: MVPから対応するか、PC先行か。

---

*本書はレビュー用ドラフトです。付録Dの論点についてご判断いただければ、設計を確定し実装フェーズ（まずPhase1 MVP）に進みます。*
