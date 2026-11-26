# HeadMetrics

PC 版 Beat Saber で、頭がどちらに何度傾いたか、プレイエリアのどこに長く立っていたかを測る BSIPA MOD です。Solo・Practice・Party・Campaign の楽曲を対象に、クリアまたは失敗するとリザルト画面の右上に姿勢・位置・時系列グラフが表示されます。BeatSaviorUI と併用すると、そのスコアグラフの上に並びます。

![ゲーム内のリザルト。テスト用の姿勢入力では平均 Roll は右に 7.9°。下段に3軸の角度グラフと位置ヒートマップが並びます。](docs/results-panel.png)

[BeatSaviorUI と併用したリザルト画面の配置を見る](docs/results-layout.png)

## インストール

1. BSManager などで、使うゲームのバージョンに対応した **BSIPA** と **BeatSaberMarkupLanguage (BSML)** をインストールします。
2. Beat Saber を終了し、ゲームのバージョンと一致する `HeadMetrics-v0.2.1-bs<バージョン>.zip` を `Beat Saber.exe` と同じフォルダーに展開します。配置先は `Plugins/HeadMetrics.dll` です。
3. ゲームを起動してソロで1曲プレイします。測定は自動で始まります。リトライすると新しい測定になり、途中でメニューへ戻ったプレイは破棄されます。

**Options → Mod Settings → HeadMetrics** で測定、リザルト表示、JSON 保存を個別に切り替えられます。この3項目の初期値はオンです。

### パネルの位置と角度を調整する

HeadMetrics の設定を開くと **HeadMetrics Preview** が表示されます。初回プレイ前から使えます。

- **コントローラーで配置する**　**Grab handle** をオンにし、プレビュー右端の水色のハンドルにポインターを合わせます。トリガーを押したまま手を動かすとパネルが移動し、手首を回すと向きも変わります。トリガーを離すと、その位置と角度で固定されます。ハンドルは設定プレビュー専用で、初期値はオフです。
- **数値で微調整する**　**Panel placement** を開き、左右・上下・奥行き、ピッチ・ヨー・ロール、大きさをスライダーで調整します。手で動かした後の位置と角度もここで確認できます。**Reset panel placement** で位置・角度・大きさを初期値に戻せます。

プレビューを設定画面の前に置くと、スライダーを読めるように表示が薄くなります。設定を閉じるとプレビューが消えます。次のリザルトには調整した配置が使われ、ゲームを再起動しても引き継がれます。

![HeadMetrics の設定画面。Grab handle をオンにすると、プレビュー右端にハンドルが現れます。](docs/settings-preview.png)

[位置・角度・サイズを微調整する画面を見る](docs/panel-placement.png)

## 結果の読み方

| 表示 | 意味 |
| --- | --- |
| Mean roll | 頭を右または左に傾けた角度の平均。HMD の絵もこの角度に傾きます。 |
| Mean absolute / Roll deviation | 傾いた大きさの平均と、Roll の標準偏差。左右に同じだけ傾くと Mean roll は 0° に近づいても、絶対値平均には傾いた量が残ります。 |
| Pitch / Yaw | 上下を向く角度と、プレイエリアの正面から左右を向く角度。 |
| Left / right・HMD height・Front / back | プレイエリア基準の平均位置（cm）。HMD height は床からヘッドセットまでの高さです。床基準を確認できた区間がなければ Unavailable と表示します。 |
| Head angles | 楽曲開始からの経過時間に沿った Roll・Pitch・Yaw。各段の角度目盛り、平均線、0° の基準線で比較できます。 |
| Position heatmap | 前方を上にした滞在時間の分布。十字はプレイエリアの中心、ひし形は測定中の平均位置です。 |

測定はフレームに同期し、目標は 60 Hz です。連続して姿勢を取得できた区間の両端に経過時間を半分ずつ配分します。ポーズや追跡喪失をまたぐ区間はグラフが途切れ、集計からも外れます。測定できた区間がないプレイではパネルとファイルは生成されません。

Roll は重力方向に対する傾斜、Yaw はプレイエリアの正面に対する角度です。両方とも円周統計で集計します。真上・真下を向いて左右方向が定まらないサンプルでは、その2軸を欠測として扱います。

## 保存データ

`UserData/HeadMetrics/<セッションID>.json` に1プレイ1ファイルで保存します。形式のバージョンは `schemaVersion` です。

- `metadata` に開始日時（UTC）、セッション ID、楽曲 ID・曲名、難易度、モード、ゲームと MOD のバージョンが入ります。`outcome` は `Cleared` または `Failed` です。
- `statistics` は6軸の平均、標準偏差、最小・最大、時間加重の第5・第95パーセンタイルを含みます。角度には絶対値平均もあります。円周上の範囲は平均方向を中心に並べるため、±180° をまたぐと数値上の最小と最大が逆転します。
- `series` は時刻（秒）、位置（m）、角度（°）の系列です。`segment` が変わる位置で測定が途切れています。右・上・前、および右傾斜・下向き・右向きが各軸の正方向です。欠測値は `null` です。
- `heatmap.cells` は一辺 5 cm のグリッドの X・Z インデックスと滞在秒数です。各セルの左下はインデックスに `cellSizeMeters` を掛けた位置です。`validSeconds` は有効時間、`sampleCount` は記録した姿勢の数です。

## ビルド

.NET 8 SDK と PowerShell を使用します。ゲーム本体の参照には対象バージョンのインストールを使います。BSIPA 適用後の `Beat Saber_Data/Managed`、`Libs`、対象版の `Plugins/BSML.dll` が必要です。

```powershell
# BSManager のバージョン別インストールがある場合
$env:BSManagerInstances = 'D:\BSManager\BSInstances'
dotnet build -c Release -p:GameVersion=1.40.8

# 個別のインストールを指定する場合
dotnet build -c Release -p:GameVersion=1.29.1 "-p:GameDir=D:\Games\Beat Saber 1.29.1"

# 主要4版のビルドと ZIP 作成
.\build\Package.ps1

# 追加のバージョンを指定する場合
.\build\Package.ps1 -GameVersion '1.36.2','1.39.1'

# ゲームを起動せずに測定ロジックを検証
dotnet run --project tests/HeadMetrics.Core.Tests.csproj -c Release
```

DLL は `bin/Release/<バージョン>/`、配布 ZIP は `artifacts/` に出力されます。ZIP の中身は `Plugins/HeadMetrics.dll` です。BSIPA manifest と設定画面の BSML は DLL に埋め込まれます。

インストール先が版ごとに異なる場合は、プロジェクト直下の `GamePaths.props` にパスを設定できます。ビルド専用の環境では、ゲームと版が一致する参照アセンブリ一式を `GameDir` に、対応版の BSML を含むフォルダーを `PluginDir` に指定します。参照アセンブリは beat-forge がバージョン別に公開しています。[beatsaber-stripped](https://github.com/beat-forge/beatsaber-stripped)

```xml
<Project>
  <PropertyGroup Condition="'$(GameVersion)' == '1.29.1'">
    <GameDir>D:\GameRefs\1.29.1</GameDir>
    <PluginDir>D:\ModRefs\1.29.1\Plugins</PluginDir>
  </PropertyGroup>
</Project>
```

## 対応状況

| Beat Saber（PC） | ビルドに使用したゲーム参照 | BSML |
| --- | --- | --- |
| 1.29.1 | 版指定の参照アセンブリ | 1.6.10 |
| 1.34.2 | ローカルのゲーム本体 | 1.8.1 |
| 1.36.2 | 版指定の参照アセンブリ | 1.11.4 |
| 1.37.1 | 版指定の参照アセンブリ | 1.11.4 |
| 1.39.1 | ローカルのゲーム本体 | 1.12.4 |
| 1.40.8 | ローカルのゲーム本体 | 1.12.5 |

1.29.1〜1.40.8 のうち表にないバージョンはビルド・動作とも未確認です。各版の BSIPA と BSML を用意し、同じソースから対象版を指定してビルドできます。

**動作確認の範囲**

- 1.34.2 と 1.40.8 のデスクトップ起動で、模擬コントローラー入力を使ってハンドルのつかみ・移動・回転・解除を確認しました。手で配置してからスライダーで微調整し、Practice のリザルトと再起動後にも同じ配置が使われることを確認しました。1.40.8 では BeatSaviorUI 1.0.3 と同時に表示しました。
- 1.40.8 ではテスト用の一定姿勢（右傾斜 10°）を入力して楽曲を再生し、Practice のクリア・失敗、ポーズと再開、Campaign の失敗、対応するリザルト画面での表示を確認しました。
- 実 HMD での OpenXR・旧 VR バックエンドの追跡、Room Adjust 適用後の実測値、VR 内での距離感と実機コントローラーでのハンドル操作は未確認です。BeatLeader・ScoreSaber のリプレイ除外は各 MOD のフックと状態を調査して実装し、実際のリプレイ再生は未検証です。
