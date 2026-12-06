"""Generator task parts: a small petrol generator for the catwalk, its ice, the mallet and the electric lights.

Exports Assets/Game/Models/GeneratorParts.fbx. Each object has its own pivot:
  GeneratorBody   frame, tank, engine, alternator, control panel, muffler. Pivot: floor centre of the footprint,
                  control panel and pull start facing -Y (the front)
  PullHandle      starter T-grip, pivot at the grip (rest position: PULL_REST, relative to the body)
  IceChunk_0..7   ice that builds up on the generator, thinnest glaze (0) to thickest crust (7). Pivot: the chunk's
                  centre, so a knocked-off chunk can tumble. Positions are relative to the body pivot.
  Mallet          rubber ice mallet, pivot at the grip, handle along +Z
  MalletHook      wall bracket with two pegs, pivot on the wall face, sticking out along -Y
  WorkLamp        caged electric lamp that replaces the desk lantern, pivot at the base
  CeilingLight    pendant shade, pivot at the ceiling
  Floodlight      flood on a base plate bolted to the railing cap, pivot under the plate, lens facing -Y
  PowerCable      from the panel outlet across the deck into the cab wall, relative to the body pivot as placed

Placement (tower coordinates, from the Escape Room's build_tower.py): the catwalk is only 0.9 m clear between the
cab wall and the railing collider, too narrow for a generator against the wall, so it stands diagonally in the SE
corner, facing the cab corner. GEN_POS / GEN_YAW give that placement; the setup tool in Unity uses the same numbers.

Background:  blender --background --python SourceArt/build_generator.py
Inside a running Blender: call main(reset=False); it builds into its own "GeneratorParts" scene.
"""
import math, os, sys, zlib

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.dont_write_bytecode = True
import bpy
from mathutils import Matrix, Vector
import numpy as np
from bgeo import MB, vec, register_material, reset_scene, export_fbx

ROOT = os.path.dirname(HERE)
OUT = os.path.join(ROOT, "Assets", "Game", "Models", "GeneratorParts.fbx")
SCENE = "GeneratorParts"

# Tower numbers (build_tower.py)
CAB, WALK, RAIL_IN = 3.65, 4.65, 4.55          # cab outer half-width, catwalk edge, railing collider inner face
RAIL_TOP = 1.05 + 0.05                           # top of the railing cap above the deck

# Generator: 0.5 x 0.3 m footprint, stood diagonally in the SE corner, front towards the cab corner.
GX, GY, GH = 0.25, 0.15, 0.46                     # half-length, half-depth, height
_d = (0.25 + GY + 0.03) / math.sqrt(2)            # back edge chord + depth + gap, along the diagonal
GEN_POS = (RAIL_IN - _d, -RAIL_IN + _d)
GEN_YAW = -135.0                                  # degrees about +Z: local -Y (front) faces the cab corner

PAINT, IRON, BLACK, GREY = "M_GeneratorPaint", "M_Iron", "M_PlasticBlack", "M_PaintedMetal"
GLOW, ICE, WOOD, BRASS, PAPER = "M_BulbGlow", "M_Ice", "M_WoodFurniture", "M_Brass", "M_Paper"

RECOIL = (-0.12, -0.13, 0.15)                     # where the cord leaves the recoil starter
PULL_REST = (-0.12, -0.165, 0.15)
OUTLET = (0.17, -0.13, 0.10)
ICE_CHUNKS = 8


def body():
    m = MB("GeneratorBody")
    r = 0.011
    x0, x1, y0, y1 = -0.24, 0.24, -0.14, 0.14
    zb, zt = 0.035, 0.385
    corners = [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]
    for (ax, ay), (bx, by) in zip(corners, corners[1:] + corners[:1]):          # base and top loops
        m.cyl((ax, ay, zb), (bx, by, zb), r, segs=8, mat=IRON)
        m.cyl((ax, ay, zt), (bx, by, zt), r, segs=8, mat=IRON)
    for x, y in corners:                                                        # posts, rounded knuckles, feet
        m.cyl((x, y, zb), (x, y, zt), r, segs=8, mat=IRON)
        m.cyl((x, y, zt - 0.004), (x, y, zt + 0.012), r * 1.25, segs=8, mat=IRON)
        m.cyl((x, y, 0), (x, y, zb - r), 0.022, 0.018, segs=10, mat=BLACK)
    for y in (-0.1, 0.1):                                                       # carry bars over the tank
        m.cyl((x0, y, zt), (x0 + 0.04, y, GH - 0.01), r, segs=8, mat=IRON)
        m.cyl((x0 + 0.04, y, GH - 0.01), (x1 - 0.04, y, GH - 0.01), r, segs=8, mat=IRON)
        m.cyl((x1 - 0.04, y, GH - 0.01), (x1, y, zt), r, segs=8, mat=IRON)
    m.cyl((x0 + 0.02, -0.08, zb), (x0 + 0.02, 0.08, zb), r, segs=8, mat=IRON)  # cross members under the engine
    m.cyl((x1 - 0.02, -0.08, zb), (x1 - 0.02, 0.08, zb), r, segs=8, mat=IRON)
    m.box((-0.22, -0.1, zb + r), (0.22, 0.1, zb + r + 0.008), IRON)            # base plate

    # fuel tank, rounded by stepping its top
    m.box((-0.2, -0.12, 0.27), (0.2, 0.12, 0.38), PAINT)
    m.box((-0.19, -0.11, 0.38), (0.19, 0.11, 0.395), PAINT)
    m.box((-0.17, -0.09, 0.395), (0.17, 0.09, 0.402), PAINT)
    m.cyl((0.1, 0.02, 0.402), (0.1, 0.02, 0.418), 0.034, segs=14, mat=BLACK)   # filler cap with grip ribs
    for k in range(8):
        a = k * math.pi / 4
        m.box((0.1 + math.cos(a) * 0.034 - 0.003, 0.02 + math.sin(a) * 0.034 - 0.003, 0.402),
              (0.1 + math.cos(a) * 0.034 + 0.003, 0.02 + math.sin(a) * 0.034 + 0.003, 0.416), BLACK)
    m.cyl((-0.1, 0.03, 0.402), (-0.1, 0.03, 0.406), 0.026, segs=14, mat=IRON)  # fuel gauge
    m.cyl((-0.1, 0.03, 0.406), (-0.1, 0.03, 0.407), 0.02, segs=14, mat=PAPER)
    m.box((-0.101, 0.03, 0.407), (-0.099, 0.046, 0.408), BLACK)

    # engine (west end): crankcase, finned cylinder, head, spark plug, air filter, recoil starter
    m.box((-0.21, -0.1, 0.055), (-0.03, 0.1, 0.15), GREY)
    m.cyl((-0.12, 0.03, 0.15), (-0.12, 0.03, 0.25), 0.045, segs=12, mat=IRON)
    for i in range(6):
        z = 0.158 + i * 0.016
        m.cyl((-0.12, 0.03, z), (-0.12, 0.03, z + 0.006), 0.074, segs=14, mat=IRON)
    m.box((-0.18, -0.03, 0.25), (-0.06, 0.09, 0.268), GREY)
    m.cyl((-0.12, 0.09, 0.235), (-0.12, 0.125, 0.235), 0.007, segs=6, mat=PAPER)
    m.cyl((-0.12, 0.125, 0.235), (-0.12, 0.135, 0.235), 0.009, segs=6, mat=BLACK)
    m.box((-0.215, -0.06, 0.17), (-0.165, 0.06, 0.25), BLACK)                   # air filter box
    m.cyl((-0.12, -0.1, 0.15), (-0.12, -0.125, 0.15), 0.072, 0.068, segs=16, mat=PAINT)   # recoil housing
    m.cyl((-0.12, -0.125, 0.15), (-0.12, -0.13, 0.15), 0.03, segs=12, mat=BLACK)
    for a in range(3):                                                          # housing bolts
        ang = a * 2 * math.pi / 3 + 0.4
        p = vec(-0.12 + math.cos(ang) * 0.055, -0.126, 0.15 + math.sin(ang) * 0.055)
        m.cyl(p, p - vec(0, 0.005, 0), 0.006, segs=6, mat=IRON)

    # alternator (east end) and control panel
    m.cyl((-0.01, 0.03, 0.15), (0.2, 0.03, 0.15), 0.09, segs=18, mat=GREY)
    m.cyl((0.2, 0.03, 0.15), (0.215, 0.03, 0.15), 0.09, 0.075, segs=18, mat=PAINT)
    for k in range(5):                                                          # cooling slots in the end cap
        z = 0.11 + k * 0.02
        m.box((0.214, -0.02, z), (0.218, 0.08, z + 0.008), BLACK)
    m.box((0.02, -0.125, 0.05), (0.225, -0.115, 0.255), GREY)                  # panel
    for x in (0.03, 0.215):                                                     # panel brackets back to the frame
        m.box((x - 0.004, -0.115, 0.05), (x + 0.004, -0.06, 0.07), IRON)
    for x in (0.14, 0.195):                                                     # two outlets
        m.box((x - 0.022, -0.128, 0.07), (x + 0.022, -0.125, 0.13), BLACK)
        for dz in (0.085, 0.112):
            m.box((x - 0.008, -0.129, dz), (x - 0.004, -0.128, dz + 0.01), IRON)
            m.box((x + 0.004, -0.129, dz), (x + 0.008, -0.128, dz + 0.01), IRON)
    m.box((0.035, -0.128, 0.19), (0.095, -0.125, 0.235), BLACK)                # hour meter
    m.box((0.045, -0.129, 0.205), (0.085, -0.128, 0.222), PAPER)
    m.box((0.12, -0.13, 0.19), (0.15, -0.125, 0.23), BLACK)                    # toggle switch
    m.cyl((0.135, -0.13, 0.21), (0.135, -0.155, 0.225), 0.005, segs=6, mat=IRON)
    m.cyl((0.19, -0.125, 0.21), (0.19, -0.13, 0.21), 0.013, segs=10, mat=IRON)  # pilot lamp bezel
    m.cyl((0.19, -0.13, 0.21), (0.19, -0.137, 0.21), 0.009, segs=10, mat=GLOW)
    m.box((0.035, -0.127, 0.15), (0.1, -0.125, 0.175), PAINT)                  # name plate

    # exhaust and muffler behind the tank, with a heat shield
    m.tube_path([(-0.12, 0.075, 0.24), (-0.07, 0.12, 0.235), (0.0, 0.12, 0.22)], 0.012, segs=8, mat=IRON)
    m.cyl((0.0, 0.12, 0.22), (0.18, 0.12, 0.22), 0.038, segs=14, mat=IRON)
    m.cyl((0.18, 0.12, 0.22), (0.23, 0.12, 0.22), 0.012, segs=8, mat=BLACK)
    m.box((-0.005, 0.158, 0.17), (0.185, 0.163, 0.265), GREY)
    for k in range(6):
        x = 0.01 + k * 0.03
        m.box((x, 0.163, 0.2), (x + 0.012, 0.164, 0.235), BLACK)
    m.origin = vec(0, 0, 0)
    return m


def pull_handle():
    m = MB("PullHandle")
    m.cyl((-0.045, 0, 0), (0.045, 0, 0), 0.012, segs=10, mat=BLACK)
    m.cyl((0, 0.0, 0), (0, 0.025, 0), 0.008, segs=8, mat=BLACK)
    for sx in (-1, 1):
        m.cyl((sx * 0.045, 0, 0), (sx * 0.05, 0, 0), 0.013, 0.01, segs=10, mat=BLACK)
    m.origin = vec(0, 0, 0)
    return m


def _ice_patch(m, centre, u, v, n, su, sv, thick, lift=0.002, nu=14, nv=10, lump=0.5):
    """A lumpy ice crust over a rectangle with a ragged outline: thickest over a few random lumps, thinning to
    nothing at an irregular edge. Quads that end up with no ice at all are left out."""
    c, u, v, n = vec(centre), vec(u).normalized(), vec(v).normalized(), vec(n).normalized()
    rng = m._rng
    bumps = [(rng.uniform(-0.4, 0.4), rng.uniform(-0.4, 0.4), rng.uniform(0.12, 0.3), rng.uniform(0.5, 1.0))
             for _ in range(6)]
    waves = [(rng.uniform(0, 6.3), rng.uniform(0, 6.3), rng.uniform(2.5, 5.5)) for _ in range(3)]
    cover, pts = [], []
    for j in range(nv + 1):
        crow, prow = [], []
        for i in range(nu + 1):
            s, t = i / nu - 0.5, j / nv - 0.5
            edge = max(0.0, 1.0 - (2 * abs(s)) ** 4) * max(0.0, 1.0 - (2 * abs(t)) ** 4)
            b = sum(w * math.exp(-((s - bx) ** 2 + (t - by) ** 2) / (2 * rr * rr)) for bx, by, rr, w in bumps)
            wob = sum(math.sin(f * s * 6.3 + p) * math.cos(f * t * 6.3 + q) for p, q, f in waves) / 3
            k = edge * (0.55 + 0.6 * min(1.3, b)) + 0.25 * wob - 0.32
            crow.append(k)
            h = thick * max(0.0, min(1.0, k * 2.2)) ** 0.6 * ((1 - lump) + lump * min(1.5, b + 0.3))
            jitter = (u * rng.uniform(-0.006, 0.006) + v * rng.uniform(-0.006, 0.006))
            prow.append(c + u * (s * su) + v * (t * sv) + n * (lift + h) + jitter * (1 if k > 0 else 0))
        cover.append(crow)
        pts.append(prow)
    for j in range(nv):
        for i in range(nu):
            if max(cover[j][i], cover[j][i + 1], cover[j + 1][i + 1], cover[j + 1][i]) <= 0:
                continue
            quad = [pts[j][i], pts[j][i + 1], pts[j + 1][i + 1], pts[j + 1][i]]
            m.poly(quad, [((p - c).dot(u) * 3, (p - c).dot(v) * 3) for p in quad], ICE, smooth=True)


def _icicles(m, p0, p1, count, length, r=0.007):
    p0, p1 = vec(p0), vec(p1)
    rng = m._rng
    for k in range(count):
        p = p0.lerp(p1, (k + rng.uniform(0.2, 0.8)) / count)
        L = length * rng.uniform(0.45, 1.0)
        m.cyl(p, p - vec(0, 0, L), r * rng.uniform(0.8, 1.3), 0.0005, segs=6, mat=ICE, caps=(False, False))


def ice_chunks():
    X, Y, Z = (1, 0, 0), (0, 1, 0), (0, 0, 1)
    specs = [
        # 0: thin glaze over the tank
        lambda m: _ice_patch(m, (0, 0, 0.402), X, Y, Z, 0.4, 0.22, 0.008, lump=0.3),
        # 1: rime along the top rails and carry bars
        lambda m: (_ice_patch(m, (0, -0.14, 0.396), X, Y, Z, 0.5, 0.05, 0.018, nv=2),
                   _ice_patch(m, (0, 0.14, 0.396), X, Y, Z, 0.5, 0.05, 0.018, nv=2),
                   _icicles(m, (-0.22, -0.152, 0.38), (0.22, -0.152, 0.38), 5, 0.04)),
        # 2: crust over the engine end
        lambda m: _ice_patch(m, (-0.252, 0, 0.21), (0, -1, 0), Z, (-1, 0, 0), 0.28, 0.34, 0.028),
        # 3: crust over the alternator end
        lambda m: _ice_patch(m, (0.252, 0, 0.21), Y, Z, X, 0.28, 0.34, 0.028),
        # 4: drift along the front, low
        lambda m: _ice_patch(m, (0, -0.152, 0.1), X, Z, (0, -1, 0), 0.48, 0.17, 0.024),
        # 5: lumps on the tank and long icicles off the front rail
        lambda m: (_ice_patch(m, (0.02, 0, 0.41), X, Y, Z, 0.34, 0.2, 0.035, lump=0.8),
                   _icicles(m, (-0.23, -0.156, 0.385), (0.23, -0.156, 0.385), 7, 0.1, r=0.009)),
        # 6: back and muffler
        lambda m: (_ice_patch(m, (0, 0.168, 0.22), (-1, 0, 0), Z, Y, 0.48, 0.36, 0.03),
                   _icicles(m, (-0.2, 0.156, 0.385), (0.2, 0.156, 0.385), 4, 0.07)),
        # 7: thick crust over the front panel and starter, and a heap on top
        lambda m: (_ice_patch(m, (0, -0.158, 0.24), X, Z, (0, -1, 0), 0.5, 0.24, 0.045, lump=0.7),
                   _ice_patch(m, (-0.04, 0, 0.42), X, Y, Z, 0.26, 0.16, 0.05, lump=0.9)),
    ]
    out = []
    for i, build in enumerate(specs):
        m = MB(f"IceChunk_{i}")
        m._rng = np.random.default_rng(zlib.crc32(m.name.encode()))     # same ice on every export
        build(m)
        lo = vec(min(v.x for v in m.verts), min(v.y for v in m.verts), min(v.z for v in m.verts))
        hi = vec(max(v.x for v in m.verts), max(v.y for v in m.verts), max(v.z for v in m.verts))
        m.origin = (lo + hi) / 2
        out.append(m)
    return out


def mallet():
    m = MB("Mallet")
    m.cyl((0, 0, -0.08), (0, 0, 0.27), 0.0135, 0.012, segs=10, mat=WOOD)       # hickory handle, grip at 0
    m.cyl((0, 0, -0.088), (0, 0, -0.08), 0.0125, 0.0135, segs=10, mat=WOOD)
    m.cyl((0, 0, 0.255), (0, 0, 0.285), 0.02, segs=10, mat=IRON)               # ferrule
    m.cyl((-0.075, 0, 0.3), (0.075, 0, 0.3), 0.042, segs=16, mat=BLACK)        # rubber head
    for sx in (-1, 1):
        m.cyl((sx * 0.075, 0, 0.3), (sx * 0.08, 0, 0.3), 0.042, 0.037, segs=16, mat=BLACK)
    m.cyl((0, 0, -0.095), (0, 0, -0.088), 0.006, segs=6, mat=IRON)            # hang loop eye
    m.origin = vec(0, 0, 0)
    return m


def mallet_hook():
    m = MB("MalletHook")
    m.box((-0.06, 0, -0.04), (0.06, -0.012, 0.04), WOOD)                        # backing board
    for x in (-0.024, 0.024):                                                   # two pegs, tips turned up
        m.cyl((x, -0.012, 0.0), (x, -0.06, 0.0), 0.007, segs=8, mat=IRON)
        m.cyl((x, -0.06, 0.0), (x, -0.066, 0.012), 0.007, segs=8, mat=IRON)
    for x in (-0.045, 0.045):
        m.cyl((x, -0.012, 0.025), (x, -0.015, 0.025), 0.005, segs=6, mat=BRASS)
    m.origin = vec(0, 0, 0)
    return m


def work_lamp():
    m = MB("WorkLamp")
    m.cyl((0, 0, 0), (0, 0, 0.018), 0.075, 0.07, segs=18, mat=IRON)
    m.cyl((0, 0, 0.018), (0, 0, 0.06), 0.012, segs=8, mat=IRON)
    m.cyl((0, 0, 0.06), (0, 0, 0.095), 0.022, segs=12, mat=BLACK)
    m.cyl((0, 0, 0.095), (0, 0, 0.115), 0.016, 0.03, segs=12, mat=GLOW)       # bulb
    m.cyl((0, 0, 0.115), (0, 0, 0.16), 0.03, 0.026, segs=12, mat=GLOW)
    m.cyl((0, 0, 0.16), (0, 0, 0.175), 0.026, 0.008, segs=12, mat=GLOW)
    for z in (0.09, 0.2):                                                       # cage rings and ribs
        ring = [(0.055 * math.cos(a * math.pi / 8), 0.055 * math.sin(a * math.pi / 8), z) for a in range(17)]
        m.tube_path(ring, 0.003, segs=4, mat=IRON)
    for k in range(6):
        a = k * math.pi / 3
        x, y = 0.055 * math.cos(a), 0.055 * math.sin(a)
        m.cyl((x, y, 0.09), (x, y, 0.2), 0.003, segs=4, mat=IRON)
        m.cyl((x, y, 0.2), (x * 0.3, y * 0.3, 0.215), 0.003, segs=4, mat=IRON)
    m.cyl((0, 0, 0.212), (0, 0, 0.222), 0.02, segs=10, mat=IRON)
    arc = [(0.06 * math.cos(math.pi * t / 8), 0, 0.222 + 0.05 * math.sin(math.pi * t / 8)) for t in range(9)]
    m.tube_path(arc, 0.005, segs=6, mat=BLACK)
    m.tube_path([(0.07, 0, 0.01), (0.12, 0.02, 0.004), (0.2, 0.06, 0.004)], 0.004, segs=5, mat=BLACK)   # cord tail
    m.origin = vec(0, 0, 0)
    return m


def ceiling_light():
    m = MB("CeilingLight")
    m.cyl((0, 0, -0.025), (0, 0, 0), 0.05, 0.045, segs=14, mat=IRON)
    m.cyl((0, 0, -0.4), (0, 0, -0.025), 0.004, segs=6, mat=BLACK)
    m.cyl((0, 0, -0.44), (0, 0, -0.4), 0.02, segs=10, mat=BLACK)
    m.cyl((0, 0, -0.415), (0, 0, -0.53), 0.03, 0.17, segs=20, mat=GREY, caps=(False, False))   # shade, outside
    m.cyl((0, 0, -0.529), (0, 0, -0.414), 0.168, 0.028, segs=20, mat=PAPER, caps=(False, False))  # inside, white
    m.cyl((0, 0, -0.44), (0, 0, -0.46), 0.014, 0.028, segs=12, mat=GLOW)
    m.cyl((0, 0, -0.46), (0, 0, -0.5), 0.028, 0.024, segs=12, mat=GLOW)
    m.cyl((0, 0, -0.5), (0, 0, -0.512), 0.024, 0.006, segs=12, mat=GLOW)
    m.origin = vec(0, 0, 0)
    return m


def floodlight():
    m = MB("Floodlight")
    m.box((-0.045, -0.045, 0), (0.045, 0.045, 0.008), IRON)                     # base plate, bolted to the rail cap
    for x, y in ((-0.032, -0.032), (0.032, -0.032), (0.032, 0.032), (-0.032, 0.032)):
        m.cyl((x, y, 0.008), (x, y, 0.014), 0.006, segs=6, mat=BLACK)
    m.cyl((0, 0, 0.008), (0, 0, 0.05), 0.012, segs=8, mat=IRON)                # post and yoke
    m.box((-0.1, -0.012, 0.05), (0.1, 0.012, 0.062), IRON)
    for sx in (-1, 1):
        m.box((sx * 0.1 - 0.006, -0.012, 0.05), (sx * 0.1 + 0.006, 0.012, 0.16), IRON)
    m.box((-0.085, -0.06, 0.085), (0.085, 0.05, 0.2), GREY)                    # housing, lens facing -Y
    m.box((-0.075, -0.064, 0.095), (0.075, -0.06, 0.19), GLOW)
    m.box((-0.09, -0.07, 0.08), (0.09, -0.064, 0.205), IRON, faces={"-y", "+z", "-z", "+x", "-x"})
    m.box((-0.07, -0.072, 0.09), (0.07, -0.066, 0.195), GLOW)
    for k in range(6):                                                          # cooling fins on the back
        x = -0.07 + k * 0.028
        m.box((x, 0.05, 0.09), (x + 0.008, 0.07, 0.195), IRON)
    for sx in (-1, 1):
        m.cyl((sx * 0.094, 0, 0.14), (sx * 0.1, 0, 0.14), 0.012, segs=8, mat=BLACK)
    m.origin = vec(0, 0, 0)
    return m


def gen_matrix():
    return Matrix.Translation((GEN_POS[0], GEN_POS[1], 0)) @ Matrix.Rotation(math.radians(GEN_YAW), 4, "Z")


def power_cable():
    """From the outlet, down to the deck, across to the cab corner and into the south wall."""
    M = gen_matrix()
    out = M @ vec(OUTLET)
    front = (M.to_3x3() @ vec(0, -1, 0)).normalized()
    a = out + front * 0.03
    b = vec(a.x, a.y, 0.012) + front * 0.04
    wall_x = CAB - 0.25
    c = vec(wall_x, -CAB - 0.035, 0.012)
    pts = [out, a, a + vec(0, 0, -0.03), b, b.lerp(c, 0.5) + vec(0, 0, 0.002), c,
           vec(wall_x, -CAB - 0.035, 0.2), vec(wall_x, -CAB - 0.035, 0.26), vec(wall_x, -CAB + 0.02, 0.26)]
    m = MB("PowerCable")
    m.tube_path(pts, 0.0065, segs=6, mat=BLACK)
    m.cyl(vec(wall_x, -CAB - 0.002, 0.26), vec(wall_x, -CAB - 0.012, 0.26), 0.022, segs=10, mat=IRON)  # grommet
    inv = M.inverted()
    m.verts = [inv @ v for v in m.verts]                                        # store relative to the body pivot
    m.origin = vec(0, 0, 0)
    return m


def main(reset=True, out=OUT):
    if reset:
        reset_scene()
    else:
        old = bpy.data.scenes.get(SCENE)
        if old:
            for ob in list(old.collection.all_objects):
                bpy.data.objects.remove(ob, do_unlink=True)
            scene = old
        else:
            scene = bpy.data.scenes.new(SCENE)
        bpy.context.window.scene = scene
    register_material(IRON, "Iron", 1.0, color=(1, 1, 1, 1), rough=0.6)
    register_material(PAINT, color=(0.5, 0.075, 0.05, 1), rough=0.4)
    register_material(GREY, "PaintedMetal", 1.0, color=(1, 1, 1, 1), rough=0.5)
    register_material(WOOD, "WoodFurniture", 1.0, color=(1, 1, 1, 1), rough=0.6)
    register_material(BRASS, "Brass", 1.0, color=(1, 1, 1, 1), rough=0.4)
    register_material(BLACK, color=(0.03, 0.03, 0.03, 1), rough=0.75)
    register_material(PAPER, color=(0.85, 0.83, 0.76, 1), rough=0.8)
    register_material(GLOW, color=(1, 0.86, 0.6, 1), emission=(1.0, 0.8, 0.5, 8.0), rough=0.3)
    register_material(ICE, color=(0.72, 0.84, 0.95, 0.72), alpha=True, rough=0.08)

    builders = [body(), pull_handle(), *ice_chunks(), mallet(), mallet_hook(), work_lamp(), ceiling_light(),
                floodlight(), power_cable()]
    objects = [b.build() for b in builders]
    stats = {b.name: b.tri_count() for b in builders}
    os.makedirs(os.path.dirname(out), exist_ok=True)
    export_fbx(out, objects)
    return stats, objects


if __name__ == "__main__":
    print(main()[0])
