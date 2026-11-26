# HeadMetrics

HeadMetrics は PC 版 Beat Saber 用の MOD です。曲をプレイすると、頭が平均で左右どちらに何度傾いていたか、プレイエリアのどこに長くいたかをリザルト画面で確認できます。曲の途中で姿勢がどう変わったかは、3 軸のグラフで振り返れます。

![HeadMetrics のリザルトパネル。平均の傾きは右に 7.9°。下段に角度の推移と頭の位置を示すヒートマップが並ぶ。](docs/results-panel.png)

## インストール

1. 使っている Beat Saber のバージョンに合う **BSIPA** と **BeatSaberMarkupLanguage（BSML）** をインストールします。バージョン別の MOD 管理には [BSManager](https://github.com/Zagrios/bs-manager) が使えます。
2. Beat Saber を終了し、ゲームと同じバージョン番号が末尾に付いた HeadMetrics の ZIP を選びます。たとえば Beat Saber 1.40.8 用のファイルは `HeadMetrics-v0.2.1-bs1.40.8.zip` です。
3. ZIP を `Beat Saber.exe` と同じフォルダーに展開します。その直下の `Plugins` フォルダーに `HeadMetrics.dll` が入れば導入完了です。

ゲームを起動して Solo で 1 曲プレイしてください。測定は自動で始まり、クリアまたは失敗すると右上にパネルが表示されます。Practice・Party・Campaign も測定対象です。

### 対応バージョン

| Beat Saber（PC 版） | ビルドに使用した BSML |
| --- | --- |
| 1.29.1 | 1.6.10 |
| 1.34.2 | 1.8.1 |
| 1.36.2 | 1.11.4 |
| 1.37.1 | 1.11.4 |
| 1.39.1 | 1.12.4 |
| 1.40.8 | 1.12.5 |

上記 6 版に専用の ZIP があります。1.34.2 と 1.40.8 ではデスクトップモードでリザルト表示とパネルの配置操作を確認しています。ほかの 4 版はビルド確認までです。実機のヘッドセットでの測定精度とコントローラー操作は未検証です。

## リザルトの読み方

| パネルの表示 | 読み方 |
| --- | --- |
| Mean roll / Mean absolute | **Mean roll** は左右どちらに傾く傾向があるか、**Mean absolute** は方向を問わずどれだけ傾いたかを示します。左右に同じ時間だけ 10° ずつ傾くと、前者は 0°、後者は 10° です。 |
| Roll deviation | 左右の傾きのばらつき（標準偏差）。同じ角度を保つほど小さくなります。 |
| Head angles | 頭の傾き（Roll）、上下を向く角度（Pitch）、左右を向く角度（Yaw）の推移です。破線は各軸の平均を示します。 |
| Left / right・Front / back・HMD height | プレイエリアの中心から見た左右・前後の平均位置と、床からヘッドセットまでの平均の高さです。床の位置を取得できない場合、高さは `Unavailable` と表示されます。 |
| Position heatmap | 頭の位置を真上から見た図で、上がプレイエリアの正面です。明るいマスほど長く滞在した位置を表します。十字はプレイエリアの中心、ひし形は頭の平均位置です。 |

ポーズ中やトラッキングが途切れた時間は集計から外れます。途中でメニューに戻るとそのプレイの測定は破棄され、リトライすると新しく測定が始まります。

## パネルの配置

**Options → Mod Settings → HeadMetrics** を開くと、最初のプレイ前でもプレビューを見ながら配置を調整できます。初期位置はリザルトの右上で、BeatSaviorUI と併用するとスコアグラフの上に並びます。[BeatSaviorUI と並べた表示例](docs/results-layout.png)

- **手で動かす** — **Grab handle** をオンにし、プレビュー右端の水色のハンドルにポインターを合わせます。トリガーを押したまま手を動かすと位置が、手首を回すと角度が変わります。離すとその場に固定されます。[ハンドルの位置](docs/settings-preview.png)
- **スライダーで微調整する** — **Panel placement** を開くと、位置（左右・上下・奥行き）、角度（ピッチ・ヨー・ロール）、大きさを調整できます。手で動かした後も微調整でき、**Reset panel placement** で初期配置に戻せます。[スライダーの画面](docs/panel-placement.png)

配置は次のリザルトに反映され、再起動後も引き継がれます。

## 測定データの保存

初期設定では、1 プレイにつき 1 ファイルをゲームフォルダー内の `UserData/HeadMetrics/<セッションID>.json` に保存します。ファイルには曲名・難易度・プレイ結果、姿勢と位置の統計、時系列データ（秒・メートル・度）、ヒートマップの各マスの滞在時間が入ります。

リザルト画面で見るだけなら、HeadMetrics の設定で **Save results locally** をオフにします。パネルの表示は **Show results panel**、測定自体は **Measure head movement** で切り替えられます。

## ソースからビルドする

.NET 8 SDK、PowerShell、対象バージョンの Beat Saber を用意し、ゲームに BSIPA と BSML をインストールします。リポジトリのルートで、`GameVersion` にゲームのバージョン、`GameDir` にそのインストール先を指定します。

```powershell
dotnet build -c Release -p:GameVersion=1.40.8 "-p:GameDir=D:\Games\Beat Saber"
```

DLL の出力先は `bin/Release/<バージョン>/HeadMetrics.dll` です。BSManager などでゲームをバージョン番号ごとのフォルダーに置いている場合は、その親フォルダーを指定して配布 ZIP を作れます。

```powershell
$env:BSManagerInstances = 'D:\BSManager\BSInstances'
.\build\Package.ps1 -GameVersion '1.40.8'
```

ZIP は `artifacts/` に出力されます。参照アセンブリでビルドする場合は、`GameDir` の下に対象版の `Beat Saber_Data/Managed`（`IPA.Loader.dll` を含む）と `Libs`（`0Harmony.dll`、`Newtonsoft.Json.dll`）を用意します。BSML を別の場所に置く場合は、`PluginDir` に `BSML.dll` を含むフォルダーを指定します。バージョンごとのパスはリポジトリ直下の `GamePaths.props` に設定することもできます。

測定ロジックのテストはゲームを起動せずに実行できます。

```powershell
dotnet run --project tests/HeadMetrics.Core.Tests.csproj -c Release
```
