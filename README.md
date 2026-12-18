# Continuous Screenshot

PrtSc キーで撮影し、その場でファイル名を付けて好きなフォルダに保存できる Windows 用の常駐アプリです。

## できること

- **PrtSc キーで撮影**：押すと画面が固まり、そのつど撮影範囲を選べます。
  | 操作 | 撮影範囲 |
  | --- | --- |
  | ドラッグ | 選んだ範囲 |
  | クリック | クリックしたモニター全体 |
  | Enter / Space | 全モニター |
  | Esc / 右クリック | キャンセル |
- **保存ダイアログ**：プレビューを見ながら、ファイル名・形式（PNG / JPG）・保存先フォルダを指定します。
  - 前回の保存先と形式を覚えています。
  - ファイル名の初期値は `screenshot_日付_時刻` で、全選択された状態なのですぐに入力できます。
  - 同じ名前のファイルがあるときは、上書きするか確認します。
  - 「クリップボードにもコピーする」も選べます。
- **連番モード**：ダイアログを出さずに `会議_001.png`、`会議_002.png`… と自動保存します。
  - 撮影範囲は通常どおり毎回選べます。
  - 番号はフォルダ内にある既存ファイルの続きから振られるので、上書きしません。
  - 保存すると通知が出て、通知をクリックするとエクスプローラーでそのファイルが開きます。
- **タスクトレイに常駐**します。右クリックメニューで次の操作ができます。
  - 撮影
  - 連番モードの切り替えと設定
  - 保存フォルダを開く
  - Windows の起動時に開始
  - 終了

## 入手方法（.exe のダウンロード）

1. GitHub のリポジトリで **Actions** タブを開き、いちばん新しい「Build」の実行結果を開きます。
2. 下にある **Artifacts** から `ContinuousScreenshot-win-x64` をダウンロードして展開します。
3. `ContinuousScreenshot.exe` を好きな場所に置いて実行します。.NET のインストールは不要です。

`v1.0.0` のようなタグを push すると、Releases ページにも .exe が添付されます。

> 署名していない .exe なので、初回起動時に「Windows によって PC が保護されました」と表示されることがあります。その場合は「詳細情報」→「実行」で起動してください。

## 初回の設定（Windows 11）

Windows 11 では、PrtSc キーが「Snipping Tool（切り取り & スケッチ）」に割り当てられています。このアプリは PrtSc を横取りするので、通常はそのままでも動きます。Snipping Tool も一緒に起動してしまう場合は、次の設定をオフにしてください。

**設定 → アクセシビリティ → キーボード →「Print Screen キーを使用して画面キャプチャを開く」**

## 設定ファイル

設定は `%APPDATA%\ContinuousScreenshot\settings.json` に保存されます。ファイル名の初期値は、ここにある `FileNameTemplate` で変更できます（例: `"資料_{0:yyyyMMdd_HHmmss}"`）。

## 開発者向け

- C# / .NET 8 / Windows Forms（`src/ContinuousScreenshot`）
- ビルド: `dotnet publish src/ContinuousScreenshot/ContinuousScreenshot.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish`

| ファイル | 役割 |
| --- | --- |
| `KeyboardHook.cs` | 低レベルキーボードフックで PrtSc を検知 |
| `ScreenCapture.cs` | 全モニターの撮影と切り出し |
| `CaptureOverlayForm.cs` | 範囲・モニターを選ぶ全画面オーバーレイ |
| `SaveDialogForm.cs` | ファイル名・保存先ダイアログ |
| `SequenceSettingsForm.cs` | 連番モードの設定 |
| `TrayApplicationContext.cs` | トレイ常駐と全体の流れ |
