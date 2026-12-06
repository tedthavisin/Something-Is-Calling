"""Ham-radio transceiver and its palm microphone, replacing the Escape Room's single `Radio` prop mesh.

Exports Assets/Game/Models/RadioParts.fbx with two objects:
  RadioBase     the transceiver with an empty mic clip (same placement as the old prop, so Prop_Radio keeps its transform)
  RadioHandset  the microphone (the part the player lifts), pivot at its centre, built unrotated at the origin

Background:  blender --background --python SourceArt/build_radio.py
Inside a running Blender: call main(reset=False); it builds into its own "RadioParts" scene.
"""
import math, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.dont_write_bytecode = True
import bpy
from mathutils import Matrix
from bgeo import MB, vec, register_material, reset_scene, export_fbx

ROOT = os.path.dirname(HERE)
OUT = os.path.join(ROOT, "Assets", "Game", "Models", "RadioParts.fbx")
SCENE = "RadioParts"

# Prop placement, copied from the original build_props.py so the base lands where the old radio mesh was.
FLOOR_Z, DESK_Z, DESK_POS = 30.5, 0.76, (3.18, -0.20)
BASE_POS = (DESK_POS[0] + 0.075, DESK_POS[1] + 0.33, FLOOR_Z + DESK_Z)
BASE_ROT = -4.0
# Microphone grip centre relative to the base origin when it hangs on the side clip.
CRADLE = (-0.045, -0.208, 0.11)
# Where the mic cord leaves the front panel, relative to the base origin.
CORD_JACK = (-0.134, -0.052, 0.04)

BLK = "M_PlasticBlack"
CREAM = "M_TrimCream"
FRONT = -0.126      # face of the front panel


def knob(m, y, z, r, depth, cap="M_Iron"):
    """Skirted knob on the front panel with a pointer line."""
    m.cyl((FRONT, y, z), (FRONT - 0.004, y, z), r * 1.25, segs=16, mat=BLK)
    m.cyl((FRONT - 0.004, y, z), (FRONT - depth, y, z), r, r * 0.9, segs=16, mat=BLK)
    m.cyl((FRONT - depth, y, z), (FRONT - depth - 0.002, y, z), r * 0.6, segs=16, mat=cap)
    m.box((FRONT - depth - 0.003, y - 0.0012, z + r * 0.15), (FRONT - depth - 0.002, y + 0.0012, z + r * 0.88), CREAM)


def window(m, y0, y1, z0, z1):
    """Lit window in a black bezel."""
    m.box((FRONT - 0.004, y0 - 0.006, z0 - 0.006), (FRONT, y1 + 0.006, z1 + 0.006), BLK, grain="y")
    m.box((FRONT - 0.005, y0, z0), (FRONT - 0.004, y1, z1), "M_DialGlow", grain="y")


def radio_base():
    """Valve-era ham transceiver. Seen from the front: speaker left (+Y), tuning dial centre, signal meter right."""
    m = MB("RadioBase")
    for x in (-0.095, 0.095):
        for y in (-0.15, 0.15):
            m.cyl((x, y, 0), (x, y, 0.012), 0.014, segs=8, mat=BLK)
    m.box((-0.12, -0.18, 0.012), (0.12, 0.18, 0.18), "M_PaintedMetal", grain="y")
    m.box((FRONT, -0.172, 0.018), (-0.12, 0.172, 0.174), CREAM, grain="y")
    # rack handles at both ends of the panel
    for y in (-0.164, 0.164):
        for z in (0.045, 0.147):
            m.cyl((FRONT, y, z), (FRONT - 0.024, y, z), 0.0045, segs=8, mat="M_Iron")
        m.cyl((FRONT - 0.024, y, 0.0405), (FRONT - 0.024, y, 0.1515), 0.0055, segs=8, mat="M_Iron")
    # speaker grille
    m.box((FRONT - 0.002, 0.075, 0.075), (FRONT, 0.15, 0.162), BLK, grain="y")
    for i in range(7):
        z = 0.082 + i * 0.0115
        m.box((FRONT - 0.006, 0.079, z), (FRONT - 0.002, 0.146, z + 0.005), "M_Iron", grain="y")
    # frequency window: scale ticks and a red pointer
    window(m, -0.048, 0.056, 0.118, 0.155)
    for i in range(17):
        y = -0.042 + i * 0.0058
        m.box((FRONT - 0.0058, y - 0.0006, 0.137), (FRONT - 0.005, y + 0.0006, 0.151 if i % 4 == 0 else 0.145), BLK)
    m.box((FRONT - 0.0058, -0.040, 0.128), (FRONT - 0.005, 0.048, 0.1292), BLK)
    m.box((FRONT - 0.0066, 0.011, 0.121), (FRONT - 0.0058, 0.0134, 0.153), "M_RedPaint")
    # signal meter: lit face, arc of ticks and a needle
    window(m, -0.146, -0.072, 0.108, 0.155)
    pivot = vec(FRONT - 0.0058, -0.109, 0.112)
    for i in range(9):
        a = math.radians(-48 + i * 12)
        d = vec(0, math.sin(a), math.cos(a))
        m.beam(pivot + d * 0.029, pivot + d * 0.035, 0.0012, 0.0008, "M_RedPaint" if i < 2 else BLK, up=(1, 0, 0))
    a = math.radians(24)
    m.beam(pivot, pivot + vec(0, math.sin(a), math.cos(a)) * 0.034, 0.0014, 0.001, BLK, up=(1, 0, 0))
    m.cyl(pivot + vec(0.001, 0, 0), pivot + vec(-0.0015, 0, 0), 0.005, segs=10, mat=BLK)
    # big tuning knob, then the small controls
    knob(m, 0.004, 0.067, 0.031, 0.024, cap="M_Brass")
    for y in (-0.095, -0.134):
        for z in (0.043, 0.079):
            knob(m, y, z, 0.0105, 0.017)
    knob(m, 0.062, 0.043, 0.0105, 0.017)
    # toggle switches and power lamp under the speaker
    for y, up in ((0.096, 1), (0.123, -1)):
        m.cyl((FRONT, y, 0.043), (FRONT - 0.004, y, 0.043), 0.007, segs=8, mat="M_Iron")
        m.cyl((FRONT - 0.004, y, 0.043), (FRONT - 0.019, y, 0.043 + 0.009 * up), 0.0028, 0.0038, segs=6, mat="M_Brass")
    m.cyl((FRONT, 0.145, 0.043), (FRONT - 0.007, 0.145, 0.043), 0.006, segs=10, mat="M_RedPaint")
    # microphone jack
    jx, jy, jz = CORD_JACK
    m.cyl((FRONT, jy, jz), (jx, jy, jz), 0.010, segs=12, mat="M_Iron")
    # vent slots on the lid, antenna and ground posts at the back
    for i in range(7):
        y = -0.09 + i * 0.03
        m.box((-0.07, y - 0.004, 0.18), (0.045, y + 0.004, 0.1812), BLK)
    m.cyl((0.092, 0.14, 0.18), (0.092, 0.14, 0.188), 0.016, segs=12, mat="M_Iron")
    m.cyl((0.092, 0.14, 0.188), (0.092, 0.14, 0.202), 0.0085, segs=10, mat="M_Brass")
    m.cyl((0.092, 0.095, 0.18), (0.092, 0.095, 0.196), 0.0045, segs=8, mat="M_Brass")
    # empty mic clip on the right-hand side
    cx, _, cz = CRADLE
    m.box((cx - 0.019, -0.184, cz - 0.022), (cx + 0.019, -0.18, cz + 0.03), "M_Iron")
    for sx in (-1, 1):
        x = cx + sx * 0.0115
        m.box((x - 0.0035, -0.19, cz - 0.012), (x + 0.0035, -0.184, cz + 0.022), "M_Iron")
    m.box((cx - 0.015, -0.19, cz - 0.018), (cx + 0.015, -0.184, cz - 0.012), "M_Iron")
    m.transform(Matrix.Translation(vec(BASE_POS)) @ Matrix.Rotation(math.radians(BASE_ROT), 4, "Z"))
    m.origin = vec(BASE_POS)
    return m


def handset():
    """Palm microphone, about 11 cm tall, pivot at its centre. Grille faces -Y, push-to-talk bar on -X."""
    m = MB("RadioHandset")
    outline = [(-0.018, -0.052), (0.018, -0.052), (0.027, -0.034), (0.033, 0.026), (0.024, 0.047),
               (0.010, 0.053), (-0.010, 0.053), (-0.024, 0.047), (-0.033, 0.026), (-0.027, -0.034)]
    # extruded front to back: local (x, y) of the outline become world (X, Z), depth runs along -Y
    frame = ((0, 0, 0), (1, 0, 0), (0, 0, 1), (0, -1, 0))
    m.extrude_poly(outline, -0.014, 0.014, BLK, frame=frame)
    m.extrude_poly([(x * 0.86, y * 0.9) for x, y in outline], 0.014, 0.019, BLK, frame=frame)
    # round speaker-style grille with slats
    m.cyl((0, -0.019, 0.012), (0, -0.0215, 0.012), 0.024, segs=18, mat="M_Iron")
    for i in range(-2, 3):
        z = 0.012 + i * 0.0075
        half = math.sqrt(0.022 ** 2 - (i * 0.0075) ** 2)
        m.box((-half, -0.023, z - 0.0016), (half, -0.0215, z + 0.0016), BLK)
    m.box((-0.013, -0.0205, -0.034), (0.013, -0.019, -0.022), "M_Brass")     # maker's plate
    # push-to-talk bar and the button that drops into the clip
    m.box((-0.038, -0.009, -0.018), (-0.029, 0.009, 0.024), "M_RedPaint", grain="z")
    m.cyl((0, 0.014, 0.012), (0, 0.021, 0.012), 0.005, segs=8, mat="M_Brass")
    m.cyl((0, 0.021, 0.012), (0, 0.024, 0.012), 0.008, segs=10, mat="M_Brass")
    # cord boot
    m.cyl((0, 0, -0.052), (0, 0, -0.072), 0.009, 0.0055, segs=8, mat=BLK)
    return m


def main(reset=True, out=OUT):
    if reset:
        reset_scene()
        scene = bpy.context.scene
    else:
        # leave whatever is open alone: work in our own scene, replacing only a previous run of this script
        old = bpy.data.scenes.get(SCENE)
        if old:
            for ob in list(old.collection.all_objects):
                bpy.data.objects.remove(ob, do_unlink=True)
            scene = old
        else:
            scene = bpy.data.scenes.new(SCENE)
        bpy.context.window.scene = scene
    for name, tex in (("M_PaintedMetal", "PaintedMetal"), ("M_Iron", "Iron"), (CREAM, "TrimCream"),
                      ("M_Brass", "Brass")):
        register_material(name, tex, 1.0, color=(1, 1, 1, 1), rough=0.55)
    register_material("M_RedPaint", color=(0.48, 0.07, 0.05, 1), rough=0.55)
    register_material(BLK, color=(0.035, 0.035, 0.035, 1), rough=0.45)
    register_material("M_DialGlow", color=(1, 0.62, 0.3, 1), emission=(1.0, 0.54, 0.2, 1.4), rough=0.2)

    builders = [radio_base(), handset()]
    objects = [b.build() for b in builders]
    stats = {b.name: b.tri_count() for b in builders}
    os.makedirs(os.path.dirname(out), exist_ok=True)
    export_fbx(out, objects)
    return stats, objects


if __name__ == "__main__":
    print(main()[0])
