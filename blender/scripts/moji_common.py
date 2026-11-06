"""
もじもじ牧場 — Blender スクリプトの共通部品

頂点カラーで色をつけた形を、Python のコードで組み立てて（プロシージャル）、Unity 用の FBX に書き出す。
色は頂点カラー(Col)で持ち、Unity のトゥーンシェーダー（Mojimoji/Toon）が描く。
頂点カラーのアルファは「風でゆれる重み」（0 = ゆれない、1 = よくゆれる。木の葉・花・草）。

座標：形は「設計の座標」（Blender の Z が上、+Y が正面）で作る。Unity の座標（x, y, z）とは
  Unity (x, y, z)  =  設計 (X, Z, Y)    （U() で Unity -> 設計）
の関係になるように、書き出す前に DESIGN_FIX をかける（FBX の書き出しは forward=-Z, up=Y。
Unity は取りこむときに右手系を左手系に直す。向きは tests/test_axes で確かめてある）。
正面（Unity の +z）を向く物（納屋の戸・看板の文字・目）は、設計の +Y に作る。
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector, noise

TAU = math.tau


# ---------------------------------------------------------------------------
# 引数
# ---------------------------------------------------------------------------
def repo_root():
    here = os.path.dirname(os.path.abspath(__file__))
    return os.path.abspath(os.path.join(here, "..", ".."))


def parse_args(default_blend):
    a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    repo = repo_root()
    out = a[0] if len(a) > 0 else os.path.join(repo, "unity", "Assets", "Art", "Models")
    blend = a[1] if len(a) > 1 else os.path.join(repo, "blender", default_blend)
    return out, blend


# ---------------------------------------------------------------------------
# 座標・色・数学
# ---------------------------------------------------------------------------
def U(x, y, z):
    """Unity の座標 -> 設計の座標"""
    return Vector((x, z, y))


# 設計の座標 -> 書き出す Blender の座標。Unity で正面が +z になるように回す（Blender の FBX 書き出しと Unity の取りこみで決まる）
DESIGN_FIX = Matrix.Rotation(math.pi, 4, "Z")


def frame_matrix(x_dir, y_dir, z_dir):
    """列が x_dir, y_dir, z_dir の 4x4 行列（ローカルの軸を、その向きに合わせる）"""
    m = Matrix.Identity(4)
    for i, d in enumerate((x_dir, y_dir, z_dir)):
        for r in range(3):
            m[r][i] = d[r]
    return m


def hexc(h, a=1.0):
    h = h.lstrip("#")
    return (int(h[0:2], 16) / 255.0, int(h[2:4], 16) / 255.0, int(h[4:6], 16) / 255.0, a)


def clamp01(x):
    return 0.0 if x < 0.0 else (1.0 if x > 1.0 else x)


def mixc(c1, c2, t):
    t = clamp01(t)
    return tuple(c1[i] + (c2[i] - c1[i]) * t for i in range(4))


def scalec(c, k):
    return (clamp01(c[0] * k), clamp01(c[1] * k), clamp01(c[2] * k), c[3])


def with_alpha(c, a):
    return (c[0], c[1], c[2], clamp01(a))


def sstep(e0, e1, x):
    if e0 == e1:
        return 0.0 if x < e0 else 1.0
    t = clamp01((x - e0) / (e1 - e0))
    return t * t * (3.0 - 2.0 * t)


def lerp(a, b, t):
    return a + (b - a) * t


def s2l(c):
    def f(x):
        return x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4
    return (f(c[0]), f(c[1]), f(c[2]), c[3])


def n3(p, scale=1.0, seed=0.0):
    return noise.noise(Vector((p[0] * scale + seed * 17.13, p[1] * scale + seed * 3.71, p[2] * scale - seed * 9.37)))


def fbm(p, scale=1.0, octaves=4, seed=0.0):
    amp, tot, norm = 1.0, 0.0, 0.0
    f = scale
    for _ in range(octaves):
        tot += n3(p, f, seed) * amp
        norm += amp
        amp *= 0.5
        f *= 2.03
    return tot / norm


def const(c):
    return lambda *a: c


# ---------------------------------------------------------------------------
# メッシュビルダー
# ---------------------------------------------------------------------------
class MB:
    """頂点・頂点カラー・面を蓄積する簡易メッシュビルダー"""

    def __init__(self):
        self.V = []
        self.C = []
        self.F = []

    def v(self, p, c):
        self.V.append(Vector(p))
        self.C.append(tuple(c))
        return len(self.V) - 1

    def f(self, *ids):
        if len(set(ids)) < 3:
            return
        self.F.append(tuple(ids))

    def add(self, other, m=None):
        base = len(self.V)
        for p in other.V:
            self.V.append((m @ p) if m is not None else p.copy())
        self.C.extend(other.C)
        for fc in other.F:
            self.F.append(tuple(i + base for i in fc))
        return self

    def xform(self, m):
        self.V = [m @ p for p in self.V]
        return self

    def recolor(self, fn):
        self.C = [fn(p, c) for p, c in zip(self.V, self.C)]
        return self


def connect_rings(mb, rings, closed=False):
    """リング列を四角形でつなぐ。長さ 1 のリングは極（扇形）として扱う。"""
    n = len(rings)
    count = n if closed else n - 1
    for i in range(count):
        A = rings[i]
        B = rings[(i + 1) % n]
        if len(A) == 1 and len(B) == 1:
            continue
        if len(A) == 1:
            seg = len(B)
            for j in range(seg):
                mb.f(A[0], B[(j + 1) % seg], B[j])
        elif len(B) == 1:
            seg = len(A)
            for j in range(seg):
                mb.f(A[j], A[(j + 1) % seg], B[0])
        else:
            seg = len(A)
            for j in range(seg):
                mb.f(A[j], A[(j + 1) % seg], B[(j + 1) % seg], B[j])


def lathe(mb, prof, seg, colfn, center=Vector((0, 0, 0)), rfn=None, phase=0.0, m=None):
    """Blender の Z 軸（Unity の上）まわりの回転体。prof=[(r, z), ...] は下の極から上の極へ。
    colfn(t, ang, p) -> rgba / rfn(t, ang) -> 半径倍率 / m: 最後にかける行列"""
    n = len(prof)
    rings = []
    for i, (r, z) in enumerate(prof):
        t = i / max(1, n - 1)
        if r <= 1e-7:
            p = center + Vector((0, 0, z))
            q = m @ p if m is not None else p
            rings.append([mb.v(q, colfn(t, 0.0, p))])
            continue
        ring = []
        for j in range(seg):
            a = phase + TAU * j / seg
            rr = r * (rfn(t, a) if rfn else 1.0)
            p = center + Vector((math.cos(a) * rr, math.sin(a) * rr, z))
            q = m @ p if m is not None else p
            ring.append(mb.v(q, colfn(t, a, p)))
        rings.append(ring)
    connect_rings(mb, rings)
    return rings


def path_frames(pts, up_hint=Vector((0, 0, 1))):
    n = len(pts)
    T = []
    for i in range(n):
        d = pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]
        T.append(d.normalized() if d.length > 1e-9 else Vector((0, 0, 1)))
    t0 = T[0]
    ref = up_hint if abs(t0.dot(up_hint)) < 0.95 else Vector((1, 0, 0))
    N0 = (ref - t0 * ref.dot(t0)).normalized()
    Ns = [N0]
    for i in range(1, n):
        q = T[i - 1].rotation_difference(T[i])
        Ni = q @ Ns[-1]
        Ni = Ni - T[i] * Ni.dot(T[i])
        Ns.append(Ni.normalized() if Ni.length > 1e-9 else Ns[-1])
    return T, Ns


def tube(mb, pts, radii, seg, colfn, up_hint=Vector((0, 0, 1)), oval=(1.0, 1.0)):
    """パスに沿ったチューブ。radii の 0 は極（閉じた先端）。colfn(t, ang, p, dir)"""
    T, Ns = path_frames(pts, up_hint)
    n = len(pts)
    rings = []
    for i in range(n):
        r = radii[i]
        t = i / max(1, n - 1)
        if r <= 1e-7:
            rings.append([mb.v(pts[i], colfn(t, 0.0, pts[i], T[i]))])
            continue
        B = T[i].cross(Ns[i])
        ring = []
        for j in range(seg):
            a = TAU * j / seg
            d = Ns[i] * math.cos(a) * oval[0] + B * math.sin(a) * oval[1]
            p = pts[i] + d * r
            ring.append(mb.v(p, colfn(t, a, p, d.normalized())))
        rings.append(ring)
    connect_rings(mb, rings)
    return rings


def rod(mb, a, b, r, col, seg=10, caps=True):
    """丸い棒（はしはふた付き）。a, b は Blender の座標"""
    a, b = Vector(a), Vector(b)
    cf = (lambda t, ang, p, d: col(t, p)) if callable(col) else (lambda t, ang, p, d: col)
    if caps:
        tube(mb, [a, a.lerp(b, 1e-4), b.lerp(a, 1e-4), b], [0.0, r, r, 0.0], seg, cf)
    else:
        tube(mb, [a, b], [r, r], seg, cf)


def uv_sphere(mb, center, radius, colfn, seg=16, rings=10, scale=(1, 1, 1), rot=None, dent=None):
    """球。colfn(n) -> rgba（n は中心からの向き）。dent(n) -> 半径倍率（でこぼこ）"""
    prof = []
    for i in range(rings + 1):
        th = math.pi * i / rings
        prof.append((math.sin(th), -math.cos(th)))
    tmp = MB()

    def cf(t, a, p):
        return colfn(p.normalized() if p.length > 1e-9 else Vector((0, 0, -1)))
    lathe(tmp, prof, seg, cf)
    if dent is not None:
        tmp.V = [p * dent(p.normalized() if p.length > 1e-9 else Vector((0, 0, 1))) for p in tmp.V]
    m = Matrix.Translation(Vector(center))
    if rot is not None:
        m = m @ rot
    m = m @ Matrix.Diagonal((scale[0] * radius, scale[1] * radius, scale[2] * radius, 1.0))
    mb.add(tmp, m)


def box(mb, c, s, col, m=None):
    """直方体（面ごとに頂点を分けて、角をくっきり）。c, s は Blender の座標。col は色、または col(法線) -> 色"""
    c = Vector(c)
    h = Vector(s) * 0.5
    faces = [
        (Vector((1, 0, 0)), [(1, -1, -1), (1, 1, -1), (1, 1, 1), (1, -1, 1)]),
        (Vector((-1, 0, 0)), [(-1, 1, -1), (-1, -1, -1), (-1, -1, 1), (-1, 1, 1)]),
        (Vector((0, 1, 0)), [(1, 1, -1), (-1, 1, -1), (-1, 1, 1), (1, 1, 1)]),
        (Vector((0, -1, 0)), [(-1, -1, -1), (1, -1, -1), (1, -1, 1), (-1, -1, 1)]),
        (Vector((0, 0, 1)), [(-1, -1, 1), (1, -1, 1), (1, 1, 1), (-1, 1, 1)]),
        (Vector((0, 0, -1)), [(-1, 1, -1), (1, 1, -1), (1, -1, -1), (-1, -1, -1)]),
    ]
    for n, quad in faces:
        cc = col(n) if callable(col) else col
        ids = []
        for q in quad:
            p = c + Vector((q[0] * h.x, q[1] * h.y, q[2] * h.z))
            if m is not None:
                p = m @ p
            ids.append(mb.v(p, cc))
        mb.f(*ids)


def rounded_box(mb, c, s, r, colfn, seg=4, m=None):
    """角の丸い直方体（スーパー楕円の球で近似）。colfn(n) -> 色"""
    tmp = MB()
    rings = []
    nr = seg * 4
    for i in range(nr + 1):
        th = math.pi * i / nr
        ring = []
        for j in range(nr * 2):
            ph = TAU * j / (nr * 2)
            n = Vector((math.sin(th) * math.cos(ph), math.sin(th) * math.sin(ph), -math.cos(th)))
            # スーパー楕円（角を丸める）
            e = 0.25

            def sp(x):
                return math.copysign(abs(x) ** e, x)
            p = Vector((sp(n.x) * s[0] * 0.5, sp(n.y) * s[1] * 0.5, sp(n.z) * s[2] * 0.5))
            if i == 0 or i == nr:
                ring = [tmp.v(p, colfn(n))]
                break
            ring.append(tmp.v(p, colfn(n)))
        rings.append(ring)
    connect_rings(tmp, rings)
    mm = Matrix.Translation(Vector(c))
    if m is not None:
        mm = m @ mm
    mb.add(tmp, mm)


def disc(mb, center, radius, col, seg=32, up=True, m=None):
    """水平な円板（Blender の Z 上向き）"""
    c = Vector(center)
    ids = []
    for j in range(seg):
        a = TAU * j / seg
        p = c + Vector((math.cos(a) * radius, math.sin(a) * radius, 0))
        ids.append(mb.v(m @ p if m is not None else p, col(p) if callable(col) else col))
    cid = mb.v(m @ c if m is not None else c, col(c) if callable(col) else col)
    for j in range(seg):
        a, b = ids[j], ids[(j + 1) % seg]
        if up:
            mb.f(cid, a, b)
        else:
            mb.f(cid, b, a)


def extrude_profile(mb, prof, depth, col_front, col_side, m=None):
    """XZ 平面の多角形（Blender の座標、反時計回り）を Y 方向に depth だけ厚みをつける（壁・切妻など）"""
    n = len(prof)
    front = []
    back = []
    for x, z in prof:
        p0 = Vector((x, -depth * 0.5, z))
        p1 = Vector((x, depth * 0.5, z))
        front.append(mb.v(m @ p0 if m is not None else p0, col_front))
        back.append(mb.v(m @ p1 if m is not None else p1, col_front))
    # ふた（扇形。凸の形だけ）
    for i in range(1, n - 1):
        mb.f(front[0], front[i], front[i + 1])
        mb.f(back[0], back[i + 1], back[i])
    for i in range(n):
        j = (i + 1) % n
        a0 = Vector((prof[i][0], -depth * 0.5, prof[i][1]))
        a1 = Vector((prof[j][0], -depth * 0.5, prof[j][1]))
        b0 = Vector((prof[i][0], depth * 0.5, prof[i][1]))
        b1 = Vector((prof[j][0], depth * 0.5, prof[j][1]))
        ids = [mb.v(m @ p if m is not None else p, col_side) for p in (a0, b0, b1, a1)]
        mb.f(*ids)


# ---------------------------------------------------------------------------
# Blender オブジェクト化と書き出し
# ---------------------------------------------------------------------------
_VC_MATERIAL = None


def vc_material():
    global _VC_MATERIAL
    if _VC_MATERIAL is not None:
        return _VC_MATERIAL
    mat = bpy.data.materials.new("VertexColor")
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next((nd for nd in nt.nodes if nd.type == "BSDF_PRINCIPLED"), None)
    try:
        attr = nt.nodes.new("ShaderNodeVertexColor")
        attr.layer_name = "Col"
        if bsdf is not None:
            nt.links.new(attr.outputs["Color"], bsdf.inputs["Base Color"])
            if "Roughness" in bsdf.inputs:
                bsdf.inputs["Roughness"].default_value = 0.8
    except Exception as e:  # noqa: BLE001
        print("material setup warning:", e)
    _VC_MATERIAL = mat
    return mat


def build(mb, name, smooth=True, sharp_deg=None):
    """MB を Blender のメッシュオブジェクトにする（頂点カラー Col 付き）"""
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(DESIGN_FIX @ p) for p in mb.V], [], mb.F)
    me.validate(clean_customdata=False)
    me.update(calc_edges=True)
    attr = me.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
    vidx = [0] * len(me.loops)
    me.loops.foreach_get("vertex_index", vidx)
    lin = [s2l(c) for c in mb.C]
    flat = []
    for vi in vidx:
        flat.extend(lin[vi] if vi < len(lin) else (1, 1, 1, 1))
    attr.data.foreach_set("color", flat)
    try:
        me.color_attributes.active_color = attr
        me.color_attributes.render_color_index = me.color_attributes.active_color_index
    except Exception:  # noqa: BLE001
        pass
    me.polygons.foreach_set("use_smooth", [smooth] * len(me.polygons))
    if sharp_deg is not None:
        me.set_sharp_from_angle(angle=math.radians(sharp_deg))
    me.update()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.data.materials.append(vc_material())
    return ob


def export_fbx(ob, out_dir):
    for o in bpy.context.scene.objects:
        o.select_set(False)
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    path = os.path.join(out_dir, ob.name + ".fbx")
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=True,
        object_types={"MESH"},
        use_mesh_modifiers=True,
        mesh_smooth_type="OFF",
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=True,
        colors_type="SRGB",
        prioritize_active_color=True,
        add_leaf_bones=False,
        use_tspace=False,
        embed_textures=False,
        path_mode="AUTO",
    )
    return path


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = "METRIC"
    bpy.context.scene.unit_settings.scale_length = 1.0
    global _VC_MATERIAL
    _VC_MATERIAL = None


def run(makers, default_blend, out_dir=None, blend_out=None):
    """makers の形をすべて作って FBX に書き出し、編集用の .blend も保存する。作ったオブジェクトを返す"""
    if out_dir is None or blend_out is None:
        o, b = parse_args(default_blend)
        out_dir = out_dir or o
        blend_out = blend_out or b
    os.makedirs(out_dir, exist_ok=True)
    os.makedirs(os.path.dirname(blend_out), exist_ok=True)
    reset_scene()
    obs = []
    for mk in makers:
        ob = mk()
        export_fbx(ob, out_dir)
        obs.append(ob)
        print(f"  {ob.name}: {len(ob.data.vertices)} verts")
    # 編集用の .blend は、ならべて見やすく
    x = 0.0
    for ob in obs:
        ob.location.x = x
        x += max(ob.dimensions.x, 1.0) + 1.0
    bpy.ops.wm.save_as_mainfile(filepath=blend_out)
    for ob in obs:
        ob.location.x = 0.0
    return obs


# ---------------------------------------------------------------------------
# フィールドの地面（極座標のあみ。高さと色は関数で）
# ---------------------------------------------------------------------------
def polar_ground(name, radius, flat, height_fn, color_fn, seg=168, near_step=0.45):
    """原点まわりの 円い地面。height_fn(x, z) -> Unity の y、color_fn(x, z) -> 色（x, z は Unity の座標）。
    flat までは near_step おきの こまかい輪、その外は だんだん あらく"""
    mb = MB()
    radii = [0.0]
    r = near_step
    while r < flat + 1.0:
        radii.append(r)
        r += near_step
    while r < radius:
        radii.append(r)
        r += max(0.6, r * 0.07)
    radii.append(radius)
    rings = []
    for ri, rr in enumerate(radii):
        if rr == 0.0:
            rings.append([mb.v(U(0, height_fn(0, 0), 0), color_fn(0, 0))])
            continue
        ring = []
        for j in range(seg):
            a = TAU * j / seg + (0.5 * TAU / seg if ri % 2 else 0.0)
            x, z = math.sin(a) * rr, math.cos(a) * rr
            ring.append(mb.v(U(x, height_fn(x, z), z), color_fn(x, z)))
        rings.append(ring)
    for i in range(len(rings) - 1):
        A, B = rings[i], rings[i + 1]
        if len(A) == 1:
            for j in range(seg):
                mb.f(A[0], B[j], B[(j + 1) % seg])
        else:
            for j in range(seg):
                mb.f(A[j], B[j], B[(j + 1) % seg], A[(j + 1) % seg])
    ob = build(mb, name)
    faces_up(ob)
    return ob


def faces_up(ob):
    """面の向きを、上（書き出す前の Blender の +Z）にそろえる"""
    me = ob.data
    down = sum(1 for p in me.polygons if p.normal.z < 0)
    if down > len(me.polygons) / 2:
        for p in me.polygons:
            p.flip()
        me.update()


def water_sheet(name, x0, x1, z0, z1, y, depth_fn, color, nx=48, nz=48):
    """水面（Unity の x0..x1, z0..z1 の 長方形）。頂点カラーのアルファ = 深さ（depth_fn(x, z) -> 0〜1）"""
    mb = MB()
    ids = []
    for i in range(nz + 1):
        row = []
        for j in range(nx + 1):
            x = lerp(x0, x1, j / nx)
            z = lerp(z0, z1, i / nz)
            row.append(mb.v(U(x, y, z), with_alpha(color, clamp01(depth_fn(x, z)))))
        ids.append(row)
    for i in range(nz):
        for j in range(nx):
            mb.f(ids[i][j], ids[i][j + 1], ids[i + 1][j + 1], ids[i + 1][j])
    ob = build(mb, name)
    faces_up(ob)
    return ob


def backdrop_ring(name, layers, seed=42, skip=None):
    """遠くの山なみ・島。layers = [(きょり, 数, 高さmin, 高さmax, 下の色, 上の色, 雪), ...]。
    skip(角度) が True の向きには置かない（海の向き など）"""
    import random as _r
    mb = MB()
    rnd = _r.Random(seed)
    for (dist, count, hmin, hmax, c0, c1, snow) in layers:
        for k in range(count):
            a = TAU * (k + rnd.uniform(-0.25, 0.25)) / count
            if skip is not None and skip(a):
                continue
            d = dist + rnd.uniform(-10, 10)
            h = rnd.uniform(hmin, hmax)
            w = h * rnd.uniform(1.4, 2.0)
            cx, cz = math.sin(a) * d, math.cos(a) * d
            prof = []
            n = 9
            for i in range(n + 1):
                t = i / n
                rr = w * (1.0 - t) ** 0.9 if i < n else 0.0
                zz = h * (1.0 - (1.0 - t) ** 2.2) - 4.0
                prof.append((rr, zz))
            prof[0] = (w * 1.05, -6.0)

            def colf(t, ang, p, c0=c0, c1=c1, snow=snow):
                c = mixc(c0, c1, t * 0.8)
                if snow and t > 0.78:
                    c = mixc(c, (1, 1, 1, 1), 0.6)
                return with_alpha(c, 0.0)
            ph = rnd.random() * 9
            lathe(mb, prof, 14, colf, center=U(cx, 0, cz), rfn=lambda t, ang, s=ph: 1.0 + 0.12 * math.sin(ang * 3 + s))
    return build(mb, name)
