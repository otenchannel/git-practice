# 実験アプリの操作と準備(2026-12-02 版。**Unityでの動作は未確認**。最初の動作確認は、PCで行う)

## 1. 必要なファイルの置き場所
| ファイル | 置き場所 | 備考 |
|---|---|---|
| `ExperimentRoute.cs` `RouteGuide.cs` `ExperimentController.cs` `StreamingIO.cs` `UiFont.cs` | `Assets/Scripts/` | gitにある。`git pull` |
| `WalkRig.cs` `ModelSwitcher.cs` `InfoPanel.cs` `ObjectLedger.cs` `EvidenceDatabase.cs` | `Assets/Scripts/` | **既存を修正済み**(上書き)。`git pull` |
| `KuzuhaExperimentSetup.cs` | `Assets/Editor/` | gitにある |
| `kuzuha_provisional.obj` `kuzuha_natural.obj` | `Assets/Private/` | 土橋を足した版(上書き。.metaは、そのまま) |
| `route.json` | `Assets/StreamingAssets/` | **非公開**(gitに入れない)。`tools/make_route.py` で作れる |
| `assignment.csv` | `Assets/StreamingAssets/` | 参加者ごとの条件(P001〜P040)。無くても動く |
| `ipag.ttf` と、ライセンス文書 | `Assets/Resources/Fonts/` | Questで日本語を出すための同梱(IPAフォント) |

## 2. はじめて動かす(PC)
1. 上のファイルを置き、コンパイルが終わるのを待つ。Console に赤いエラーが無いことを確認する。
2. メニュー **Kuzuha → Setup Experiment** を実行する(Hierarchyに `KuzuhaExperiment` ができる)。
3. ▶ を押す。画面に「準備ができました」が出る。PC画面の左上に、実験者用の情報(状態・参加者・条件)が出る。
4. **Space** で開始。光る線に沿って歩く(WASD)。通路の外へは出られない。終点(北の土橋の先)に着くと、終了する。
5. 試験用に、待機中に **1** で条件A、**2** で条件B(次の1回だけ)。実行中の **Esc** で中止。終了後に **Space** で、次へ。
6. 終了すると、記録が `persistentDataPath/logs/` に保存される(場所は、PCの画面に出る)。
7. 参加者の番号を、P001に戻す: 待機中に **F9**(エディタのみ)。

## 3. 条件
| | 条件A(根拠の提示なし) | 条件B(根拠の提示あり) |
|---|---|---|
| モデル | 自然色 | 根拠の色分け |
| クリック(右トリガー / PCは左クリック) | 何も出ない | 名前・説明・根拠が出る |
| 光る線(経路の案内) | あり | あり |
| Tab / Aボタンでの切り替え | できない | できない |

- 参加者に見える画面には、条件(A/B)を出さない。
- 割り当ては、`assignment.csv`(1行=1人、例 `P001,A`)。P001から順に、自動で番号を振る。

## 4. 記録(ログ)
- 1人1ファイル: `P003_B_20261210_141530.csv`(列: `time_s,event,detail`)
- 出来事: `start`(ID・条件・経路の長さ)、`progress`(10 mごと)、`click`(クリックした物のID。何も無い所は `none`)、`end`(completed / timeout / abort)、`summary`(所要時間・進んだ距離・クリック数・クリックした物の種類数)
- 解説を、読んだかの判定: `click` のID(B条件のみ)。確認問題の「解説」3問に対応する物は、南の堀・北の土手・西の堀(`moat_S` `bank_*` `moat_W`)
- 取り出し方(Quest): PCにつないで、`内部ストレージ/Android/data/<パッケージ名>/files/logs/` を、コピーする

## 5. Quest 3 のビルド(チェックリスト。**未実施**)
1. Unity Hub で、6000.6.5f1 に、**Android Build Support**(OpenJDK、Android SDK & NDK Tools を含む)を追加する
2. File > Build Profiles で、**Android** に切り替える
3. Project Settings > XR Plug-in Management > Android タブ: **OpenXR** にチェック。OpenXR > **Meta Quest Support**(Meta Quest Feature Group)にチェック。Interaction Profile に、Oculus Touch Controller を追加
4. Project Settings > Player > Android: **IL2CPP**、**ARM64**、最小API 32以上、Graphics API **Vulkan**(OpenGLESは外す)、Color Space Linear
5. Build Profiles の Scene List に、実験のシーン(SampleScene)を入れる
6. **`DesignDrawingOverlay`(設計図の板)が、シーンに残っていないこと**(アプリが、ビルドでは自動で取り除くが、念のため、削除する)
7. Quest 3 を、開発者モードにして、USBで接続し、Build And Run
8. 動作確認: 日本語の表示、歩行(左スティック)、経路の線、クリックの解説(条件B)、記録ファイルの保存

## 6. まだ決まっていない・確認が要ること
- **条件Bの色分けが、根拠の色と、一致していない**: 根拠の5段階の色(確認済み=青、史料=緑、推定=橙、仮説=ピンク、不足=灰)に対し、モデルの堀は、推定(C)なのに、青(確認済みの色)で塗られている。凡例も、画面に出ていない。**実験の妥当性に関わる**ので、「色を根拠の段階だけにそろえる」か、「色は物の種類のままにして、凡例を出す」かを、決める必要がある
- 経路は、暫定(平面図と、立体の足元から、自動で求めた)。実際の通路との照合は、報告書の平面図が届いてから
- 体験時間(約8分)は、試走で確認する(経路は131 m。歩くだけなら約2分)
- 土橋(盛り土)は、平面図の桃色の位置から作った。高さ・幅は、暫定
