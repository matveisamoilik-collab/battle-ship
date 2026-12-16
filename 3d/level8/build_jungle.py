"""
Level 8 "Jungle Temple" model generator (Blender 4.5, headless).

Run from the project root:
  "C:\\Program Files\\Blender Foundation\\Blender 4.5\\blender.exe" -b --factory-startup --python 3d/level8/build_jungle.py

Builds every Level 8 model procedurally (seeded, so the output is reproducible), saves
3d/level8/jungle.blend and exports two FBX files next to this script:
  JungleIsland.fbx - sandy jungle island (r 22.5 at the waterline) with palm trees, bushes, a rocky
                     outcrop and a giant ancient stone head facing -Z (toward the player spawn),
                     plus a wooden dock on the +X side
  StoneShip.fbx    - enemy ship: a hull of rough stone overgrown with moss and lianas, a boulder
                     cabin, a stone mast at the stern (highest point) and a stone cannon at the bow.
                     12 units long, bow +Z in these coordinates (imports bow -Z, like DreadholdBoat).

All geometry is written in UNITY coordinates (Y up, +Z forward, metres = Unity units) and
converted with U() to Blender space. Unity imports the FBX with bakeAxisConversion = true.
Layout numbers must match the L8* constants in GameSetup.BuildJungleTemple().
Every FBX must stay under 2 MB - the script fails loudly if one does not.
"""

import bpy
import bmesh
import math
import os
import random
import sys

try:
    OUT_DIR = os.path.dirname(os.path.realpath(__file__))
except NameError:
    OUT_DIR = os.path.join(os.getcwd(), "3d", "level8")

MAX_BYTES = 2 * 1024 * 1024

MAT_COLORS = {
    "L8_Sand":          (0.86, 0.76, 0.52),
    "L8_Grass":         (0.28, 0.52, 0.16),
    "L8_Rock":          (0.42, 0.40, 0.36),
    "L8_Statue":        (0.56, 0.53, 0.46),
    "L8_StatueDark":    (0.12, 0.11, 0.10),
    "L8_Moss":          (0.30, 0.45, 0.15),
    "L8_PalmTrunk":     (0.50, 0.36, 0.20),
    "L8_PalmLeaf":      (0.20, 0.55, 0.14),
    "L8_Coconut":       (0.35, 0.22, 0.10),
    "L8_Wood":          (0.45, 0.30, 0.16),
    "L8_Vine":          (0.22, 0.36, 0.12),
    "L8_Leaf":          (0.18, 0.48, 0.14),
    "L8_Bush":          (0.16, 0.40, 0.12),
    "L8_ShipStone":     (0.45, 0.43, 0.40),
    "L8_ShipStoneDark": (0.25, 0.24, 0.23),
}


def U(x, y, z):
    """Unity (x, y, z) -> Blender (x, y, z) for an FBX exported -Z forward / Y up."""
    return (-x, -z, y)


def get_mat(name):
    m = bpy.data.materials.get(name)
    if m is None:
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        c = MAT_COLORS[name]
        bsdf = m.node_tree.nodes.get("Principled BSDF")
        if bsdf is not None:
            bsdf.inputs["Base Color"].default_value = (c[0], c[1], c[2], 1.0)
            bsdf.inputs["Roughness"].default_value = 0.9
        m.diffuse_color = (c[0], c[1], c[2], 1.0)
    return m


# ---------------------------------------------------------------------------
# Mesh builder (Unity coordinates) - same as 3d/level6/build_dreadhold.py plus a few helpers
# ---------------------------------------------------------------------------
class MB:
    def __init__(self):
        self.verts = []
        self.faces = []
        self.fmats = []
        self.mats = []

    def mat(self, name):
        if name not in self.mats:
            self.mats.append(name)
        return self.mats.index(name)

    def v(self, p):
        self.verts.append(tuple(p))
        return len(self.verts) - 1

    def f(self, idx, mat):
        self.faces.append(tuple(idx))
        self.fmats.append(self.mat(mat))

    def box(self, c, size, mat, yaw=0.0, pitch=0.0):
        sx, sy, sz = size[0] / 2, size[1] / 2, size[2] / 2
        cy, sy_ = math.cos(math.radians(yaw)), math.sin(math.radians(yaw))
        cp, sp = math.cos(math.radians(pitch)), math.sin(math.radians(pitch))
        ids = []
        for dx, dy, dz in ((-1, -1, -1), (1, -1, -1), (1, 1, -1), (-1, 1, -1),
                           (-1, -1, 1), (1, -1, 1), (1, 1, 1), (-1, 1, 1)):
            x, y, z = dx * sx, dy * sy, dz * sz
            y, z = y * cp - z * sp, y * sp + z * cp
            x, z = x * cy + z * sy_, -x * sy_ + z * cy
            ids.append(self.v((c[0] + x, c[1] + y, c[2] + z)))
        a, b, cc, d, e, f_, g, h = ids
        for q in ((a, b, cc, d), (e, h, g, f_), (a, e, f_, b), (b, f_, g, cc), (cc, g, h, d), (d, h, e, a)):
            self.f(q, mat)

    def frustum(self, cx, cz, y0, y1, hw0, hd0, hw1, hd1, mat):
        """Rectangular frustum (axis aligned), bottom half-size (hw0, hd0), top (hw1, hd1)."""
        lo = [self.v((cx + sx * hw0, y0, cz + sz * hd0)) for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        hi = [self.v((cx + sx * hw1, y1, cz + sz * hd1)) for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        self.f(tuple(reversed(lo)), mat)
        self.f(tuple(hi), mat)
        for j in range(4):
            k = (j + 1) % 4
            self.f((lo[j], lo[k], hi[k], hi[j]), mat)

    def tube(self, p0, p1, r0, r1, seg, mat, cap0=True, cap1=True, phase=0.0):
        ax = [p1[i] - p0[i] for i in range(3)]
        ln = math.sqrt(sum(a * a for a in ax)) or 1e-6
        ax = [a / ln for a in ax]
        ref = (0.0, 1.0, 0.0) if abs(ax[1]) < 0.9 else (1.0, 0.0, 0.0)
        u = [ax[1] * ref[2] - ax[2] * ref[1], ax[2] * ref[0] - ax[0] * ref[2], ax[0] * ref[1] - ax[1] * ref[0]]
        ul = math.sqrt(sum(a * a for a in u))
        u = [a / ul for a in u]
        w = [ax[1] * u[2] - ax[2] * u[1], ax[2] * u[0] - ax[0] * u[2], ax[0] * u[1] - ax[1] * u[0]]

        def ring(p, r):
            out = []
            for j in range(seg):
                a = 2 * math.pi * j / seg + phase
                out.append(self.v([p[i] + (u[i] * math.cos(a) + w[i] * math.sin(a)) * r for i in range(3)]))
            return out

        b = ring(p0, r0)
        if r1 <= 1e-6:
            tip = self.v(p1)
            for j in range(seg):
                self.f((b[j], b[(j + 1) % seg], tip), mat)
        else:
            t = ring(p1, r1)
            for j in range(seg):
                k = (j + 1) % seg
                self.f((b[j], b[k], t[k], t[j]), mat)
            if cap1:
                self.f(tuple(t), mat)
        if cap0:
            self.f(tuple(reversed(b)), mat)

    def path(self, pts, r0, r1, seg, mat):
        """Bent tube along a polyline (segments overlap slightly at the joints)."""
        n = len(pts) - 1
        for i in range(n):
            ra = r0 + (r1 - r0) * i / n
            rb = r0 + (r1 - r0) * (i + 1) / n
            self.tube(pts[i], pts[i + 1], ra, rb, seg, mat, cap0=(i == 0), cap1=True)

    def rock(self, c, radius, mat, rng, squash=0.7, subdiv=1, stretch=(1.0, 1.0)):
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=1.0)
        base = len(self.verts)
        for vert in bm.verts:
            k = rng.uniform(0.78, 1.18)
            x, y, z = vert.co.x * k * stretch[0], vert.co.z * k * squash, vert.co.y * k * stretch[1]
            self.v((c[0] + x * radius, c[1] + y * radius, c[2] + z * radius))
        for face in bm.faces:
            self.f([base + vv.index for vv in face.verts], mat)
        bm.free()

    def leaf(self, c, direction, length, width, mat, thick=0.04):
        """Small diamond leaf (closed slab) pointing along direction (x, y, z)."""
        dx, dy, dz = direction
        ln = math.sqrt(dx * dx + dy * dy + dz * dz) or 1.0
        dx, dy, dz = dx / ln, dy / ln, dz / ln
        # side vector: horizontal, perpendicular to the direction
        sx, sz = -dz, dx
        sl = math.sqrt(sx * sx + sz * sz) or 1.0
        sx, sz = sx / sl, sz / sl
        pts = [(0.0, 0.0), (0.45, width / 2), (1.0, 0.0), (0.45, -width / 2)]
        outline = [(c[0] + dx * t * length + sx * s, c[1] + dy * t * length, c[2] + dz * t * length + sz * s)
                   for t, s in pts]
        lo = [self.v((p[0], p[1] - thick / 2, p[2])) for p in outline]
        hi = [self.v((p[0], p[1] + thick / 2, p[2])) for p in outline]
        self.f(tuple(hi), mat)
        self.f(tuple(reversed(lo)), mat)
        for j in range(4):
            k = (j + 1) % 4
            self.f((lo[j], lo[k], hi[k], hi[j]), mat)

    def build(self, name, origin=(0.0, 0.0, 0.0)):
        bverts = [U(p[0] - origin[0], p[1] - origin[1], p[2] - origin[2]) for p in self.verts]
        me = bpy.data.meshes.new(name)
        me.from_pydata(bverts, [], self.faces)
        me.update()
        for mname in self.mats:
            me.materials.append(get_mat(mname))
        for i, poly in enumerate(me.polygons):
            poly.material_index = self.fmats[i]
        bm = bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(me)
        bm.free()
        obj = bpy.data.objects.new(name, me)
        obj.location = U(*origin)
        bpy.context.scene.collection.objects.link(obj)
        return obj


def vine_with_leaves(mb, pts, rng, radius=0.08, leaf_every=0.7, leaf_len=0.45, vine="L8_Vine", leaf="L8_Leaf"):
    mb.path(pts, radius, radius * 0.7, 5, vine)
    for i in range(len(pts) - 1):
        a, b = pts[i], pts[i + 1]
        seg_len = math.dist(a, b)
        n = max(1, int(seg_len / leaf_every))
        for k in range(n):
            t = (k + rng.uniform(0.2, 0.8)) / n
            p = [a[j] + (b[j] - a[j]) * t for j in range(3)]
            ang = rng.uniform(0, 2 * math.pi)
            d = (math.cos(ang), rng.uniform(-0.6, 0.3), math.sin(ang))
            mb.leaf(p, d, leaf_len * rng.uniform(0.8, 1.2), leaf_len * 0.55, leaf)


# ---------------------------------------------------------------------------
# Island (origin = island centre at sea level)
# ---------------------------------------------------------------------------
ISLAND_PROFILE = [  # (y, radius) from below the waterline up to the hill top
    (-3.0, 23.5), (0.0, 22.5), (0.5, 21.2), (0.9, 18.8),
    (2.2, 17.0), (4.0, 14.5), (6.2, 11.5), (8.0, 8.0), (9.2, 4.5), (9.6, 1.5),
]
SAND_RINGS = 3            # faces below ring index 3 are beach sand
STATUE_Z = -5.0           # stone head centre (x = 0), faces -Z
STATUE_BASE_Y = 7.5
HEAD_PIVOT = (0.0, 10.8, STATUE_Z)   # StoneHead.fbx origin: neck base centre (yaw axis)
DOCK_X0, DOCK_X1, DOCK_Y = 15.0, 22.5, 1.1


def surface_height(r):
    pts = sorted([(rr, yy) for yy, rr in ISLAND_PROFILE[1:]])
    if r <= pts[0][0]:
        return pts[0][1]
    for (ra, ya), (rb, yb) in zip(pts, pts[1:]):
        if ra <= r <= rb:
            t = (r - ra) / (rb - ra)
            return ya + (yb - ya) * t
    return 0.0


def build_island_ground(mb, rng):
    seg = 80
    rings = []
    for k, (y, r) in enumerate(ISLAND_PROFILE):
        ring = []
        for j in range(seg):
            a = 2 * math.pi * j / seg
            noise = 0.04 * math.sin(3 * a + 0.7) + 0.03 * math.sin(7 * a + k) + rng.uniform(-0.015, 0.015)
            rr = r * (1.0 + noise)
            yy = y + (rng.uniform(-0.2, 0.2) if 3 < k < len(ISLAND_PROFILE) - 1 else 0.0)
            ring.append(mb.v((math.sin(a) * rr, yy, math.cos(a) * rr)))
        rings.append(ring)
    for k in range(len(rings) - 1):
        for j in range(seg):
            jn = (j + 1) % seg
            m = "L8_Sand" if k < SAND_RINGS else "L8_Grass"
            mb.f((rings[k][j], rings[k][jn], rings[k + 1][jn], rings[k + 1][j]), m)
    top_c = mb.v((0.0, ISLAND_PROFILE[-1][0] + 0.2, 0.0))
    bot_c = mb.v((0.0, ISLAND_PROFILE[0][0], 0.0))
    for j in range(seg):
        jn = (j + 1) % seg
        mb.f((rings[-1][j], rings[-1][jn], top_c), "L8_Grass")
        mb.f((rings[0][jn], rings[0][j], bot_c), "L8_Sand")


def build_statue(mb, hb, rng):
    """Giant ancient stone head (moai-like) facing -Z, set into a rocky outcrop.
    The head (neck up) goes into hb — a separate model (StoneHead.fbx, pivot HEAD_PIVOT) so the game
    can turn it; torso, outcrop and shoulder moss stay in the island (mb)."""
    S, D, M = "L8_Statue", "L8_StatueDark", "L8_Moss"
    cz = STATUE_Z
    # shoulders / torso block, half buried in the hill
    mb.frustum(0, cz, STATUE_BASE_Y, 10.8, 3.4, 2.5, 3.1, 2.3, S)
    # head: slightly wider at the brow
    y0, y1 = 10.8, 19.6
    hw0, hd0, hw1, hd1 = 2.5, 2.0, 2.9, 2.35
    hb.frustum(0, cz, y0, y1, hw0, hd0, hw1, hd1, S)

    def front(y):  # z of the face plane at height y
        t = (y - y0) / (y1 - y0)
        return cz - (hd0 + (hd1 - hd0) * t)

    def half_w(y):
        t = (y - y0) / (y1 - y0)
        return hw0 + (hw1 - hw0) * t

    # heavy brow ridge
    hb.box((0, 17.2, front(17.2) - 0.35), (2 * half_w(17.2) + 0.2, 0.9, 0.9), S)
    # deep eye sockets (dark) under the brow
    for sx in (-1, 1):
        hb.box((sx * 1.2, 16.2, front(16.2) - 0.05), (1.35, 0.85, 0.2), D)
    # long nose: bridge + broad tip with nostrils
    hb.box((0, 15.2, front(15.2) - 0.45), (1.05, 2.6, 1.0), S)
    hb.box((0, 13.75, front(13.75) - 0.8), (1.8, 1.0, 1.7), S)
    for sx in (-1, 1):
        hb.box((sx * 0.45, 13.22, front(13.22) - 1.2), (0.38, 0.12, 0.5), D)
    # pursed lips with a dark line, jutting chin
    hb.box((0, 12.85, front(12.85) - 0.35), (2.9, 0.45, 0.7), S)
    hb.box((0, 12.55, front(12.55) - 0.3), (2.7, 0.14, 0.65), D)
    hb.box((0, 12.25, front(12.25) - 0.35), (2.8, 0.45, 0.7), S)
    hb.box((0, 11.35, front(11.35) - 0.35), (3.4, 1.2, 0.9), S)
    # long ears
    for sx in (-1, 1):
        hb.box((sx * (half_w(15.0) + 0.25), 15.0, cz - 0.2), (0.55, 4.2, 1.5), S)
        hb.box((sx * (half_w(15.0) + 0.45), 15.0, cz - 0.25), (0.15, 3.2, 0.9), D)
    # cracks on the cheeks
    hb.box((-1.9, 14.6, front(14.6) - 0.03), (0.12, 1.6, 0.1), D, pitch=0.0)
    hb.box((1.7, 18.4, front(18.4) - 0.03), (0.1, 1.1, 0.1), D)
    # moss cap and moss on the shoulders
    hb.rock((0, y1 + 0.25, cz), 3.1, M, rng, squash=0.28, subdiv=2, stretch=(1.0, 0.85))
    for sx in (-1, 1):
        mb.rock((sx * 2.6, 10.9, cz + 0.3), 1.3, M, rng, squash=0.35)
    # lianas hanging from the moss cap down the sides and the face corners
    for sx in (-1, 1):
        for dz in (-1.9, 0.0, 1.6):
            x = sx * (half_w(y1) + 0.12)
            pts = [(x * 0.95, y1 + 0.1, cz + dz)]
            for i in range(1, 6):
                y = y1 - i * 1.55
                pts.append((sx * (half_w(max(y, y0)) + 0.15 + 0.12 * math.sin(i * 1.7)), y, cz + dz + 0.15 * math.sin(i)))
            vine_with_leaves(hb, pts, rng, radius=0.09, leaf_len=0.5)
    for sx in (-1, 1):  # one each side of the face
        x = sx * 2.1
        pts = [(x, y1 + 0.05, front(y1) - 0.1)]
        for i in range(1, 4):
            y = y1 - i * 1.3
            pts.append((x + sx * 0.1 * i, y, front(y) - 0.12))
        vine_with_leaves(hb, pts, rng, radius=0.08, leaf_len=0.45)

    # rocky outcrop behind and around the head
    outcrop = [(-4.6, 9.0, -3.6, 3.4), (4.8, 8.8, -3.2, 3.2), (-2.6, 11.0, -1.4, 3.0), (2.9, 11.2, -1.0, 3.2),
               (0.0, 12.5, -1.8, 3.4), (-6.2, 7.2, -6.8, 2.3), (6.3, 7.0, -6.5, 2.2), (0.0, 9.6, 1.5, 3.5)]
    for x, y, z, r in outcrop:
        mb.rock((x, y, z), r, "L8_Rock", rng, squash=0.85, subdiv=1)
    for x, y, z, r in outcrop[:5]:
        mb.rock((x, y + r * 0.6, z), r * 0.65, "L8_Moss", rng, squash=0.3)


def build_palm(mb, rng, base, height, lean_dir, lean):
    seg_n = 7
    pts = []
    for i in range(seg_n + 1):
        t = i / seg_n
        bend = lean * t * t
        pts.append((base[0] + lean_dir[0] * bend, base[1] + height * t, base[2] + lean_dir[1] * bend))
    for i in range(seg_n):
        r0 = 0.42 - 0.17 * i / seg_n
        r1 = 0.42 - 0.17 * (i + 1) / seg_n
        mb.tube(pts[i], pts[i + 1], r0 * 1.12, r1, 7, "L8_PalmTrunk", cap0=(i == 0), cap1=True)
    top = pts[-1]
    # coconuts
    for k in range(3):
        a = 2 * math.pi * k / 3 + rng.uniform(0, 1)
        mb.rock((top[0] + math.cos(a) * 0.35, top[1] - 0.35, top[2] + math.sin(a) * 0.35), 0.24,
                "L8_Coconut", rng, squash=1.0)
    # fronds: drooping, tapering closed slabs
    n_fronds = 8
    a0 = rng.uniform(0, 2 * math.pi)
    for k in range(n_fronds):
        a = a0 + 2 * math.pi * k / n_fronds + rng.uniform(-0.15, 0.15)
        L = rng.uniform(3.8, 4.8)
        rise = rng.uniform(0.6, 1.2)
        dx, dz = math.cos(a), math.sin(a)
        sx, sz = -dz, dx
        steps = 6
        top_ids, bot_ids = [], []
        for s in range(steps + 1):
            t = s / steps
            d = L * t
            y = top[1] + rise * math.sin(math.pi * t * 0.8) - 2.0 * t * t
            w = 0.75 * math.sin(math.pi * min(1.0, t * 1.15 + 0.05)) + 0.05
            cx, cz = top[0] + dx * d, top[2] + dz * d
            row_t = [mb.v((cx - sx * w, y - 0.15 * w, cz - sz * w)), mb.v((cx, y + 0.06, cz)),
                     mb.v((cx + sx * w, y - 0.15 * w, cz + sz * w))]
            row_b = [mb.v((p[0], p[1] - 0.07, p[2])) for p in (mb.verts[i] for i in row_t)]
            top_ids.append(row_t)
            bot_ids.append(row_b)
        for s in range(steps):
            a_, b_ = top_ids[s], top_ids[s + 1]
            c_, d_ = bot_ids[s], bot_ids[s + 1]
            for j in range(2):
                mb.f((a_[j], b_[j], b_[j + 1], a_[j + 1]), "L8_PalmLeaf")
                mb.f((c_[j + 1], d_[j + 1], d_[j], c_[j]), "L8_PalmLeaf")
            mb.f((a_[0], c_[0], d_[0], b_[0]), "L8_PalmLeaf")
            mb.f((b_[2], d_[2], c_[2], a_[2]), "L8_PalmLeaf")
        mb.f((top_ids[0][0], top_ids[0][1], top_ids[0][2], bot_ids[0][2], bot_ids[0][1], bot_ids[0][0]), "L8_PalmLeaf")
        mb.f((top_ids[-1][2], top_ids[-1][1], top_ids[-1][0], bot_ids[-1][0], bot_ids[-1][1], bot_ids[-1][2]),
             "L8_PalmLeaf")


def build_dock(mb):
    W = "L8_Wood"
    for x in (DOCK_X0 + 1.0, DOCK_X0 + 3.5, DOCK_X0 + 6.0, DOCK_X1 - 0.2):
        for z in (-1.15, 1.15):
            mb.tube((x, -2.0, z), (x, DOCK_Y + 0.35, z), 0.17, 0.16, 6, W)
    x = DOCK_X0
    while x < DOCK_X1:
        mb.box((x + 0.25, DOCK_Y, 0.0), (0.48, 0.12, 2.6), W)
        x += 0.55
    for z in (-1.25, 1.25):
        mb.box(((DOCK_X0 + DOCK_X1) / 2, DOCK_Y - 0.15, z), (DOCK_X1 - DOCK_X0, 0.16, 0.16), W)


def in_statue_zone(x, z):
    return abs(x) < 7.5 and -11.0 < z < 4.0


def build_island():
    rng = random.Random(8008)
    mb = MB()
    hb = MB()
    build_island_ground(mb, rng)
    build_statue(mb, hb, rng)
    build_dock(mb)

    # Palm trees around the island (not in front of the stone head, not on the dock)
    placed, tries = 0, 0
    palms = []
    while placed < 13 and tries < 500:
        tries += 1
        a = rng.uniform(0, 2 * math.pi)
        r = rng.uniform(6.0, 18.0)
        x, z = math.sin(a) * r, math.cos(a) * r
        if in_statue_zone(x, z) or (x > 13 and abs(z) < 4) or (z < -8 and abs(x) < 9):
            continue
        if any(math.hypot(x - px, z - pz) < 4.2 for px, pz in palms):
            continue
        palms.append((x, z))
        lean_dir = (x / max(r, 0.01), z / max(r, 0.01))
        build_palm(mb, rng, (x, surface_height(r) - 0.3, z), rng.uniform(7.0, 10.5), lean_dir,
                   rng.uniform(1.0, 2.6))
        placed += 1

    # Jungle bushes on the grass, rocks along the shore
    for i in range(34):
        a = rng.uniform(0, 2 * math.pi)
        r = rng.uniform(4.0, 18.0)
        x, z = math.sin(a) * r, math.cos(a) * r
        if (z < -9 and abs(x) < 4) or (x > 14 and abs(z) < 2.5):
            continue
        mb.rock((x, surface_height(r) + 0.25, z), rng.uniform(0.8, 1.6),
                "L8_Bush" if i % 3 else "L8_Leaf", rng, squash=0.75)
    for i in range(14):
        a = rng.uniform(0, 2 * math.pi)
        if abs(math.degrees(a) - 90) < 15:   # keep the dock clear
            continue
        r = rng.uniform(19.5, 22.0)
        mb.rock((math.sin(a) * r, rng.uniform(-0.3, 0.4), math.cos(a) * r), rng.uniform(1.0, 2.0),
                "L8_Rock", rng, squash=0.7)
    head = hb.build("StoneHead", origin=HEAD_PIVOT)
    head.location = (0.0, 0.0, 0.0)   # vertices are pivot-relative; Unity places it at HEAD_PIVOT
    return mb.build("JungleIsland"), head


# ---------------------------------------------------------------------------
# Enemy stone ship (origin = waterline centre, bow +Z, 12 long)
# ---------------------------------------------------------------------------
SHIP_SECTIONS = [  # (z, half-width, deck y, keel y)
    (-6.0, 1.9, 1.8, -0.2), (-5.0, 2.3, 1.7, -0.5), (-2.5, 2.6, 1.6, -0.7), (0.5, 2.6, 1.6, -0.7),
    (3.0, 2.2, 1.7, -0.6), (4.8, 1.3, 1.9, -0.4), (6.0, 0.12, 2.2, 0.0),
]


def ship_section(z):
    for (za, wa, da, ka), (zb, wb, db, kb) in zip(SHIP_SECTIONS, SHIP_SECTIONS[1:]):
        if za <= z <= zb:
            t = (z - za) / (zb - za)
            return wa + (wb - wa) * t, da + (db - da) * t
    return SHIP_SECTIONS[-1][1], SHIP_SECTIONS[-1][2]


def build_stone_ship():
    rng = random.Random(8118)
    mb = MB()
    S, SD, M = "L8_ShipStone", "L8_ShipStoneDark", "L8_Moss"

    # Rough stone hull: closed loop profile per section, deck on top, vertices jittered for a rocky look
    rows = []
    for idx, (z, w, yd, yk) in enumerate(SHIP_SECTIONS):
        prof = [(-w, yd), (-w * 1.08, 0.9), (-w * 0.95, 0.0), (-w * 0.6, yk * 0.75), (0.0, yk),
                (w * 0.6, yk * 0.75), (w * 0.95, 0.0), (w * 1.08, 0.9), (w, yd), (0.0, yd + 0.25)]
        end = idx in (0, len(SHIP_SECTIONS) - 1)
        row = []
        for x, y in prof:
            j = 0.0 if end else 0.22
            row.append(mb.v((x + rng.uniform(-j, j), y + rng.uniform(-j, j) * 0.6, z + rng.uniform(-j, j))))
        rows.append(row)
    n = len(rows[0])
    for k in range(len(rows) - 1):
        a, b = rows[k], rows[k + 1]
        for j in range(n):
            jn = (j + 1) % n
            if j >= 8:
                m = M                      # deck: mossy
            elif 2 <= j <= 5:
                m = SD                     # below the waterline: dark stone
            else:
                m = S
            mb.f((a[j], a[jn], b[jn], b[j]), m)
    mb.f(tuple(rows[0]), S)                # stern
    mb.f(tuple(reversed(rows[-1])), S)     # bow tip
    # Rough boulders grown into both hull sides, so the hull reads as rock rather than a smooth boat
    for side in (-1, 1):
        z = -5.4
        while z < 4.6:
            w, yd = ship_section(z)
            r = rng.uniform(0.55, 0.95)
            y = rng.uniform(0.0, yd - 0.5)
            mb.rock((side * (w * 0.98), y, z), r, S if rng.random() < 0.7 else SD, rng, squash=0.85,
                    stretch=(0.6, 1.2))
            z += rng.uniform(0.9, 1.4)

    # Boulder cabin with dark cave windows
    mb.rock((0.0, 2.9, -1.6), 2.1, S, rng, squash=0.72, subdiv=2, stretch=(0.95, 1.1))
    for sx in (-0.7, 0.7):
        mb.box((sx, 3.0, 0.62), (0.5, 0.55, 0.3), SD)
    mb.rock((0.0, 4.35, -1.7), 1.45, M, rng, squash=0.3, subdiv=1)

    # Stone mast at the stern (highest point - Build All uses it to check the bow direction)
    mb.tube((0, 1.6, -4.4), (0, 7.4, -4.4), 0.55, 0.38, 7, S)
    mb.rock((0, 7.55, -4.4), 0.75, M, rng, squash=0.6)
    mb.rock((0, 2.0, -4.4), 0.95, S, rng, squash=0.6)

    # Bow: stone cannon on a rock mount, pointed ram
    mb.rock((0.0, 2.1, 2.6), 0.85, SD, rng, squash=0.7)
    mb.tube((0, 2.45, 2.4), (0, 2.6, 4.6), 0.36, 0.3, 8, SD)
    mb.tube((0, 2.6, 4.5), (0, 2.62, 4.7), 0.38, 0.38, 8, S)
    mb.tube((0, 1.2, 5.6), (0, 1.0, 6.9), 0.5, 0.0, 6, SD, cap1=False)

    # Moss patches and small rocks on the deck
    for z, x in ((-5.2, 0.9), (-3.0, -1.4), (1.3, 1.3), (3.6, -0.8), (0.9, -1.6)):
        _, yd = ship_section(z)
        mb.rock((x, yd + 0.1, z), rng.uniform(0.5, 0.8), M, rng, squash=0.35)

    # Lianas hanging over both sides of the hull (outside the hull surface so they stay visible)
    for side in (-1, 1):
        for z0 in (-5.2, -3.9, -2.4, -0.9, 0.6, 2.0, 3.3):
            w, yd = ship_section(z0)
            drift = rng.uniform(-0.4, 0.4)
            pts = [(side * (w * 0.85), yd + 0.18, z0)]
            for i in range(1, 5):
                t = i / 4
                y = yd - (yd + 0.35) * t
                bulge = 1.10 if y > 0.4 else 1.02
                pts.append((side * (w * bulge + 0.45 + 0.08 * math.sin(i * 2.1)), y, z0 + drift * t))
            vine_with_leaves(mb, pts, rng, radius=0.085, leaf_every=0.5, leaf_len=0.5)
    # Lianas looping over the boulder cabin, deck to deck
    for dz in (-2.6, -1.4, -0.4):
        pts = []
        for i in range(7):
            t = i / 6
            a = math.pi * t
            pts.append((-math.cos(a) * 2.6, 1.75 + math.sin(a) * 3.4, -1.6 + dz * 0.5 + 0.3 * math.sin(a * 2)))
        vine_with_leaves(mb, pts, rng, radius=0.08, leaf_every=0.6, leaf_len=0.4)
    # Liana spiralling up the mast
    pts = []
    for i in range(13):
        t = i / 12
        a = t * 2.4 * 2 * math.pi
        r = 0.6 - 0.15 * t
        pts.append((math.cos(a) * r, 1.8 + 5.4 * t, -4.4 + math.sin(a) * r))
    vine_with_leaves(mb, pts, rng, radius=0.07, leaf_every=0.5, leaf_len=0.35)
    # Lianas sagging from the mast top to the bow and to both stern corners
    for end in ((0.0, 2.6, 2.4), (-1.7, 1.9, -5.6), (1.7, 1.9, -5.6)):
        start = (0.0, 7.1, -4.4)
        pts = []
        for i in range(8):
            t = i / 7
            p = [start[j] + (end[j] - start[j]) * t for j in range(3)]
            p[1] -= 0.9 * math.sin(math.pi * t)
            pts.append(tuple(p))
        vine_with_leaves(mb, pts, rng, radius=0.06, leaf_every=0.65, leaf_len=0.35)
    return mb.build("StoneShip")


# ---------------------------------------------------------------------------
# Export
# ---------------------------------------------------------------------------
def export(objs, filename):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    path = os.path.join(OUT_DIR, filename)
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={"MESH"},
        axis_forward="-Z", axis_up="Y", apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL", bake_space_transform=False,
        mesh_smooth_type="FACE", add_leaf_bones=False, use_mesh_modifiers=True,
        path_mode="AUTO", embed_textures=False)
    size = os.path.getsize(path)
    tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objs)
    print("[Jungle] %-18s %8.1f KB  %6d tris  %d objects" % (filename, size / 1024.0, tris, len(objs)))
    return path, size


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0

    island, head = build_island()
    results = [
        export([island], "JungleIsland.fbx"),
        export([head], "StoneHead.fbx"),
        export([build_stone_ship()], "StoneShip.fbx"),
    ]
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT_DIR, "jungle.blend"), compress=True)

    too_big = [(p, s) for p, s in results if s > MAX_BYTES]
    if too_big:
        for p, s in too_big:
            print("[Jungle] ERROR: %s is %.2f MB (limit 2 MB)" % (p, s / 1048576.0))
        sys.exit(1)
    print("[Jungle] All models exported, every FBX under 2 MB.")


main()
