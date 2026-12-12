# blender/

もじもじ牧場の 3D モデルは、すべて Blender 5.2 の Python スクリプトで作ります（手で動かす所はありません）。

| スクリプト | 作るもの | 出力 |
| --- | --- | --- |
| `scripts/build_ranch_kit.py` | 牧場（地面・山なみ・納屋・サイロ・風車と羽根・さく・門・看板・えさ箱・干し草・トラクター・木・しげみ・花だん・野の花・草・岩・池・ステージ・雲・りんご） | `unity/Assets/Art/Models/*.fbx`、`ranch_kit.blend` |
| `scripts/build_beach_kit.py` | うみべ（地面・海・島・山なみ・ヤシの木・ハイビスカス・パラソル・すなのおしろ・海の家・ボート・とうだい・ビーチボール・シート・かい・ヒトデ・岩・ステージ） | `unity/Assets/Art/Models/*.fbx`、`beach_kit.blend` |
| `scripts/build_forest_kit.py` | もり（地面・小川・橋・山なみ・かしの木・しらかば・キノコ・木いちご・森の花・シダ・切りかぶ・丸太・丸太小屋・ステージ） | `unity/Assets/Art/Models/*.fbx`、`forest_kit.blend` |
| `scripts/build_snow_kit.py` | ゆきやま（地面・雪山・雪の もみの木・つばき・かれ草・雪の こんもり・雪の岩・ゆきだるま・かまくら・そり・雪玉・こおった池・みかん箱・街灯・温泉の ふちと お湯・氷の ステージ） | `unity/Assets/Art/Models/*.fbx`、`snow_kit.blend` |
| `scripts/build_space_kit.py` | うちゅう（クレーターの 地面・岩山・わっかの 惑星と 月・ロケット・円ばん・アンテナ・ランプ・ジャンプ台・星の実の 木・光る結晶・光る花・岩・小石・光る芽・星の いずみ・光る ステージ） | `unity/Assets/Art/Models/*.fbx`、`space_kit.blend` |
| `scripts/build_moji_parts.py` | もじっこ の部品（目・口・ほっぺ・手・くつ・おうかん・きらきら） | `unity/Assets/Art/Models/Moji_*.fbx`、`moji_parts.blend` |
| `scripts/render_previews.py` | 確認用の画像（ワークベンチで ななめ前から） | `previews/*.png`（git には入れない） |
| `scripts/moji_common.py` | 共通部品：頂点カラーのメッシュビルダー・回転体・チューブ・球・箱・FBX の書き出し・座標の変換 | |

```powershell
$blender = "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe"
& $blender -b --factory-startup --python blender/scripts/build_ranch_kit.py
& $blender -b --factory-startup --python blender/scripts/build_beach_kit.py
& $blender -b --factory-startup --python blender/scripts/build_forest_kit.py
& $blender -b --factory-startup --python blender/scripts/build_snow_kit.py
& $blender -b --factory-startup --python blender/scripts/build_space_kit.py
& $blender -b --factory-startup --python blender/scripts/build_moji_parts.py
& $blender -b blender/ranch_kit.blend --python blender/scripts/render_previews.py
& $blender -b --factory-startup --python-exit-code 1 --python blender/tests/test_ranch_kit.py
& $blender -b --factory-startup --python-exit-code 1 --python blender/tests/test_field_kits.py
```

- 地面の道・広場・池・海・小川の場所は `unity/Assets/Resources/Fields/{ranch,beach,forest,snow,space}.json`（Unity と同じ配置ファイル）から読みます。
- 色は頂点カラー（sRGB）。アルファは「風でゆれる重み」（水（池・海・小川）だけは「深さ」）。
- 形は「設計の座標」（Z 上・+Y が正面）で作り、書き出す前に `DESIGN_FIX`（Z まわり 180°）をかけて、Unity で正面が +z になるようにしています。
- 看板の文字は、`unity/Assets/Fonts/MojiSans-Black.ttf`（なければ Noto Sans JP）を Blender の文字オブジェクトで形にします。
