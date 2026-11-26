# HeadMetrics

HeadMetrics はプレイ中の頭の傾きと位置を測る PC 版 Beat Saber 用の MOD です。リザルト画面では、頭が左右どちらに傾いていたかを平均角度で確認できます。プレイエリアのどこに長くいたかはヒートマップで、曲の途中で頭の傾きや向きがどう変わったかは 3 軸のグラフで振り返れます。

![HeadMetrics のリザルトパネル。頭の傾きは平均で右に 7.9°。下段のグラフは角度の推移を、ヒートマップは頭の位置を示す。](docs/results-panel.png)

## インストール

1. 使っている Beat Saber のバージョンに合う BSIPA と BeatSaberMarkupLanguage（BSML）をインストールします。[BSManager](https://github.com/Zagrios/bs-manager) を使うと、ゲームのバージョンごとに MOD を管理できます。
2. Beat Saber を終了し、ファイル名の末尾にゲームのバージョン番号が付いた HeadMetrics の ZIP を選びます。たとえば Beat Saber 1.40.8 なら `HeadMetrics-v0.2.1-bs1.40.8.zip` です。
3. ZIP を `Beat Saber.exe` と同じフォルダーに展開します。ゲームフォルダー直下の `Plugins` に `HeadMetrics.dll` があれば導入完了です。

ゲームを起動して Solo で 1 曲プレイしてください。測定は自動で始まり、クリアまたは失敗するとリザルト画面の右上にパネルが表示されます。Practice・Party・Campaign も測定対象です。

### 対応バージョン

| Beat Saber（PC 版） | ビルドに使用した BSML |
| --- | --- |
| 1.29.1 | 1.6.10 |
| 1.34.2 | 1.8.1 |
| 1.36.2 | 1.11.4 |
| 1.37.1 | 1.11.4 |
| 1.39.1 | 1.12.4 |
| 1.40.8 | 1.12.5 |

表の 6 バージョンにはそれぞれ専用の ZIP があります。1.34.2 と 1.40.8 ではデスクトップモードでリザルトが表示されることと、パネルの配置を調整できることを確認しています。ほかの 4 バージョンで確認したのはビルドのみです。実機でのヘッドセットの測定精度とコントローラー操作は未検証です。

## リザルトの読み方

| パネルの表示 | 読み方 |
| --- | --- |
| Mean roll / Mean absolute | Mean roll は左右の向きを含めた傾きの平均、Mean absolute は傾きの大きさの平均です。右に 10°、左に 10° 傾いた状態を同じ時間だけ保つと、Mean roll は 0°、Mean absolute は 10° です。 |
| Roll deviation | 頭の傾きが左右にどれだけばらついたかを標準偏差で示します。同じ角度を保つほど値は小さくなります。 |
| Head angles | 頭を左右に傾けた角度（Roll）、上下を向いた角度（Pitch）、左右を向いた角度（Yaw）が曲の途中でどう変わったかを示します。破線は各軸の平均です。 |
| Left / right・Front / back・HMD height | プレイエリアの中心を基準に、頭の平均位置を左右（Left / right）と前後（Front / back）で示します。HMD height は床からヘッドセットまでの高さの平均です。床の位置を取得できないときは高さの欄に `Unavailable` と表示されます。 |
| Position heatmap | 頭の位置を真上から見た図です。図の上側がプレイエリアの正面で、マスが明るいほどその位置に長くいたことを示します。十字はプレイエリアの中心、ひし形は頭の平均位置です。 |

ポーズ中やトラッキングが途切れた時間は集計から外れます。曲の途中でメニューに戻るとそのプレイの測定結果は破棄され、リトライすると測定が最初から始まります。

## パネルの配置

**Options → Mod Settings → HeadMetrics** を開くと、最初のプレイ前でもプレビューを見ながらパネルの配置を調整できます。初期位置はリザルト画面の右上です。BeatSaviorUI と併用すると、そのスコアグラフの上に HeadMetrics のパネルが並びます。[BeatSaviorUI と並べた表示例](docs/results-layout.png)

- 手で動かすには「Grab handle」をオンにし、プレビュー右端の水色のハンドルにポインターを合わせます。トリガーを押したまま手を動かすとパネルが移動し、手首を回すとパネルの角度が変わります。トリガーを離すと、その位置と角度でパネルが固定されます。[ハンドルの位置](docs/settings-preview.png)
- 「Panel placement」を開くと、位置（左右・上下・奥行き）、角度（ピッチ・ヨー・ロール）、大きさをスライダーで調整できます。手で動かした後でも微調整でき、「Reset panel placement」で初期配置に戻せます。[スライダーの画面](docs/panel-placement.png)

調整した配置は次のリザルトから使われ、ゲームを再起動しても保たれます。

## 測定データの保存

初期設定ではプレイごとに 1 ファイルをゲームフォルダー内の `UserData/HeadMetrics/<セッションID>.json` に保存します。ファイルには曲名・難易度・プレイ結果、姿勢と位置の統計、時系列データ（時間は秒、位置はメートル、角度は度）、ヒートマップのマスごとの滞在時間が含まれます。

結果をリザルト画面で見るだけなら、HeadMetrics の設定で「Save results locally」をオフにします。「Show results panel」でパネルの表示を、「Measure head movement」で測定のオン・オフを切り替えられます。

## ソースからビルドする

.NET 8 SDK、PowerShell、対象バージョンの Beat Saber を用意し、ゲームに BSIPA と BSML をインストールします。リポジトリのルートで次のコマンドを実行します。`GameVersion` はゲームのバージョン、`GameDir` はそのインストール先です。

```powershell
dotnet build -c Release -p:GameVersion=1.40.8 "-p:GameDir=D:\Games\Beat Saber"
```

DLL の出力先は `bin/Release/<バージョン>/HeadMetrics.dll` です。BSManager などでゲームをバージョン番号と同じ名前のフォルダーに入れている場合は、その親フォルダーを指定して配布用の ZIP を作れます。

```powershell
$env:BSManagerInstances = 'D:\BSManager\BSInstances'
.\build\Package.ps1 -GameVersion '1.40.8'
```

ZIP の出力先は `artifacts/` です。

参照アセンブリでビルドする場合は、対象バージョンのファイルを `GameDir` の下に用意します。`IPA.Loader.dll` の配置先は `Beat Saber_Data/Managed`、`0Harmony.dll` と `Newtonsoft.Json.dll` の配置先は `Libs` です。BSML を別の場所に置く場合は `PluginDir` に `BSML.dll` を含むフォルダーを指定します。バージョンごとのパスはリポジトリ直下の `GamePaths.props` にも設定できます。

測定ロジックのテストはゲームを起動せずに実行できます。

```powershell
dotnet run --project tests/HeadMetrics.Core.Tests.csproj -c Release
```
