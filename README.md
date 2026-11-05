# もじもじ牧場 — Mojimoji Bokujo

おてほんを見ながら **ひらがな・カタカナ・アルファベット・すうじ・かんじ** を書くと、書いた文字が **3D の いきもの（もじっこ）** になって、牧場で うごきだす 幼児向けアプリです。
もじっこ は、それぞれの せいかく と とくいわざ で 歩きまわり、あいさつしたり、ことばに ならんだり、**がったい** したり、みんなで **おどったり** します。
PC・タブレット・スマホのブラウザで あそべます（WebGL）。

**▶ あそぶ：<https://ksan260307.github.io/mojimoji/>**（`main` に push すると GitHub Actions で公開されます）
**▶ 見本つき：<https://ksan260307.github.io/mojimoji/?demo>**（お手本をなぞった見本の もじっこ が 20 ぴき いる牧場。ふだんの保存とは べつ）

## もくじ

- [あそびかた](#あそびかた)
- [もじっこ のくらし](#もじっこ-のくらし)
- [おうちのひとへ（せってい）](#おうちのひとへせってい)
- [開発](#開発)
- [くわしい説明（別のページ）](#くわしい説明別のページ)
- [クレジット](#クレジット)

## あそびかた

1. 牧場の画面の まん中下の **「かく」** をおす
2. **だれが かく？**（書く人が 2 人いじょうのとき）→ **どの もじ？**（ひらがな・カタカナ・ABC・abc・123・かんじ）
3. うすい **おてほん** を なぞるように、紙に書く
4. **「できた！」** → おてほんに どれだけ にているか（**近似率**）を ★ で しらせる
   - **30% いじょう**（せっていで かえられる）なら、立体になって 牧場へ
   - たりなければ「おしい！」。線は のこったまま、かきなおせる
5. **マイク** で よみを いれる（「あ」「やま」…）。その こえで、もじっこ が おしゃべりする（こえなしでも だいじょうぶ）
6. 空から もじっこ が おりてきて、ぽよん と ふくらみ、牧場で くらしはじめる

### ペン（書く画面）

| 道具 | できること |
| --- | --- |
| いろ（11 こ） | くろ・あか・だいだい・きいろ・みどり・みずいろ・あお・むらさき・ピンク・ちゃいろ・**にじいろ**（線にそって色がかわる） |
| ふとさ（3 つ） | ほそい・ふつう・ふとい（点の大きさで見せる） |
| けしゴム | なぞった所だけ消す（線は切りわけられる）。けしゴムの大きさは ふとさ と同じ |
| もどす・やりなおす | アンドゥ・リドゥ（80 回まで） |
| ぜんぶけす | 「ぜんぶ けしても いい？」と きいてから |
| ほかに | おてほんを かくす・見せる（目のボタン）／ よみを きく（スピーカー） |

ボタンは大きく、まるく、色で見分けられるようにしています。文字は ひらがな だけ（漢字は おうちのひと用の画面のみ）。

### 牧場の画面

| 操作 | タッチ | マウス |
| --- | --- | --- |
| まわす | 1 本指でドラッグ | 左ドラッグ |
| ちかく・とおく | 2 本指で ひろげる・せばめる／＋ − ボタン | ホイール／＋ − ボタン |
| うごかす | 2 本指で いっしょにドラッグ | 右・中ドラッグ |
| もとにもどす | おうちのボタン | おうちのボタン |
| もじっこ を えらぶ | タップ（ぴょんと はねて、こえを出す） | クリック |

えらんだ もじっこ の **プロフィール**：もじ・よみ（こえを きく）・**かいたひと**・**かいたひ**・じょうずさ（★と%）・せいかく・とくいわざ・なかよし・がったい。
「ついていく」（カメラが ついていく）・「よぶ」・「がったい」・「わかれる」・「ながおしで おわかれ」ができます。

ほかのボタン：**おどる**（みんなでダンス）・**あつまれ**（カメラの前に あつまる）・**おやつ**（じめんを タッチして りんごを おく）・**ずかん**（書いた もじの一覧）・**フィールド**（えらべる場所。いまは「ぼくじょう」。うみべ・もり・うちゅう は じゅんびちゅう）。

## もじっこ のくらし

- **とくいわざ（うごきかた）**：文字の形できまる。「の」「O」は ころころ、「1」「l」は ぴょーん、「S」「し」は にょろにょろ、「十」「メ」は くるくる、「Z」は ジグザグ、「ふ」は ふわふわ、「ー」「一」は のびちぢみ、「あ」「H」は でんぐりがえし…（表にない文字は、形の たてよこ比などから）
- **せいかく**：げんき・のんびり・くいしんぼう・ひとなつっこい・ぼうけんずき・はずかしがりや・おどりずき・ねぼすけ
- **きもち**：おなか・ねむけ・だれかと あそびたい きもち が たまると、えさば・池・木かげ・こや・花だん・干し草 へ いく
- **あいさつ**：近くの もじっこ と むかいあって「やあ！」「♪」。じぶんの こえ（なければ 読み上げ）で よみを言う。なかよし が記録される。ときどき おにごっこ
- **ことばあそび**：牧場の文字で ことばが作れると、画面の左から右へ ならんで、ひとりずつ よみを言い、「いぬ！」と ことばになる（ひらがな・カタカナ・ABC・漢字の熟語）
- **がったい**：「木 + 木 → 林」「日 + 月 → 明」「田 + 力 → 男」「門 + 日 → 間」「口 × 3 → 品」「か + ゛→ が」など 60 いじょう。**子どもの書いた線をそのまま ならべて**、新しい文字が うまれる（おうかん つき）。「わかれる」で もとにもどる
- **ダンス**：ステージのまわりに輪になって、音楽の拍（124 BPM）に あわせて、ゆれる・とぶ・まわる・手をふる

## おうちのひとへ（せってい）

牧場の右上の **はぐるま を 1.5 秒 ながおし** すると ひらきます（小さな子が まちがえて ひらかないように）。

| せってい | なかみ |
| --- | --- |
| かくひと | 名前（ひらがなで）・色をかえる、ふやす、けす。プロフィールの「かいたひと」になる |
| かんじ | ロック（はじめ）／1 ねんせい（80 字）／2 ねんせい まで（+160 字） |
| もじの はんてい | 立体になる めやす：やさしい 20%・**ふつう 30%**・きびしい 45% |
| おてほんの こさ | うすい・ふつう・こい |
| てんすう（%）を みせる | 書いたあとの % 表示 |
| おと | おんがく・こうかおん・よみあげ |
| まきば | もじが じぶんで がったいする／牧場に出る数（20・40・60。のこりは こやで おやすみ。ずかんから よべる） |
| データ | ながおし + かくにん で ぜんぶ けす |

書いた文字・こえ・せっていは、その端末のブラウザ（IndexedDB）にだけ保存します。マイクは、こえを いれるときだけ使います（録音は端末の中だけ）。読み上げは ブラウザの機能（speechSynthesis）です。

## 開発

- **エンジン**: Unity 6 (6000.5.4f1) / URP / UI Toolkit / Input System
- **モデル**: Blender 5.2 の Python スクリプトですべてプロシージャル生成（`blender/scripts/`）。書いた文字の体だけは、子どもの線から Unity で作る
- **お手本・近似率**: Noto Sans JP の輪郭（`tools/make_glyphs.py`）を Unity でぬりつぶして細線化し、書いた線とくらべる
- **音**: BGM・効果音も Python (numpy) で合成（`tools/make_audio.py`）
- **公開**: GitHub Actions → GitHub Pages（WebGL）。しゃくとりの森と同じ方式

### フォルダ構成

```
blender/scripts/       Blender でモデルを生成するスクリプト（牧場のキット・もじっこ の部品）。*.blend も出力
blender/tests/         Blender のテスト
tools/                 文字カタログ・お手本の形・フォント・アイコン・音の生成、ビルドとテストのスクリプト
tools/tests/           Python のテスト
unity/                 Unity プロジェクト
  Assets/Art/Models    Blender から出力した FBX
  Assets/Resources     文字カタログ（Moji/catalog.txt）・お手本の形（Moji/glyphs.bytes）・フィールドの配置（Fields/ranch.json）・UI のスタイル
  Assets/Scripts       Core（はじまり・保存・音・ブラウザ）/ Moji（文字・線・近似率・せいかく・がったい）/ Creature（もじっこ）/ Field（牧場・カメラ）/ UI / Voice
  Assets/Shaders       トゥーン・水・空
  Assets/Plugins/WebGL ブラウザの機能（マイク・読み上げ・保存の同期）
  Assets/Editor        プロジェクトの自動セットアップとビルド
  Assets/Tests         EditMode / PlayMode のテスト
docs/                  ビルド済み WebGL（GitHub Pages の公開用）
.github/workflows/     テストと GitHub Pages への自動デプロイ
```

### アセットを作り直す

```powershell
python tools/make_glyphs.py      # お手本の形（catalog.txt の文字をふやしたら）
python tools/make_fonts.py       # UI のフォント（アプリの文字をふやしたら）
$blender = "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe"
& $blender -b --factory-startup --python blender/scripts/build_ranch_kit.py
& $blender -b --factory-startup --python blender/scripts/build_moji_parts.py
python tools/make_icons.py
python tools/make_audio.py       # python tools/make_audio.py se（bgm）で、効果音（BGM）だけ
```

形の確認用の画像：`blender -b blender/ranch_kit.blend --python blender/scripts/render_previews.py`（`blender/previews/` に出る）

### Unity で開く・ビルドする

- Unity Hub で `unity/` フォルダを開き、`Assets/Scenes/Main.unity` を再生します。
  メニュー **Mojimoji > Setup Project** でマテリアル・アセット一覧・シーンを作り直せます。
- ローカルでビルドして `docs/` を更新：`powershell -ExecutionPolicy Bypass -File tools/build_webgl.ps1`
  （`-Assets` でモデル・音などの生成から、`-Setup` で Unity のセットアップからやり直す）

### テスト

```powershell
powershell -ExecutionPolicy Bypass -File tools/run_tests.ps1            # すべて
powershell -ExecutionPolicy Bypass -File tools/run_tests.ps1 -Only PlayMode
```

| 種類 | 場所 |
| --- | --- |
| Unity EditMode（単体） | `unity/Assets/Tests/EditMode` |
| Unity PlayMode（総合） | `unity/Assets/Tests/PlayMode` |
| Blender | `blender/tests` |
| Python | `tools/tests` |

テストの中身は [TESTING.md](TESTING.md) へ。

### 公開（CI/CD）

`main` に push すると `.github/workflows/deploy-pages.yml` が動き、GitHub Pages に公開されます（プルリクエストでは、テストとビルドの検査だけ）。

1. リポジトリ設定 **Settings → Pages → Build and deployment → Source** を **GitHub Actions** にする（初回のみ）
2. そのままでも、リポジトリに入っているビルド済みの `docs/` が公開されます（Python のテストと `tools/check_build.py` の検査は かならず通します）
3. GitHub Actions 上で Unity からテスト・ビルドしたい場合は、**Settings → Secrets and variables → Actions** に次を登録します
   - `UNITY_LICENSE` … Unity Hub でライセンスを有効化したときにできる `Unity_lic.ulf` の中身（Windows: `C:\ProgramData\Unity\Unity_lic.ulf`）
   - `UNITY_EMAIL` / `UNITY_PASSWORD` … Unity アカウント（Pro ライセンスの場合は `UNITY_SERIAL` も）

   登録すると、push のたびに [game-ci](https://game.ci/) で EditMode・PlayMode のテストをして、WebGL をビルドして公開します。
4. ワークフローの権限は、ふだんは読むだけ（`contents: read`）。公開のジョブだけが `pages: write` / `id-token: write`、Unity のテストのジョブだけが `checks: write` を持ちます。

### フィールドをふやす

1. `unity/Assets/Resources/Fields/{id}.json` に配置を書く（`ranch.json` と同じ形：物・よける丸・行き先・道・カメラ）
2. `blender/scripts/build_{id}_kit.py` で、そのフィールドの物と地面を作る（`moji_common.py` の部品を使う）
3. `FieldLayout.cs` の `FieldRegistry.All` で、その id を `Ready = true` にする

もじっこ の行き先（えさば `eat`・池 `drink`・ひるね `nap`・花 `flowers`・あそび `play`・ダンス `dance`）は配置ファイルの `pois` で決まるので、行動のコードは そのまま使えます。

## くわしい説明（別のページ）

| ページ | 中身 |
| --- | --- |
| [TECH_NOTES.md](TECH_NOTES.md) | しくみ：お手本と近似率・線から 3D の体・もじっこ のうごきと あたま・がったい・牧場の組み立て・保存・WebGL |
| [TESTING.md](TESTING.md) | テストの中身 |

## クレジット

- フォント・お手本の形: Noto Sans JP（SIL Open Font License 1.1）をサブセット化して使用 — `unity/Assets/Fonts/LICENSE-NotoSansJP.txt`
- モデル・音楽・効果音・アイコン: すべてこのリポジトリのスクリプトで生成
