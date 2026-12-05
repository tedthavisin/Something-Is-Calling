"""Wood stove split into parts, replacing the Escape Room's single `WoodStove` prop mesh, plus a loose log.

Exports Assets/Game/Models/StoveParts.fbx with four objects, each with its own pivot:
  StoveBody    the stove and flue with an open firebox (pivot: floor centre, as the old prop, so Prop_WoodStove keeps
               its transform)
  StoveDoor    pivot on the hinge line (DOOR_HINGE, relative to the body pivot)
  StoveEmbers  embers and flames inside the firebox (pivot: the body pivot); its glow follows the fire level in Unity
  Log          one split log like those in the firewood pile, pivot at its centre, lying along X

Background:  blender --background --python SourceArt/build_stove.py
Inside a running Blender: call main(reset=False); it builds into its own "StoveParts" scene.
"""
import math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.dont_write_bytecode = True
import bpy
from mathutils import Matrix
from bgeo import MB, vec, register_material, reset_scene, export_fbx

ROOT = os.path.dirname(HERE)
OUT = os.path.join(ROOT, "Assets", "Game", "Models", "StoveParts.fbx")
SCENE = "StoveParts"

# Placement, from the Escape Room's build_tower.py (STOVE, FLOOR_Z, CEIL_Z).
FLOOR_Z, CEIL_Z = 30.5, 33.25
STOVE_POS = (3.03, 3.03, FLOOR_Z)

I = "M_Iron"
SOOT = "M_PlasticBlack"
GLOW = "M_StoveGlow"

# Firebox: the body box spans x +-0.24, y -0.42..0.22, z 0.16..0.58 (the front faces -Y).
WALL = 0.012
OPEN_X, OPEN_Z0, OPEN_Z1 = 0.15, 0.27, 0.48       # front opening
DOOR_X, DOOR_Z0, DOOR_Z1 = 0.17, 0.25, 0.50       # door leaf, covers the opening
FRONT = -0.42
DOOR_HINGE = (-DOOR_X, FRONT - 0.0125, (DOOR_Z0 + DOOR_Z1) / 2)
# Inside of the firebox, for the trigger volume in Unity (min and max corner, relative to the body pivot).
FIREBOX = ((-0.24 + WALL, FRONT + WALL, 0.16 + WALL), (0.24 - WALL, 0.22 - WALL, 0.58 - WALL))


def body():
    m = MB("StoveBody")
    m.box((-0.45, -0.85, 0), (0.45, 0.45, 0.008), I)                 # floor plate
    for x, y in ((-0.2, -0.37), (0.2, -0.37), (-0.2, 0.17), (0.2, 0.17)):
        m.cyl((x, y, 0.008), (x, y, 0.17), 0.03, 0.022, segs=8, mat=I)
    x0, x1, y0, y1, z0, z1 = -0.24, 0.24, FRONT, 0.22, 0.16, 0.58
    # outer shell as five walls, sooty inside
    m.box((x0, y1 - WALL, z0), (x1, y1, z1), I)                         # back
    m.box((x0, y0, z0), (x0 + WALL, y1, z1), I, grain="y")               # sides
    m.box((x1 - WALL, y0, z0), (x1, y1, z1), I, grain="y")
    m.box((x0, y0, z0), (x1, y1, z0 + WALL), I, grain="y")               # bottom
    m.box((x0, y0, z1 - WALL), (x1, y1, z1), I, grain="y")               # top
    # front wall round the opening
    m.box((x0, y0, z0), (x1, y0 + WALL, OPEN_Z0), I)
    m.box((x0, y0, OPEN_Z1), (x1, y0 + WALL, z1), I)
    m.box((x0, y0, OPEN_Z0), (-OPEN_X, y0 + WALL, OPEN_Z1), I)
    m.box((OPEN_X, y0, OPEN_Z0), (x1, y0 + WALL, OPEN_Z1), I)
    # soot lining, a hair inside the walls so the inside reads dark
    e = WALL + 0.001
    m.box((x0 + e, y1 - e - 0.002, z0 + e), (x1 - e, y1 - e, z1 - e), SOOT)
    m.box((x0 + e, y0 + e, z0 + e), (x0 + e + 0.002, y1 - e, z1 - e), SOOT, grain="y")
    m.box((x1 - e - 0.002, y0 + e, z0 + e), (x1 - e, y1 - e, z1 - e), SOOT, grain="y")
    m.box((x0 + e, y0 + e, z0 + e), (x1 - e, y1 - e, z0 + e + 0.002), SOOT, grain="y")
    m.box((x0 + e, y0 + e, z1 - e - 0.002), (x1 - e, y1 - e, z1 - e), SOOT, grain="y")
    # grate bars the fire sits on
    for i in range(6):
        x = -0.17 + i * 0.068
        m.box((x - 0.008, y0 + 0.04, z0 + 0.04), (x + 0.008, y1 - 0.04, z0 + 0.055), I, grain="y")
    # lid, ash lip, cooking plate, flue and damper (as before)
    m.box((-0.26, -0.44, 0.58), (0.26, 0.24, 0.6), I)
    m.box((-0.25, -0.47, 0.16), (0.25, -0.42, 0.2), I)
    m.cyl((0, -0.24, 0.6), (0, -0.24, 0.607), 0.09, segs=16, mat=I)
    m.box((-0.008, -0.33, 0.607), (0.008, -0.3, 0.612), I)
    m.cyl((0, 0, 0.6), (0, 0, 0.66), 0.082, segs=14, mat=I)
    m.cyl((0, 0, 0.66), (0, 0, CEIL_Z - FLOOR_Z), 0.075, segs=14, mat=I, caps=(False, False))
    for z in (1.05, 1.6):
        m.cyl((0, 0, z), (0, 0, z + 0.02), 0.079, segs=14, mat=I)
    m.cyl((-0.11, 0, 1.0), (0.11, 0, 1.0), 0.006, segs=5, mat=I)
    m.cyl((0.11, 0, 0.985), (0.11, 0, 1.015), 0.02, segs=8, mat=SOOT)
    # hinge knuckles stay on the body
    for z in (0.29, 0.46):
        m.cyl((-0.175, -0.43, z - 0.02), (-0.175, -0.43, z + 0.02), 0.01, segs=6, mat=I)
    m.origin = vec(0, 0, 0)
    return m


def door():
    m = MB("StoveDoor")
    y0, y1 = FRONT - 0.025, FRONT
    # frame round a small mica window
    wx, wz0, wz1 = 0.07, 0.40, 0.46
    m.box((-DOOR_X, y0, DOOR_Z0), (DOOR_X, y1, wz0), I)
    m.box((-DOOR_X, y0, wz1), (DOOR_X, y1, DOOR_Z1), I)
    m.box((-DOOR_X, y0, wz0), (-wx, y1, wz1), I)
    m.box((wx, y0, wz0), (DOOR_X, y1, wz1), I)
    m.box((-wx, y0 + 0.01, wz0), (wx, y0 + 0.014, wz1), GLOW)
    for x in (-0.035, 0.0, 0.035):                                       # bars over the window
        m.box((x - 0.003, y0 - 0.002, wz0), (x + 0.003, y0, wz1), I)
    # handle and draft vent
    m.cyl((0.12, y0, 0.33), (0.12, y0 - 0.055, 0.33), 0.008, segs=6, mat=I)
    m.cyl((0.12, y0 - 0.055, 0.33), (0.06, y0 - 0.055, 0.33), 0.008, segs=6, mat=I)
    m.cyl((0.06, y0 - 0.055, 0.33), (0.03, y0 - 0.055, 0.33), 0.011, segs=8, mat=SOOT)
    m.cyl((-0.06, y0, 0.3), (-0.06, y0 - 0.01, 0.3), 0.035, segs=12, mat=I)
    for a in range(4):
        ang = a * math.pi / 4
        d = vec(math.cos(ang), 0, math.sin(ang)) * 0.028
        m.beam(vec(-0.06, y0 - 0.011, 0.3) - d, vec(-0.06, y0 - 0.011, 0.3) + d, 0.004, 0.002, SOOT, up=(0, -1, 0))
    m.origin = vec(DOOR_HINGE)
    return m


def embers():
    m = MB("StoveEmbers")
    zb = 0.16 + 0.055
    # charred logs lying on the grate
    for i, (x, y, r, a) in enumerate(((-0.06, -0.12, 0.035, 0.3), (0.07, -0.05, 0.032, -0.4), (0.0, 0.06, 0.03, 0.1))):
        d = vec(math.cos(a), math.sin(a), 0) * 0.13
        c = vec(x, y, zb + r)
        m.cyl(c - d, c + d, r, segs=7, mat=SOOT, cap_mat=GLOW, ang0=i)
    # glowing bed and flame tongues
    for i in range(14):
        x = -0.16 + (i * 0.71 % 1) * 0.32
        y = -0.3 + (i * 0.37 % 1) * 0.42
        m.cyl((x, y, zb), (x, y, zb + 0.018), 0.025 + 0.01 * (i % 3), segs=6, mat=GLOW)
    for i, (x, y, h) in enumerate(((-0.08, -0.1, 0.13), (0.0, -0.02, 0.17), (0.08, -0.08, 0.12), (-0.02, 0.08, 0.1),
                                   (0.1, 0.05, 0.09))):
        m.cyl((x, y, zb + 0.03), (x + 0.01, y, zb + 0.03 + h), 0.03, 0.002, segs=6, mat=GLOW, caps=(True, False))
    m.origin = vec(0, 0, 0)
    return m


def log():
    m = MB("Log")
    L, r = 0.42, 0.06
    m.cyl((-L / 2, 0, 0), (L / 2, 0, 0), r, segs=9, mat="M_Bark", cap_mat="M_Timber", ang0=0.7)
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
    for name, tex in ((I, "Iron"), ("M_Bark", "Bark"), ("M_Timber", "Timber")):
        register_material(name, tex, 1.0, color=(1, 1, 1, 1), rough=0.6)
    register_material(SOOT, color=(0.035, 0.035, 0.035, 1), rough=0.8)
    register_material(GLOW, color=(1, 0.45, 0.12, 1), emission=(1.0, 0.38, 0.08, 6.0), rough=0.4)

    builders = [body(), door(), embers(), log()]
    objects = [b.build() for b in builders]
    stats = {b.name: b.tri_count() for b in builders}
    os.makedirs(os.path.dirname(out), exist_ok=True)
    export_fbx(out, objects)
    return stats, objects


if __name__ == "__main__":
    print(main()[0])
