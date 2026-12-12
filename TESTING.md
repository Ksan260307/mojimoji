# テスト

```powershell
powershell -ExecutionPolicy Bypass -File tools/run_tests.ps1                  # すべて
powershell -ExecutionPolicy Bypass -File tools/run_tests.ps1 -Only EditMode   # Tools / Blender / EditMode / PlayMode
```

CI（`.github/workflows/deploy-pages.yml`）では、Python のテストを かならず、Unity のライセンスがあれば EditMode・PlayMode も実行します。
公開するビルドは `tools/check_build.py` で検査します。

## Unity EditMode（単体）— `unity/Assets/Tests/EditMode`

| テスト | 確かめること |
| --- | --- |
| CatalogTests | しゅるいごとの文字の数（ひらがな 73・カタカナ 72・A–Z・a–z・0–9・漢字 80 + 160）、よみ・お手本がある、漢字のロック、よみの例 |
| GlyphTests | 四角のぬりつぶしの面積、「口」の中は ぬらない、アルファベットが 4 本線にのる |
| StrokeTests | 線の点の間をうめる・マスの外に出ない、消しゴムで線が 2 つに分かれる・ぜんぶ消える、アンドゥ・リドゥ、にじいろ、保存の形（点がへる・もどる）、記録の JSON、せっていの はじめの値（30%・漢字ロック） |
| CanvasTests | 線がかける・紙はそのまま、お手本とマス目が見える・描きなおすと もとにもどる |
| ScorerTests | なぞると 85% 以上（ひらがな・カタカナ・ABC・数字・漢字・ー・゛）、うずまき・ジグザグ・ななめ線 1 本は 30% 未満、ずれた・小さい・半分・手がふるえた文字は通る、ちがう文字は低い、★の数、ぜんぶの文字にお手本の線、細線化、距離の表、ぐるぐる書きの見分け |
| PersonalityTests | 同じ たね は同じ せいかく、文字の形から とくいわざ、ことばの表示 |
| ComboTests | 木 + 木 = 林（3 つの森を さきに）、か + ゛= が・は + ゜= ぱ、線を左右・右上に置く、ぜんぶの組み合わせに よみと場所、ことばの文字がそろう |
| MeshTests | 体のメッシュ（NaN なし・地面にすわる・おうかん の場所）、面が外向き、正面から読める向き、点は球 |
| ActionLibraryTests | わざ が 100 しゅるい いじょう、id は ひとつずつ、名前は かな、長さ・やりたさ、しゅるいごとに 8 いじょう、ふたりの わざ 12 いじょう |
| VoiceTests | 小さな声が よく聞こえる大きさになる（しずかな所は切る）、大きな声も われない、こえの おおきさ の せってい（4 だん・はじめは「おおきい」）で 大きさが かわる・われない |
| TracerTests | お手本の線のまん中を ながい線にまとめる（見本の もじっこ）・その文字は 85% 以上・体が おもすぎない、`?demo` の見分け、`?demo=150` の 数と 保存先、まきばに でる かず（50・100・150・200。まえの 20・40・60 は 50・100・150 に・はじめは 100） |

## Unity PlayMode（総合）— `unity/Assets/Tests/PlayMode`

アプリを まるごと起動して（保存先は一時フォルダ）、時間を はやおくりして確かめます。

| テスト | 確かめること |
| --- | --- |
| RanchIsBuiltFromTheLayout | 牧場ができる（よける物・行き先・地面の当たり判定・納屋・さく・風車・雲）、行き先が物にめりこまない |
| EveryFieldHasItsOwnSkyMusicAndWater | うみべ・もり・ゆきやま・うちゅう に おひっこし（さくなし・地面の当たり判定・よける物）、BGM と 空の色が かわる、木や草が 水の中に ない、もじっこ が 遊ぶ所の外・水の中へ 出ない、牧場に もどると 空も BGM も もどる |
| WritingAPassingCharacterDropsItIntoTheRanch | 書く画面で「い」を書いて できた！→ 30% 以上 → すぐ保存 → 牧場の空から おりて、地面で ふくらむ |
| FailingCharacterCanBeRewritten | 「木」に線 1 本 → 立体にならない・書く画面のまま・線はのこる・もどせる |
| CreaturesWanderInsideTheFenceAndAvoidTheBarn | 10 ぴきが 20 秒あるきまわって、さくの外・納屋の中に入らない、いろいろな うごきかた |
| NearbyCreaturesGreetAndBecomeFriends | ふたりの わざ（あいさつ）→ なかよし が記録・保存される |
| CreaturesHaveNoFaceOrLimbsAndDoNotSpeak | 体だけ（顔・手足なし）、タップしても しゃべらず しるし が出る |
| EveryActionRunsWithoutBreaking | 113 の わざ を ぜんぶ ためして、はじまる・おわる・NaN にならない・さくの外へ出ない、おぼえた わざ が記録される |
| TitleScreenShowsLettersAndStartsTheRanch | タイトル（立体の もじもじ・カメラは うごかない）→「はじめる」で 牧場 |
| LettersLineUpIntoAWord | 「い」「ぬ」が 画面の左から ならんで「いぬ」になり、おわる |
| TwoTreesMergeIntoAWoodAndSplitBack | 木 + 木 → 林（記録・よみ・もとの記録）→ わかれる と 木 が 2 つ にもどる |
| SnowAndSpaceHaveTheirOwnWeather | ゆきやま は 雪が ふる（つぶが ある）・温泉の お湯は 色が ちがう・街灯は 光る。うちゅう は 星空・光の つぶ・雲なし・ロケットは 光る マテリアル。牧場に もどると ふる物も 星も ない |
| TwoHundredCreaturesFitOnTheFieldAndDance | `?demo=200` の 見本で 200 ぴき でる、遊ぶ所の 外に でない、ダンスで みんな ステージの まわりの 輪に あつまる、50 に へらすと のこりは こやへ |
| DanceGathersEveryoneAroundTheStage | ダンスで みんなが ステージのまわりへ、BGM がかわる、64 拍で おわる |
| SnackAttractsAHungryCreature | りんごを置くと、たべにくる |
| RecordsSurviveARestart | 書いた文字・声・せってい・書く人が、起動しなおしても のこる |
| ScreensOpenAndCloseWithoutErrors | ずかん・プロフィール・せってい・フィールドえらびが エラーなく開く、ない フィールドには行けない |
| AlbumThumbnailsAre3DRendersOfTheStrokes | ずかんの絵は、書いた線から作った 3D の すがたを 写した絵（文字が写る・背景は とうめい・あとから 写して とどける）、ずかんの タイルに その絵が はいる |
| DeletingACharacterRemovesItsFiles | おわかれで、記録と声のファイルが消える |
| UiFitTests | 21 の 画面の形（iPhone SE〜14 の たて・よこ と ノッチ・Android・おりたたみ・iPad mini / 10 / Pro・Split View・Slide Over・PC 5:4・16:10・16:9・21:9・32:9・正方形）で、タイトル・牧場・プロフィール・書く（だれ・どの もじ・かく・できた・こえ）・ずかん・せってい・フィールド・かくにん・おしらせ が はみ出さない、ボタンの文字が はみ出さない、牧場のボタンが重ならない、パネルの中身（プロフィールの こえ のボタン など）が パネルから はみ出さない、1 行の 文字が きれない、セーフエリア（ノッチ・ホームバー）に かからない。200 ぴき いる ときの 牧場と フィールドえらび（5 つの フィールド） |

## Blender — `blender/tests`

| テスト | 確かめること |
| --- | --- |
| test_ranch_kit.py | 28 の形と FBX、頂点カラー、NaN なし、地面より下にない、大きさ（納屋・さく）、地面（内側は平ら・外は丘・面が上向き）、納屋と看板が正面（Unity の +z）を向く、木の葉だけ風でゆれる、池の深さ、道 |
| test_field_kits.py | うみべ 17・もり 15・ゆきやま 17・うちゅう 17 の形と FBX、配置ファイルの物が ぜんぶある、地面より下にない、地面（遊ぶ所は平ら・海の底／小川の みぞ／クレーター・外は丘・面が上向き）、海・小川・温泉・星の いずみ の深さ、橋が小川を わたる、海の家・小屋・かまくら・ゆきだるま・ロケットの窓 が 正面を向く、木の葉だけ ゆれる、光る物は 光る所だけ 光る、惑星は 空の上 |
| test_moji_parts.py | おうかん と きもちの しるし 5 つ だけ（顔・手足はない）、大きさ、正面を向いた うすい形、Zz が かがみうつし でない |

## Python — `tools/tests`

| テスト | 確かめること |
| --- | --- |
| CatalogTests | 文字の数、ふたつない、よみは かな、こわれた行をはじく |
| GlyphTests | ベジェを折れ線に、点をへらしても かどはのこる、保存の形、マスへの置き方、「゛」をまん中に、リポジトリの glyphs.bytes がカタログのぜんぶの文字をふくむ、（フォントがあれば）作りなおし |
| FontTests | フォントに入れる文字に、カタログと UI とがったいの文字が入る |
| AudioTests | ダンスの BGM がちょうど 64 拍、うみべ・もり・ゆきやま・うちゅう の BGM が 小節に そろう、どのフィールドにも BGM がある、効果音が われない、ループのはみ出しを頭へ、WAV の形 |
| LayoutTests | 5 つの配置ファイル：物にモデルがある、行き先が 遊ぶ所の中（水のみ場は 水べ・池の まわり）、遊ぶ所が 海・小川に かからない、物がかさならない、道の形、空と光の色・星・ふる物、200 ぴき でも ひろい・ダンスの 9 輪が おさまる |
| CheckBuildTests | ビルドの検査（よい・jslib がない・自動保存がない） |
| IconTests | アイコンの大きさと、まるい かど |
