# EIGHTAIDLib 構造・利用ガイド

この資料は EIGHTAIDLib サブモジュール自身の構造と、ゲームプロジェクトから安全に利用するための境界を示します。本体固有のゲームフロー、Scene、保存形式、カード仕様はこのサブモジュールに入れません。

## 責務

| 領域 | 主な場所 | 提供するもの |
| --- | --- | --- |
| Audio | `Scripts/Audio/`、`Scripts/AudioSync/` | `SoundControllerBase`、音声同期の基盤 |
| UI | `Scripts/UI/` | `NavigationScope`、会話表示、UI部品・選択補助 |
| Input | `Scripts/InputSystem/` | 入力種別・デバイス判定の共通型 |
| Effect | `Scripts/Effect/` | 揺れ、UI遷移、ポストプロセス補助 |
| Utility | `Scripts/Utilty/` | Singleton、CSV、保存基底、ログ、拡張 |
| Localization | `Scripts/Localization/` | ローカライズの共通サービスとBinder |
| Debug | `Scripts/Debug/` | デバッグコマンドとシナリオテスト基盤 |
| Analytics | `Scripts/Analytics/` | 展示ログの共通記録 |
| StoryGraph | `StoryGraph/` | ノードグラフのRuntimeとEditor。詳細は`StoryGraph/README.md` |
| Editor | `Editor/` | 再利用可能なUnity Editorツール |

展示ログのライターは通常 `Application.persistentDataPath/ExhibitionLogs` を使う。Editor限定の `EditorLogDirectoryOverride` は入力E2Eなどで既存ログを変更しないための一時出力先であり、ビルドには含まれない。`ExhibitionLogManager.TryGetActiveSession` は有効なプレイ中だけ既存のセッションIDと端末IDを返し、戦闘リプレイとの対応付けに使う。プレイを開始・終了したり新たなIDを作ったりしない。

## 本体との境界

- 本体は `Assets/Scripts/`、ライブラリは `Assets/Scripts/EIGHTAIDLib/` に置く。
- ライブラリはゲーム固有のController、Scene名、ScriptableObject、保存項目、アセットパスを参照しない。
- 本体はライブラリの公開APIを利用し、ライブラリ内部へゲーム固有の分岐を追加しない。
- `SoundControllerBase`のような基盤を拡張する場合、ゲーム固有のID・保存・演出判断は派生側へ置く。
- UnityのRuntimeコードとEditorコードを混在させない。

## よく使う入口

- UIモーダル・選択範囲: `Scripts/UI/NavigationScope.cs`
- サウンド基盤: `Scripts/Audio/SoundControllerBase.cs`
- UI演出: `Scripts/Effect/UIEffectTransitionUtility.cs`、`TransformShakeUtility.cs`
- ローカライズ: `Scripts/Localization/README.md`
- デバッグコマンド: `Scripts/Debug/Core/DebugCommandRegistry.cs`
- コマンドUI: `Scripts/Debug/UI/RuntimeDebugPanel.cs`（初回表示時に構築、分類は `大分類 / 細分類`）。`RuntimeDebugCommandRow`を表示範囲だけ再利用し、EventSystemの選択・上下移動をコマンド詳細へ接続する。`DebugUiFactory.CreateScrollContent`の`automaticLayout=false`で手動配置する。既定値は従来の自動Layout。検索条件の共有には`DebugCommandRegistry.MatchesSearch`を使う。大分類の表示順はホストが`SetCategoryOrder`で指定でき、省略時はカテゴリ名順。Canvas参照は`RuntimeDebugPanel.DebugCanvas`から取得でき、未構築時はnull。
  - コマンドUIは初回の枠表示と一覧生成を別フレームに分け、候補欄は条件付き表示時に取得する。候補ポップアップは背後のポインター入力を遮断し、閉じた時の選択元へ戻す。引数の候補を確定したあとは、選択元にフォーカスがある状態でもEnterで実行できる。閉じる操作と静止中のホバーを遮断し、次のクリック・スクロール、またはボタン解放後の6pxより大きな移動で解除する。Input Systemの`onAfterUpdate`でEventSystemのRaycast前に解除し、同じ位置の再クリックや移動と同時のクリックも受け付ける。大分類の登録順の配色はボタン・行の分類名・詳細へ共用する。`DebugUiFactory`のボタン・入力欄は選択・ホバー時の色を共通設定する。
  - シナリオテスト: `Scripts/Debug/ScenarioTests/DebugScenarioTestPanelSpec.md`

## 変更時チェック

1. 本当に複数プロジェクトで再利用でき、ゲーム固有状態を持たないか確認する。
2. 公開APIを変更する場合、利用側プロジェクトを検索し、破壊的変更なら移行方法をREADMEまたは専用資料へ記載する。
3. Unity APIを使うRuntimeコードはEditor依存を持たないことを確認する。
4. `NavigationScope`、Audio、Debugなど既存利用者の多い型は、利用側の回帰確認を行う。
5. クラスの責務、公開API、フォルダ構成、利用手順が変わる場合はこの資料と該当領域のREADMEを同じ変更で更新する。

## サブモジュールの運用

- サブモジュール内の変更は、サブモジュール側でコミットしてから、本体リポジトリには参照コミットの更新として反映する。
- 本体とライブラリにまたがる変更は、両方の資料を更新し、どちらが責務を持つかを明記する。
- このサブモジュールに既存の未コミット変更がある場合、それらを無関係な整理作業に含めない。

## デバッグ検索と用途

`Scripts/Debug/Core/DebugSearch.cs`はコマンド・シナリオ共通の複数語AND検索と文字幅正規化を提供する。別名はゲーム側の起動登録で`DebugSearchQuery.RegisterSynonyms`へ渡す。`DebugCommand.SearchFields`は引数名を、`DebugScenarioTestCase.SearchFields`は手順・使用コマンドIDを含む。F1・F2の検索範囲は全分類／現在の分類で切替可能。シナリオの`Usage`は自動検証・操作開始用・演出確認を区別する表示情報で、テストID・実行コマンドは維持する。
