# HomeMake — 間取り図から家を 3D で作るアプリ (Unity)

間取り図の画像をなぞって壁・部屋・ドア・窓を作り、3D で見たり、家具を置いたり、壁や床の色・素材を変えたりできるアプリです。
Unity の WebGL ビルドで、パソコンでもスマホでもブラウザから使えます。

## できること

| 機能 | 内容 |
| --- | --- |
| 下絵 | 間取り図の画像 (PNG / JPEG) を読み込み、2 点を指定して実寸の縮尺に合わせる。濃さの調整・移動もできる |
| 壁 | タップした点から点へ壁を描く。端点への吸着、グリッド (1cm〜45.5cm)、水平・垂直の補正あり。端点はドラッグで移動できる |
| 部屋 (床) | 角をタップして床を作る。名前 (LDK・洋室・和室など)、床材 (フローリング・タイル・畳・カーペット・石目)、色を選べる。広さを㎡と畳で表示 |
| ドア・窓 | ドア・引き戸・腰窓・掃き出し窓を壁に付ける。幅・高さ・床からの高さ・位置を調整できる |
| 家具 | 24 種類 (ソファ・ベッド・キッチン・冷蔵庫・浴槽・トイレなど)。移動・回転・色の変更・複製・削除 |
| 見た目 | 壁の色と仕上げ (クロス・板張り・レンガなど)。「すべての壁に適用」もある |
| 表示 | 平面図・3D (回転・ズーム)・歩いて室内を見る (ウォークスルー)。「壁を低く」で室内を見やすくする |
| 保存 | 変更はブラウザ内に自動保存される。JSON ファイルへの書き出し・読み込み (下絵の画像も含む) |
| その他 | 元に戻す・やり直す。初回はサンプルの家 (2LDK) を表示 |

## 動かし方

### 1. Unity を用意する

1. [Unity Hub](https://unity.com/download) をインストールする
2. Unity Hub の「Installs」から **Unity 6 (6000.0 LTS)** をインストールする。そのとき「Modules」で **WebGL Build Support** にチェックを入れる

### 2. プロジェクトを開く

1. このリポジトリを clone する (または GitHub の「Code」→「Download ZIP」で展開する)
2. Unity Hub の「Projects」→「Add」→「Add project from disk」で、このフォルダを選ぶ
3. バージョンについて聞かれたら、インストールした Unity 6 を選ぶ
4. 開くと自動で初期設定が行われる (マテリアルとメインシーン `Assets/Scenes/Main.unity` が作られる)

> もし初期設定が動かなかったら、メニューの **HomeMake → 初期設定をやり直す** を実行してください。

### 3. エディタで試す

`Assets/Scenes/Main.unity` を開いて ▶ (Play) を押すと起動します。シーンには何も置いていなくても大丈夫です (スクリプトが自動で組み立てます)。

### 4. ブラウザ版 (WebGL) を作る

メニューの **HomeMake → WebGL でビルド** を実行すると、`Builds/WebGL` に出力されます。

- パソコンで試す: Unity の「File → Build Profiles」で WebGL を選び「Build And Run」を使うと、ローカルのサーバーで開けます (`index.html` を直接ダブルクリックしても動きません)
- スマホで試す: `Builds/WebGL` の中身を Web サーバーに置き、スマホのブラウザでその URL を開きます。GitHub Pages、Netlify、Unity Play などが使えます

## 操作方法

| 操作 | パソコン | スマホ |
| --- | --- | --- |
| 回転 (3D) / 移動 (平面図) | 左ドラッグ | 1 本指でドラッグ |
| 移動 | 右ドラッグ | 2 本指でドラッグ |
| 拡大・縮小 | ホイール | ピンチ |
| 選択 | クリック | タップ |
| 歩く | W A S D / 矢印キー | 画面の ▲▼◀▶ |
| 元に戻す / やり直す | Ctrl+Z / Ctrl+Y | 上の「← 戻す」「進む →」 |
| 削除 | Delete | パネルの「削除」 |
| 家具を回転 | R (Shift+R で逆) | パネルのボタン |

### おすすめの作り方

1. **下絵**: 「画像を読み込む」で間取り図を読み込み、長さがわかる線 (外壁など) の両端をタップして実寸を入れる
2. **壁**: 下絵の壁をなぞってタップしていく。最初の点をタップすると閉じる
3. **部屋**: 各部屋の角をタップして床を作り、名前と床材を選ぶ
4. **ドア窓**: 種類を選んで壁をタップ
5. **家具**: 好きな家具を追加して、ドラッグで配置
6. **見る**: 下の「3D」「歩く」で確認。壁や床をタップして色を変える

## フォルダ構成

```
Assets/
  HomeMake/
    Scripts/
      Bootstrap.cs         起動時にカメラ・ライト・地面・アプリを作る
      AppController.cs     操作・画面 (モード切り替え、タップ/ドラッグ、パネル、保存、元に戻す)
      HomeModel.cs         間取りデータ (壁・開口部・部屋・家具・下絵)
      HomeBuilder.cs       間取りデータから 3D を組み立てる
      MeshBuilder.cs       箱・床のメッシュ作成と多角形の三角形分割
      MaterialLibrary.cs   色・柄 (フローリング・畳など) のマテリアルとテクスチャ生成
      FurnitureCatalog.cs  家具の定義 (基本図形の組み合わせ)
      CameraRig.cs         平面図・3D・ウォークスルーのカメラ
      LineDrawer.cs        作図中の線・選択枠
      FileBridge.cs        ファイルの読み書き・ブラウザ内保存
      SampleHouse.cs       サンプルの 2LDK
      Ui.cs                画面の見た目 (スマホでは自動で拡大)
    Editor/
      HomeMakeSetup.cs     初期設定と WebGL ビルドのメニュー
  Plugins/WebGL/
    HomeMakeFile.jslib     ブラウザでのファイル選択・ダウンロード
  Resources/HomeMake/
    NotoSansJP.ttf         日本語フォント (アプリで使う文字だけに絞ったもの)
```

## 補足

- 描画は Built-in Render Pipeline (Standard シェーダー) を使っています。URP のテンプレートから作ったプロジェクトに組み込む場合は、マテリアルのシェーダーを変更する必要があります
- 入力は従来の Input Manager を使っています。「Project Settings → Player → Active Input Handling」が「Input System Package (New)」だけになっている場合は「Both」に変更してください
- PDF の図面は、画像 (PNG / JPEG) に変換してから読み込んでください
- 日本語フォント: [Noto Sans JP](https://fonts.google.com/noto/specimen/Noto+Sans+JP) (SIL Open Font License 1.1、`Assets/Resources/HomeMake/NotoSansJP-OFL.txt`)
