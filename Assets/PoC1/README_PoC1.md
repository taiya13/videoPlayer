# PoC-1 セットアップ手順（単一スクリプト版・v2）

証明すること:
> DisplayMeta（videoIdのみ）と baked VRCUrl[]（再生実体）を分離しても、
> videoId → index → VRCUrl の解決で正常に動画を再生できる。
> カタログ未登録ID（VID_X）は必ず「再生不可」と判定される。

使うファイルは **`Poc1Main.cs` 1本だけ**。Editor拡張・TMPro・JSON・他スクリプト参照は一切なし。

---

## STEP 0. 環境チェック（最初にこれ。1分）

1. Project ウィンドウで右クリック → **Create > U# Script** → 名前を `Hello` にして作成。
2. 空の GameObject に **Add Component → Hello** を付ける。
3. 結果を見る:
   - **警告なし** → 環境は正常。STEP 1 へ（Helloは削除してよい）。
   - **「program source reference is not valid」が出る** → 環境が壊れています。
     コードでは直せません。以下を実施:
     1. Unityを閉じる
     2. VCC (Creator Companion) → 対象プロジェクト → **VRChat Worlds SDK を Remove → 再度 Add**
     3. プロジェクト内の **Library フォルダを削除**
     4. Unityを開き直す（数分待つ）→ STEP 0 をやり直し

> このSTEP 0が通らない限り、どんなスクリプトを入れても同じエラーになります。

## STEP 1. スクリプト導入（重要: 作り方に意味があります）

1. Project ウィンドウで右クリック → **Create > U# Script** → 名前を **`Poc1Main`** にする
   （この正規手順で作ると UdonSharp が ProgramAsset を確実に生成します。
   .cs ファイルを外から放り込むより安全です）。
2. できた `Poc1Main.cs` をダブルクリックで開き、**中身を全部消して**、
   提供された `Poc1Main.cs` の内容を**丸ごと貼り付けて保存**。
3. Unityに戻りコンパイルを待つ。**Consoleに赤エラーが無いこと**を確認。

## STEP 2. 解決テスト（URL不要・追加設定ゼロ）

1. シーンに VRCWorld（Scene Descriptor）があること（テンプレのデフォルトシーンでOK）。
2. **Cube を作成**（Colliderが最初から付いている）→ **Add Component → Poc 1 Main**。
   - 警告が出ないこと（出たら STEP 0 へ戻る）。
3. Playボタン（ClientSim）を押す → Console に以下が出れば **解決ロジックの検証成功**:

```
[PoC1] self-test: resolved=3 notFound=1 (kitai: 3 / 1)
```

## STEP 3. 再生テスト（実URLを使用）

1. 空の GameObject を作成 → **Add Component → VRC Unity Video Player**
   （YouTubeを使う場合は **VRC AVPro Video Player** を推奨）。
2. Cube の `Poc1Main` の **Video Player** 欄に、そのオブジェクトをドラッグ。
3. `Catalog Urls` に **実在する動画URLを3本**入力（Size=3）。
   `Catalog Video Ids` は既定で VID_A / VID_B / VID_C（URLと同順）。
4. **VRChat SDK → Build & Test** で起動（YouTube等はエディタPlayでは再生されません）。
5. Cubeをクリック（Interact）するたびに A → B → C → X の順で処理:
   - A/B/C: `resolve OK -> index N` → `VideoStart! elapsed=NNNms <<< SAISEI SEIKOU`
   - X: `NOT in catalog -> saisei fuka`（再生されない = 正しい）

※ 映像スクリーンが無くても、ログと音声で再生成功は判定できます（PoCとしては十分）。
  映像を見たい場合のみ Screen（Quad + マテリアル）を追加してください。

## 成功条件チェックリスト

- [ ] `self-test: resolved=3 notFound=1`（videoId→index 解決 100%）
- [ ] VID_A/B/C で `VideoStart!` が出て動画が再生される
- [ ] VID_X は必ず「NOT in catalog」（誤再生なし）
- [ ] Console に ERROR / 例外なし
- [ ] `elapsed=NNNms`（再生開始までの時間）を記録

## トラブル時

| 症状 | 対処 |
|---|---|
| STEP 0 の Hello から警告 | 環境問題。STEP 0 の VCC 再インストール手順へ |
| VideoError: AccessDenied | クライアントの Allow Untrusted URLs 設定をON |
| VideoError: RateLimited | 動画切替は約5秒間隔を空ける（連打しない） |
| VideoError: InvalidURL / PlayerError | URLを別の動画に差し替え。YouTubeなら AVPro 版プレイヤーを使用 |
| Playで再生されない | 仕様です。Build & Test で確認 |
