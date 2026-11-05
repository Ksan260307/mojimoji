"""
.blend の形を 1 つずつ写して、確認用の画像（blender/previews/<名前>.png）を作る。

  blender -b blender/ranch_kit.blend --python blender/scripts/render_previews.py -- [out_dir] [名前 ...]

ワークベンチ（頂点カラー表示）で、ななめ前から写す。名前を書いたら、その形だけ。
"""
import math
import os
import sys

import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import moji_common as mc  # noqa: E402


def main():
    a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out = os.path.abspath(a[0]) if a else os.path.join(mc.repo_root(), "blender", "previews")
    only = set(a[1:])
    os.makedirs(out, exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"
    scene.display.shading.color_type = "VERTEX"
    scene.display.shading.show_shadows = True
    scene.display.shading.show_cavity = False
    scene.display.shading.show_object_outline = True
    scene.render.resolution_x = 360
    scene.render.resolution_y = 300
    scene.render.film_transparent = False
    world = bpy.data.worlds.new("w") if scene.world is None else scene.world
    scene.world = world
    world.color = (0.82, 0.9, 1.0)
    cam_data = bpy.data.cameras.new("cam")
    cam = bpy.data.objects.new("cam", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    meshes = [o for o in scene.objects if o.type == "MESH"]
    for o in meshes:
        o.hide_render = True
    for o in meshes:
        if only and o.name not in only:
            continue
        o.hide_render = False
        o.location = (0, 0, 0)
        bpy.context.view_layer.update()
        bb = [o.matrix_world @ Vector(c) for c in o.bound_box]
        lo = Vector((min(p.x for p in bb), min(p.y for p in bb), min(p.z for p in bb)))
        hi = Vector((max(p.x for p in bb), max(p.y for p in bb), max(p.z for p in bb)))
        c = (lo + hi) * 0.5
        size = max((hi - lo).length, 0.3)
        # 正面（Unity の +z）= 書き出した Blender の -Y。ななめ前、すこし上から
        d = Vector((0.55, -1.0, 0.55)).normalized()
        cam.location = c + d * size * 1.25
        cam.rotation_euler = (c - cam.location).to_track_quat("-Z", "Y").to_euler()
        cam_data.lens = 50
        scene.render.filepath = os.path.join(out, o.name + ".png")
        bpy.ops.render.render(write_still=True)
        o.hide_render = True
        print("preview", o.name)


if __name__ == "__main__":
    main()
