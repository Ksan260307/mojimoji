# blender/

もじもじ牧場の 3D モデルは、すべて Blender 5.2 の Python スクリプトで作ります（手で動かす所はありません）。

| スクリプト | 作るもの | 出力 |
| --- | --- | --- |
| `scripts/build_ranch_kit.py` | 牧場（地面・山なみ・納屋・サイロ・風車と羽根・さく・門・看板・えさ箱・干し草・トラクター・木・しげみ・花だん・野の花・草・岩・池・ステージ・雲・りんご） | `unity/Assets/Art/Models/*.fbx`、`ranch_kit.blend` |
| `scripts/build_moji_parts.py` | もじっこ の部品（目・口・ほっぺ・手・くつ・おうかん・きらきら） | `unity/Assets/Art/Models/Moji_*.fbx`、`moji_parts.blend` |
| `scripts/render_previews.py` | 確認用の画像（ワークベンチで ななめ前から） | `previews/*.png`（git には入れない） |
| `scripts/moji_common.py` | 共通部品：頂点カラーのメッシュビルダー・回転体・チューブ・球・箱・FBX の書き出し・座標の変換 | |

```powershell
$blender = "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe"
& $blender -b --factory-startup --python blender/scripts/build_ranch_kit.py
& $blender -b --factory-startup --python blender/scripts/build_moji_parts.py
& $blender -b blender/ranch_kit.blend --python blender/scripts/render_previews.py
& $blender -b --factory-startup --python-exit-code 1 --python blender/tests/test_ranch_kit.py
```

- 牧場の地面の道・広場・池の場所は `unity/Assets/Resources/Fields/ranch.json`（Unity と同じ配置ファイル）から読みます。
- 色は頂点カラー（sRGB）。アルファは「風でゆれる重み」（池の水だけは「深さ」）。
- 形は「設計の座標」（Z 上・+Y が正面）で作り、書き出す前に `DESIGN_FIX`（Z まわり 180°）をかけて、Unity で正面が +z になるようにしています。
- 看板の文字は、`unity/Assets/Fonts/MojiSans-Black.ttf`（なければ Noto Sans JP）を Blender の文字オブジェクトで形にします。
