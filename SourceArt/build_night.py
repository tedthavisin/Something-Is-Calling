"""The night's props: the trapdoor bolt, the radio's reply console, the daylight photo, the stubs of the missing
catwalk plank, the four things Ruth's reports put in the valley, and the Echo's signs.

Exports Assets/Game/Models/NightParts.fbx. Unity's (x, y, z) is Blender's (x, z, y): Blender -Y is Unity -Z. Each
object has its own pivot:
  TrapdoorBoltBase  floor plate, guides, solenoid box, lamp housing and conduit. Pivot: the bolt root (12 mm above the
                    floor, at the plate centre); the trapdoor is towards -X
  TrapdoorBoltPin   the sliding bolt with its knob, pivot at its centre, sliding along X (shot towards -X)
  TrapdoorBoltLamp  the power lamp: bezel and lens (M_BulbGlow), pivot at the bottom of the bezel
  ReplyConsole      the board behind the three reply keys, its timer track, and the post down to the radio's lid.
                    Pivot: the reply panel's origin; keys face -Y
  ReplyKey          one reply row's key (0.40 x 0.05 x 0.006), pivot at its centre, face towards -Y
  ReplyTimerBar     the countdown strip (0.36 long), pivot at its centre (Unity shrinks it about the middle)
  PhotoPrint        the valley photo: a 1 x 0.75 print (scaled to the board in Unity) with a thin paper border, a
                    curling corner and three push pins. Pivot at the centre, picture towards -Y. The picture's UVs run
                    0..1 over it for Generated/ValleyPhoto.png (material M_ValleyPhoto)
  PlankStub_A/_B    broken ends of the missing plank, still nailed down at the cab wall and the catwalk edge. Pivot:
                    the nailed end, at mid-thickness; the stub sticks out along +X
  Campfire, Flare, Smoke, Figure   what Ruth's reports put out in the valley, drawn unlit (M_Anomaly_*): a camp with
                    a tent, a road flare with red smoke, a smoke column, and a hiker. Pivot on the ground; each faces +Y
                    (Unity +Z, which the setup turns towards the tower)
  Echo_*            what the Echo puts out where its fakes send the player to look: Echo_Eyes (a dark crouched shape)
                    with Echo_EyesGlint (its eyes, separate so they can go out), Echo_Carcass, Echo_Effigy,
                    Echo_WaltsCamp, and Echo_FalseFire with Echo_FalseFireHead (pivot at its neck, FALSE_FIRE_NECK, so
                    it can turn). Pivots on the ground unless noted; each faces +Y

Background:  blender --background --python SourceArt/build_night.py
Inside a running Blender: call main(reset=False); it builds into its own "NightParts" scene.
"""
import math, os, random, sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.dont_write_bytecode = True
import bpy
from bgeo import MB, vec, register_material, reset_scene, export_fbx

ROOT = os.path.dirname(HERE)
OUT = os.path.join(ROOT, "Assets", "Game", "Models", "NightParts.fbx")
SCENE = "NightParts"

IRON, BLACK, GREY, BRASS, PAPER = "M_Iron", "M_PlasticBlack", "M_PaintedMetal", "M_Brass", "M_Paper"
PAINT, GLOW, RED, PLANKS = "M_GeneratorPaint", "M_BulbGlow", "M_RedPaint", "M_PlanksWeathered"
PHOTO = "M_ValleyPhoto"
FIRE, CORE, FLARE, SMOKE, FIGURE, CHAR = ("M_Anomaly_Fire", "M_Anomaly_FireCore", "M_Anomaly_Flare",
                                          "M_Anomaly_Smoke", "M_Anomaly_Figure", "M_Anomaly_Char")
FLARE_SMOKE, TENT, GEAR = "M_Anomaly_FlareSmoke", "M_Anomaly_Tent", "M_Anomaly_Gear"
EYES, HIDE, BONE, BLOOD, COLD = "M_Anomaly_Eyes", "M_Anomaly_Hide", "M_Anomaly_Bone", "M_Anomaly_Blood", "M_Anomaly_Cold"

# The bolt (Unity numbers from NightWorldSetup): the pin's centre is 12 mm above the bolt root, 50 mm towards the
# trapdoor; it is 0.12 long. The lamp sits on the solenoid box.
PIN_CENTRE = (-0.05, 0.0, 0.012)
LAMP_POS = (0.031, 0.055, 0.016)
# Reply panel (RadioTaskSetup): rows at heights 0.12, 0.062, 0.004, keys 0.40 x 0.05 a little behind the origin;
# the radio's lid is 0.38 below the panel origin and its centre 0.06 behind it.
RADIO_LID, RADIO_BACK = -0.38, 0.06


# ---------------------------------------------------------------------- helpers
def blob(m, c, r, mat, rings=5, segs=8, jitter=0.0, squash=(1.0, 1.0, 1.0), rng=None):
    """A lumpy UV sphere: radius times squash per axis, each vertex pushed in or out by up to `jitter`."""
    rng = rng or random.Random(len(m.verts))
    c = vec(c)
    top = c + vec(0, 0, r * squash[2])
    bot = c - vec(0, 0, r * squash[2])
    rows = []
    for i in range(1, rings):
        th = math.pi * i / rings
        row = []
        for j in range(segs):
            ph = 2 * math.pi * j / segs
            k = 1 + rng.uniform(-jitter, jitter)
            row.append(c + vec(math.sin(th) * math.cos(ph) * r * squash[0] * k,
                               math.sin(th) * math.sin(ph) * r * squash[1] * k,
                               math.cos(th) * r * squash[2] * k))
        rows.append(row)
    for j in range(segs):
        j1 = (j + 1) % segs
        m.tri(top, rows[0][j], rows[0][j1], mat)
        for i in range(len(rows) - 1):
            m.quad(rows[i][j], rows[i + 1][j], rows[i + 1][j1], rows[i][j1], mat)
        m.tri(rows[-1][j], bot, rows[-1][j1], mat)


def chamfer_profile(a, b, c, back_square=False):
    """CCW outline of an a x b half-size rectangle with c chamfers (front = -first axis when back_square)."""
    if back_square:
        return [(-a + c, -b), (a, -b), (a, b), (-a + c, b), (-a, b - c), (-a, -b + c)]
    return [(-a + c, -b), (a - c, -b), (a, -b + c), (a, b - c), (a - c, b), (-a + c, b), (-a, b - c), (-a, -b + c)]


def cone(m, p0, p1, r, mat, segs=6):
    m.cyl(p0, p1, r, 0.004, segs=segs, mat=mat, caps=(True, False), smooth=False)


# ---------------------------------------------------------------------- the trapdoor bolt
def bolt_base():
    m = MB("TrapdoorBoltBase")
    floor = -0.012
    m.box((-0.09, -0.08, floor), (0.05, 0.08, floor + 0.006), IRON)                       # floor plate, to the hatch edge
    for x, y in ((-0.078, -0.068), (0.038, -0.068), (0.038, 0.068), (-0.078, 0.068)):   # countersunk screws
        m.cyl((x, y, floor + 0.006), (x, y, floor + 0.0075), 0.005, 0.004, segs=8, mat=BRASS)
    # two guides the pin slides through: straps over a saddle (the knob travels between them, -0.065 to -0.025)
    for x in (-0.088, -0.02):
        m.box((x, -0.013, floor + 0.006), (x + 0.016, 0.013, PIN_CENTRE[2] - 0.009), GREY)   # saddle
        m.box((x, -0.013, PIN_CENTRE[2] + 0.009), (x + 0.016, 0.013, PIN_CENTRE[2] + 0.014), GREY)
        for sy in (-1, 1):
            m.box((x, sy * 0.013 - 0.002, floor + 0.006), (x + 0.016, sy * 0.013 + 0.002, PIN_CENTRE[2] + 0.014), GREY)
        for sy in (-1, 1):
            m.cyl((x + 0.008, sy * 0.019, floor + 0.006), (x + 0.008, sy * 0.019, floor + 0.009), 0.003, segs=6, mat=IRON)
    # the solenoid that throws it: a box behind the bolt, with a cooling ridge pattern
    m.box((0.014, -0.028, floor + 0.006), (0.05, 0.028, 0.03), GREY)
    for k in range(4):
        y = -0.021 + k * 0.014
        m.box((0.018, y, 0.03), (0.046, y + 0.006, 0.033), IRON)
    # the lamp's box, and the conduit from it into the floor
    m.box((0.012, 0.034, floor + 0.006), (0.05, 0.076, LAMP_POS[2]), GREY)
    y = LAMP_POS[1]
    m.cyl((0.05, y, 0.002), (0.15, y, 0.002), 0.006, segs=8, mat=IRON)
    for k in range(7):                                                                  # armour rings
        x = 0.06 + k * 0.013
        m.cyl((x, y, 0.002), (x + 0.004, y, 0.002), 0.0068, segs=8, mat=IRON)
    m.cyl((0.15, y, 0.002), (0.162, y, -0.004), 0.006, segs=8, mat=IRON)
    m.cyl((0.162, y, -0.004), (0.162, y, floor), 0.006, segs=8, mat=IRON)
    m.cyl((0.162, y, floor), (0.162, y, floor + 0.003), 0.014, segs=10, mat=IRON)       # floor flange
    m.origin = vec(0, 0, 0)
    return m


def bolt_pin():
    m = MB("TrapdoorBoltPin")
    m.cyl((-0.06, 0, 0), (0.055, 0, 0), 0.0075, segs=12, mat=IRON)
    m.cyl((-0.066, 0, 0), (-0.06, 0, 0), 0.0055, 0.0075, segs=12, mat=IRON)            # rounded nose
    m.cyl((-0.015, 0, 0.006), (-0.015, 0, 0.03), 0.0035, segs=8, mat=IRON)               # knob stem
    blob(m, (-0.015, 0, 0.034), 0.008, PAINT, rings=4, segs=8)
    m.origin = vec(0, 0, 0)
    return m


def bolt_lamp():
    m = MB("TrapdoorBoltLamp")
    m.cyl((0, 0, 0), (0, 0, 0.004), 0.011, segs=12, mat=IRON)
    m.ring((0, 0, 0), 0.0075, 0.011, 0.004, 0.006, 12, IRON)
    m.cyl((0, 0, 0.004), (0, 0, 0.006), 0.0075, segs=12, mat=GLOW)
    rng = random.Random(3)
    blob(m, (0, 0, 0.006), 0.0075, GLOW, rings=4, segs=12, squash=(1, 1, 0.8), rng=rng)
    m.origin = vec(0, 0, 0)
    return m


# ---------------------------------------------------------------------- reply console and keys
def reply_console():
    m = MB("ReplyConsole")
    x0, x1, z0, z1 = -0.226, 0.226, -0.046, 0.214
    m.box((x0, 0.009, z0), (x1, 0.022, z1), BLACK)                                      # board
    for (a, b) in (((x0, z1 - 0.008), (x1, z1)), ((x0, z0), (x1, z0 + 0.008)),
                   ((x0, z0), (x0 + 0.008, z1)), ((x1 - 0.008, z0), (x1, z1))):          # painted rim
        m.box((a[0], 0.005, a[1]), (b[0], 0.009, b[1]), GREY)
    m.box((x0 - 0.002, 0.009, z0 - 0.002), (x1 + 0.002, 0.024, z0), GREY)
    m.box((-0.19, 0.005, 0.158), (0.19, 0.009, 0.172), IRON)                             # timer track
    for z in (0.0915, 0.0335):                                                            # rules between the rows
        m.box((-0.2, 0.0075, z - 0.001), (0.2, 0.009, z + 0.001), GREY)
    for x in (-0.205, 0.205):                                                            # screws
        for z in (-0.036, 0.204):
            m.cyl((x, 0.005, z), (x, 0.0035, z), 0.003, segs=6, mat=BRASS)
    # mount: two arms back to a post that stands on the radio's lid
    for z in (0.17, -0.03):
        m.box((-0.012, 0.022, z), (0.012, RADIO_BACK, z + 0.016), IRON)
    m.cyl((0, RADIO_BACK, RADIO_LID + 0.006), (0, RADIO_BACK, 0.19), 0.009, segs=10, mat=IRON)
    m.box((-0.035, RADIO_BACK - 0.035, RADIO_LID), (0.035, RADIO_BACK + 0.035, RADIO_LID + 0.006), IRON)   # foot
    m.cyl((0, RADIO_BACK, RADIO_LID + 0.006), (0, RADIO_BACK, RADIO_LID + 0.02), 0.016, segs=10, mat=IRON)
    m.origin = vec(0, 0, 0)
    return m


def reply_key():
    m = MB("ReplyKey")
    prof = chamfer_profile(0.003, 0.025, 0.002, back_square=True)                        # (y, z)
    m.extrude_poly(prof, -0.2, 0.2, BLACK, frame=((0, 0, 0), (0, 1, 0), (0, 0, 1), (1, 0, 0)))
    m.disc((0.186, -0.0031, 0.0), 0.0035, 10, RED, normal=(0, -1, 0))                    # indicator dot
    m.box((-0.2, -0.0031, -0.025), (-0.165, -0.003, 0.025), GREY)                       # number tab
    m.origin = vec(0, 0, 0)
    return m


def reply_timer_bar():
    m = MB("ReplyTimerBar")
    m.box((-0.18, -0.001, -0.0025), (0.18, 0.001, 0.0025), RED)
    m.origin = vec(0, 0, 0)
    return m


# ---------------------------------------------------------------------- the photo
def photo_print():
    m = MB("PhotoPrint")
    hw, hh, border = 0.5, 0.375, 0.02
    xs = [-hw - border] + [-hw + i * (2 * hw) / 8 for i in range(9)] + [hw + border]
    zs = [-hh - border] + [-hh + i * (2 * hh) / 6 for i in range(7)] + [hh + border]

    def curl(x, z):
        # the top right corner lifts off the board towards the viewer (-Y)
        s = max(0.0, (x - 0.25) / 0.27) * max(0.0, (z - 0.12) / 0.275)
        return -0.045 * s * s

    def P(x, z):
        return vec(x, curl(x, z), z)

    for i in range(len(xs) - 1):
        for j in range(len(zs) - 1):
            x0, x1, z0, z1 = xs[i], xs[i + 1], zs[j], zs[j + 1]
            inside = -hw <= x0 and x1 <= hw and -hh <= z0 and z1 <= hh
            pts = [P(x0, z0), P(x1, z0), P(x1, z1), P(x0, z1)]                           # faces -Y
            if inside:
                uvs = [((x + hw) / (2 * hw), (z + hh) / (2 * hh)) for x, z in ((x0, z0), (x1, z0), (x1, z1), (x0, z1))]
            else:
                uvs = [(x, z) for x, z in ((x0, z0), (x1, z0), (x1, z1), (x0, z1))]
            m.poly(pts, uvs, PHOTO if inside else PAPER)
            # the back of the paper
            m.poly([P(x0, z0) + vec(0, 0.001, 0), P(x0, z1) + vec(0, 0.001, 0), P(x1, z1) + vec(0, 0.001, 0),
                    P(x1, z0) + vec(0, 0.001, 0)], uvs, PAPER)
    # three push pins (the fourth corner is the one curling away)
    for x, z in ((-hw + 0.012, hh - 0.012), (-hw + 0.012, -hh + 0.012), (hw - 0.012, -hh + 0.012)):
        m.cyl((x, 0.0, z), (x, -0.008, z), 0.004, segs=8, mat=IRON)
        m.cyl((x, -0.008, z), (x, -0.02, z), 0.014, 0.009, segs=10, mat=RED)
        m.cyl((x, -0.02, z), (x, -0.024, z), 0.009, 0.004, segs=10, mat=RED)
    m.origin = vec(0, 0, 0)
    return m


# ---------------------------------------------------------------------- the missing plank's stubs
def plank_stub(name, jag, splinters, seed):
    """A broken stub of the missing plank, 0.24 wide and 0.04 thick, nailed at x=0 and broken off along +X."""
    m = MB(name)
    w, t = 0.12, 0.02
    ys = [-w + 2 * w * k / (len(jag) - 1) for k in range(len(jag))]
    outline = [(0.0, -w)] + [(x, y) for x, y in zip(jag, ys)] + [(0.0, w)]
    m.extrude_poly(outline, -t, t, PLANKS)
    rng = random.Random(seed)
    for (y, length) in splinters:                                                        # long slivers off the break
        x = jag[min(range(len(ys)), key=lambda k: abs(ys[k] - y))]
        z = t - 0.006 - rng.uniform(0, 0.012)
        tip = vec(x + length, y + rng.uniform(-0.01, 0.01), z + rng.uniform(-0.004, 0.002))
        a, b = vec(x - 0.01, y - 0.006, z), vec(x - 0.01, y + 0.006, z)
        c = vec(x - 0.01, y, z + 0.006)
        m.tri(a, b, tip, PLANKS)
        m.tri(b, c, tip, PLANKS)
        m.tri(c, a, tip, PLANKS)
    for y in (-0.07, 0.07):                                                              # nail heads
        m.cyl((0.04, y, t), (0.04, y, t + 0.002), 0.005, segs=8, mat=IRON)
    m.origin = vec(0, 0, 0)
    return m


# ---------------------------------------------------------------------- the reports' anomalies
def sheet(m, a, b, c, d, mat):
    """A two-sided quad (the anomaly shader may cull back faces)."""
    m.quad(a, b, c, d, mat)
    m.quad(d, c, b, a, mat)


def antler(m, base, side, scale, mat, rng):
    """A main beam sweeping up and back with three tines."""
    s = side
    pts = [vec(base), vec(base) + vec(s * 0.12, -0.05, 0.12) * scale, vec(base) + vec(s * 0.22, -0.16, 0.3) * scale,
           vec(base) + vec(s * 0.25, -0.22, 0.52) * scale, vec(base) + vec(s * 0.18, -0.2, 0.7) * scale]
    m.tube_path(pts, 0.018 * scale, segs=5, mat=mat, caps=False)
    for i in (1, 2, 3):
        tip = pts[i] + vec(s * rng.uniform(-0.04, 0.06), rng.uniform(0.02, 0.1), rng.uniform(0.14, 0.22)) * scale
        m.cyl(pts[i], tip, 0.014 * scale, 0.004 * scale, segs=4, mat=mat, smooth=False)


def fire(m, rng, scale=1.0, stones=9, logs=5, flames=6, cores=3):
    """Stone ring, logs leaning together, an ember bed and layered flame shells."""
    for k in range(stones):
        a = k * 2 * math.pi / stones + rng.uniform(-0.15, 0.15)
        r = (0.55 + rng.uniform(-0.04, 0.04)) * scale
        blob(m, (math.cos(a) * r, math.sin(a) * r, 0.04 * scale), 0.1 * scale, CHAR, rings=3, segs=6, jitter=0.25,
             squash=(1.1, 0.9, 0.6), rng=rng)
    m.disc((0, 0, 0.02 * scale), 0.42 * scale, 10, FIRE)                                  # ember bed
    for k in range(logs):
        a = k * 2 * math.pi / logs + 0.3
        m.cyl((math.cos(a) * 0.46 * scale, math.sin(a) * 0.46 * scale, 0.03 * scale),
              (math.cos(a) * 0.06 * scale, math.sin(a) * 0.06 * scale, 0.5 * scale),
              0.05 * scale, 0.04 * scale, segs=6, mat=CHAR, smooth=False)
    for k in range(flames):
        a = k * 2 * math.pi / flames + rng.uniform(-0.3, 0.3)
        base = vec(math.cos(a) * 0.2, math.sin(a) * 0.2, 0.08) * scale
        tip = vec(math.cos(a) * rng.uniform(0.05, 0.28), math.sin(a) * rng.uniform(0.05, 0.28),
                  rng.uniform(0.95, 1.35)) * scale
        cone(m, base, tip, 0.2 * scale, FIRE)
    for k in range(cores):
        a = k * 2 * math.pi / cores
        cone(m, vec(math.cos(a) * 0.08, math.sin(a) * 0.08, 0.1) * scale,
             vec(math.cos(a) * 0.05, math.sin(a) * 0.05, rng.uniform(0.75, 1.0)) * scale, 0.16 * scale, CORE)
    for k in range(5):                                                                    # sparks over it
        blob(m, (rng.uniform(-0.25, 0.25) * scale, rng.uniform(-0.25, 0.25) * scale, rng.uniform(1.5, 2.2) * scale),
             0.03 * scale, CORE, rings=3, segs=4, rng=rng)


def campfire():
    """Somebody's camp: the fire, a tent behind it, a log to sit on and a pack leaning on it."""
    m = MB("Campfire")
    rng = random.Random(11)
    fire(m, rng)
    # an A-frame tent behind the fire, its door end facing the tower (+Y) and lit by the fire
    x, y0, y1, w, h = -1.6, -2.4, -0.9, 0.75, 1.1
    for s in (-1, 1):
        sheet(m, (x + s * w, y0, 0), (x + s * w, y1, 0), (x, y1, h), (x, y0, h), TENT)
    for y in (y0, y1):
        m.tri((x - w, y, 0), (x + w, y, 0), (x, y, h), TENT)
        m.tri((x + w, y, 0), (x - w, y, 0), (x, y, h), TENT)
    m.quad((x - 0.25, y1 + 0.02, 0.01), (x + 0.25, y1 + 0.02, 0.01), (x + 0.05, y1 + 0.02, 0.6),
           (x - 0.05, y1 + 0.02, 0.6), CHAR)                                                # the open door
    for y in (y0 - 0.05, y1 + 0.05):                                                      # poles
        m.cyl((x, y, 0), (x, y, h + 0.12), 0.015, segs=4, mat=CHAR, smooth=False)
    # a log to sit on, and a pack leaning on it
    m.cyl((0.7, -1.0, 0.13), (1.6, -0.55, 0.13), 0.13, 0.12, segs=7, mat=CHAR, smooth=False)
    blob(m, (1.15, -0.95, 0.38), 0.24, GEAR, rings=4, segs=7, jitter=0.08, squash=(1.0, 0.7, 1.4), rng=rng)
    m.box((1.0, -0.82, 0.18), (1.3, -0.74, 0.42), GEAR)                                   # its front pocket
    m.cyl((0.95, -1.15, 0.7), (1.35, -1.12, 0.72), 0.06, segs=6, mat=TENT, smooth=False) # bedroll on top
    m.origin = vec(0, 0, 0)
    return m


def flare():
    """A road flare on a stake: the bright head, sparks, and red smoke drifting off downwind."""
    m = MB("Flare")
    rng = random.Random(5)
    m.cyl((0, 0, -0.1), (0, 0, 0.22), 0.012, segs=6, mat=CHAR, smooth=False)           # stake
    m.cyl((0, 0, 0.2), (0.05, 0, 0.42), 0.02, segs=8, mat=FLARE)                         # the flare stick
    blob(m, (0.06, 0, 0.42), 0.24, FLARE, rings=5, segs=10, jitter=0.25, rng=rng)       # burning head
    blob(m, (0.06, 0, 0.42), 0.12, CORE, rings=4, segs=8, jitter=0.2, rng=rng)          # white-hot middle
    for i in range(10):                                                                  # sparks
        a = rng.uniform(0, 2 * math.pi)
        blob(m, (0.06 + math.cos(a) * rng.uniform(0.2, 0.6), math.sin(a) * rng.uniform(0.2, 0.6),
                 0.3 + rng.uniform(0.1, 0.9)), 0.03, FLARE, rings=3, segs=4, rng=rng)
    for i in range(9):                                                                   # red smoke, leaning away
        t = i / 8
        blob(m, (0.1 + t * t * 1.4, rng.uniform(-0.1, 0.1), 0.7 + t * 2.6), 0.18 + t * 0.35, FLARE_SMOKE, rings=4,
             segs=7, jitter=0.3, squash=(1, 1, 0.8), rng=rng)
    m.origin = vec(0, 0, 0)
    return m


def smoke():
    """A smouldering patch on the ground and a thick column leaning downwind, thinning at the top."""
    m = MB("Smoke")
    rng = random.Random(7)

    def jitter(r):
        return (rng.random() - 0.5) * 2 * r

    for i in range(5):                                                                    # what's smouldering
        blob(m, (jitter(0.5), jitter(0.5), 0.05), 0.2, CHAR, rings=3, segs=6, jitter=0.3, squash=(1.2, 1, 0.4),
             rng=rng)
    for i in range(40):                                                                   # the column
        t = i / 39
        spread = 0.25 + t * 1.2
        d = (0.5 + (1.5 - 0.5) * t) * (1 + jitter(0.3)) * (1 - 0.35 * t * t)
        x, y, z = t * t * 2.0 + jitter(spread), jitter(spread), 0.3 + t * 7.0 + jitter(0.3)
        blob(m, (x, y, z), d / 2 * 1.35, SMOKE, rings=4, segs=7, jitter=0.22, squash=(1, 1, 0.8), rng=rng)
    m.origin = vec(0, 0, 0)
    return m


def figure():
    """A person: hiker's coat, a hat, a pack, arms at the sides. Ordinary, so it doesn't read as the monster.
    Faces +Y (Unity +Z, turned to the tower)."""
    m = MB("Figure")
    rng = random.Random(13)
    for s in (-1, 1):
        hip, knee, ankle = vec(s * 0.1, 0.0, 0.9), vec(s * 0.11, 0.02, 0.48), vec(s * 0.11, 0.0, 0.08)
        m.cyl(hip, knee, 0.08, 0.06, segs=7, mat=FIGURE, smooth=False)
        m.cyl(knee, ankle, 0.06, 0.05, segs=7, mat=FIGURE, smooth=False)
        m.box((s * 0.11 - 0.05, -0.06, 0.0), (s * 0.11 + 0.05, 0.14, 0.1), CHAR)         # boots
        sh, el, wr = vec(s * 0.24, 0.0, 1.45), vec(s * 0.28, 0.02, 1.13), vec(s * 0.27, 0.06, 0.84)
        m.cyl(sh, el, 0.065, 0.055, segs=6, mat=GEAR, smooth=False)                       # sleeves
        m.cyl(el, wr, 0.055, 0.05, segs=6, mat=GEAR, smooth=False)
        blob(m, wr + vec(0, 0.01, -0.06), 0.045, FIGURE, rings=3, segs=6, rng=rng)        # hand
    m.cyl((0, 0, 0.78), (0, 0, 1.2), 0.27, 0.23, segs=9, mat=GEAR, smooth=False)          # coat, flaring at the hem
    m.cyl((0, 0, 1.2), (0, 0, 1.47), 0.23, 0.2, segs=9, mat=GEAR, smooth=False)
    m.cyl((0, 0, 1.47), (0, 0, 1.5), 0.2, 0.08, segs=9, mat=GEAR, smooth=False)          # shoulders
    m.cyl((0, 0, 1.5), (0, 0.01, 1.58), 0.05, segs=6, mat=FIGURE, smooth=False)          # neck
    blob(m, (0, 0.02, 1.67), 0.1, FIGURE, rings=5, segs=8, squash=(0.85, 0.95, 1.1), rng=rng)
    m.cyl((0, 0.02, 1.73), (0, 0.02, 1.74), 0.2, segs=10, mat=CHAR, smooth=False)         # hat brim
    m.cyl((0, 0.02, 1.74), (0, 0.02, 1.85), 0.11, 0.1, segs=10, mat=CHAR, smooth=False)  # crown
    m.box((-0.17, -0.38, 0.95), (0.17, -0.2, 1.45), CHAR)                                 # pack on his back
    blob(m, (0, -0.32, 1.5), 0.13, TENT, rings=3, segs=6, squash=(1.3, 0.6, 0.5), rng=rng)  # bedroll on the pack
    m.origin = vec(0, 0, 0)
    return m


# ---------------------------------------------------------------------- the Echo's signs
# Where a fake sends the player to look, one of these is out there instead of what was reported. Each faces +Y (the
# setup turns it to the tower); pivot on the ground.
def echo_eyes():
    """A dark shape crouched low between the trunks. Its eyes are Echo_EyesGlint, so they can go out on their own."""
    m = MB("Echo_Eyes")
    rng = random.Random(21)
    blob(m, (0, -0.15, 0.55), 0.45, CHAR, rings=5, segs=8, jitter=0.15, squash=(1.0, 1.3, 0.9), rng=rng)
    blob(m, (0, 0.28, 0.85), 0.2, CHAR, rings=4, segs=7, jitter=0.1, squash=(0.9, 1.2, 0.9), rng=rng)
    for s in (-1, 1):
        m.cyl((s * 0.25, 0.2, 0.5), (s * 0.3, 0.45, 0.02), 0.06, 0.035, segs=5, mat=CHAR, smooth=False)
    m.origin = vec(0, 0, 0)
    return m


def echo_eyes_glint():
    m = MB("Echo_EyesGlint")
    rng = random.Random(22)
    for s in (-1, 1):
        blob(m, (s * 0.075, 0.45, 0.9), 0.04, EYES, rings=3, segs=6, squash=(1.2, 0.6, 0.8), rng=rng)
    m.origin = vec(0, 0, 0)
    return m


def echo_carcass():
    """A deer on its side, opened up, its antlered head twisted back over its body, in a dark pool."""
    m = MB("Echo_Carcass")
    rng = random.Random(23)
    m.disc((0.1, 0.1, 0.01), 1.1, 12, BLOOD)                                              # the pool
    blob(m, (0, 0, 0.32), 0.42, HIDE, rings=5, segs=9, jitter=0.08, squash=(1.7, 0.85, 0.75), rng=rng)
    blob(m, (0.05, 0.25, 0.42), 0.3, BLOOD, rings=4, segs=7, jitter=0.15, squash=(1.5, 0.4, 0.6), rng=rng)
    for i in range(6):                                                                    # ribs standing out of it
        x = -0.35 + i * 0.14
        m.tube_path([vec(x, 0.05, 0.3), vec(x + 0.02, 0.34, 0.5), vec(x + 0.03, 0.42, 0.75),
                     vec(x + 0.02, 0.3, 0.9)], 0.018, segs=4, mat=BONE, caps=False)
    for x, z in ((-0.55, 0.3), (-0.45, 0.25), (0.5, 0.3), (0.6, 0.25)):                   # stiff legs
        knee = vec(x + rng.uniform(-0.1, 0.1), -0.5, z + 0.15)
        hoof = knee + vec(rng.uniform(-0.15, 0.15), -0.4, rng.uniform(0.1, 0.35))
        m.cyl((x, -0.15, z), knee, 0.06, 0.04, segs=5, mat=HIDE, smooth=False)
        m.cyl(knee, hoof, 0.035, 0.03, segs=5, mat=HIDE, smooth=False)
        m.cyl(hoof, hoof + vec(0, -0.06, 0), 0.04, segs=5, mat=CHAR, smooth=False)
    neck = [vec(0.65, 0.0, 0.4), vec(0.7, 0.1, 0.7), vec(0.45, 0.15, 0.95)]                # twisted back
    m.tube_path(neck, 0.11, segs=6, mat=HIDE, caps=False)
    head = vec(0.2, 0.18, 1.0)
    blob(m, head, 0.13, HIDE, rings=4, segs=7, squash=(1.6, 0.8, 0.8), rng=rng)
    m.cyl(head, head + vec(-0.25, 0.02, -0.06), 0.08, 0.05, segs=5, mat=HIDE, smooth=False)   # muzzle, backwards
    for s in (-1, 1):
        antler(m, head + vec(0.08, s * 0.06, 0.08), s, 0.9, BONE, rng)
    m.origin = vec(0, 0, 0)
    return m


def echo_effigy():
    """A post with a crossbar, a deer skull and antlers on top, a hide hung off it and bones on strings."""
    m = MB("Echo_Effigy")
    rng = random.Random(24)
    m.cyl((0, 0, -0.2), (0.03, 0, 2.3), 0.07, 0.05, segs=6, mat=CHAR, smooth=False)       # post
    m.cyl((-0.75, 0.02, 1.85), (0.75, 0.02, 1.95), 0.04, segs=5, mat=CHAR, smooth=False)  # crossbar
    skull = vec(0.03, 0.08, 2.42)
    blob(m, skull, 0.13, BONE, rings=4, segs=7, squash=(0.8, 1.1, 0.9), rng=rng)
    m.cyl(skull, skull + vec(0, 0.28, -0.12), 0.08, 0.04, segs=6, mat=BONE, smooth=False)  # snout
    for s in (-1, 1):
        blob(m, skull + vec(s * 0.07, 0.1, 0.02), 0.03, CHAR, rings=3, segs=5, rng=rng)    # eye holes
        antler(m, skull + vec(s * 0.07, -0.02, 0.1), s, 1.4, BONE, rng)
    # the hide, ragged at the bottom
    xs = [-0.62 + i * 0.124 for i in range(11)]
    top = 1.88
    for i in range(10):
        x0, x1 = xs[i], xs[i + 1]
        b0 = 0.95 + (rng.uniform(-0.2, 0.15) if 0 < i else 0.1)
        b1 = 0.95 + rng.uniform(-0.2, 0.15)
        sheet(m, (x0, 0.07, b0), (x1, 0.07, b1), (x1, 0.07, top), (x0, 0.07, top), HIDE)
    for x in (-0.55, 0.0, 0.5):                                                           # bones on strings
        drop = rng.uniform(0.35, 0.6)
        m.cyl((x, 0.1, 1.85), (x, 0.1, 1.85 - drop), 0.006, segs=3, mat=CHAR, smooth=False)
        m.cyl((x - 0.08, 0.1, 1.85 - drop), (x + 0.08, 0.12, 1.8 - drop), 0.025, segs=5, mat=BONE, smooth=False)
    for i in range(6):                                                                    # stones at its foot
        a = i * math.pi / 3
        blob(m, (math.cos(a) * 0.3, math.sin(a) * 0.3, 0.05), 0.1, CHAR, rings=3, segs=5, jitter=0.3, rng=rng)
    m.origin = vec(0, 0, 0)
    return m


def echo_walts_camp():
    """Walt's things, dropped: his hat, his rifle, his pack spilled open, a flare burning the wrong colour, and
    something dragged off into the trees."""
    m = MB("Echo_WaltsCamp")
    rng = random.Random(25)
    hat = vec(0.35, 0.25, 0.03)                                                            # hat, upside down
    m.cyl(hat, hat + vec(0, 0, 0.015), 0.24, segs=10, mat=GEAR, smooth=False)
    m.cyl(hat + vec(0, 0, 0.015), hat + vec(0.02, 0, 0.13), 0.12, 0.13, segs=10, mat=GEAR, smooth=False)
    m.box((-0.8, -0.32, 0.02), (-0.35, -0.24, 0.12), GEAR)                                # rifle stock
    m.cyl((-0.35, -0.28, 0.08), (0.55, -0.32, 0.06), 0.018, segs=6, mat=CHAR, smooth=False)  # barrel
    m.box((-0.4, -0.3, 0.02), (-0.25, -0.26, 0.11), CHAR)                                  # action
    blob(m, (-0.7, 0.45, 0.2), 0.26, GEAR, rings=4, segs=7, jitter=0.12, squash=(1.2, 0.8, 0.8), rng=rng)
    for i in range(4):                                                                     # what spilled out
        blob(m, (-0.3 + rng.uniform(-0.2, 0.2), 0.6 + rng.uniform(-0.2, 0.2), 0.04), 0.07, TENT, rings=3, segs=5,
             squash=(1.4, 1, 0.5), rng=rng)
    sheet(m, (0.6, 0.6, 0.02), (1.3, 0.7, 0.02), (1.25, 1.2, 0.03), (0.55, 1.1, 0.03), GEAR)   # his jacket
    flare = vec(0.9, -0.15, 0.05)                                                          # the flare, burning cold
    m.cyl(flare, flare + vec(0.25, 0.08, 0.02), 0.02, segs=6, mat=CHAR, smooth=False)
    blob(m, flare + vec(0.27, 0.09, 0.05), 0.12, COLD, rings=4, segs=7, jitter=0.25, rng=rng)
    for i in range(6):                                                                     # cold sparks, low
        a = rng.uniform(0, 2 * math.pi)
        blob(m, flare + vec(0.27 + math.cos(a) * 0.3, 0.09 + math.sin(a) * 0.3, rng.uniform(0.1, 0.5)), 0.025, COLD,
             rings=3, segs=4, rng=rng)
    # the drag marks, going away from the tower
    for s in (-0.12, 0.12):
        pts = [vec(0.1 + s, -0.4, 0.012), vec(0.0 + s, -1.4, 0.012), vec(-0.3 + s, -2.6, 0.012)]
        for a, b in zip(pts[:-1], pts[1:]):
            m.quad(a + vec(-0.05, 0, 0), a + vec(0.05, 0, 0), b + vec(0.05, 0, 0), b + vec(-0.05, 0, 0), BLOOD)
    m.origin = vec(0, 0, 0)
    return m


# The crouched thing at the false fire: its head is a separate piece, pivoted at the neck, so it can turn.
FALSE_FIRE_NECK = (0.95, 0.15, 1.62)


def echo_false_fire():
    """A small fire with something crouched beside it: knees up past its shoulders, arms long enough to reach into
    the flames."""
    m = MB("Echo_FalseFire")
    rng = random.Random(26)
    fire(m, rng, scale=0.7, stones=7, logs=4, flames=5, cores=2)
    cx = 0.95
    for s in (-1, 1):
        foot = vec(cx + s * 0.2, 0.1, 0.0)
        knee = vec(cx + s * 0.28, 0.25, 1.35)
        hip = vec(cx + s * 0.15, -0.35, 0.55)
        m.cyl(foot, knee, 0.05, 0.06, segs=5, mat=FIGURE, smooth=False)                   # long shins
        m.cyl(knee, hip, 0.06, 0.08, segs=5, mat=FIGURE, smooth=False)
        m.box((foot.x - 0.05, -0.05, 0.0), (foot.x + 0.05, 0.22, 0.04), FIGURE)
        sh = vec(cx + s * 0.2, 0.05, 1.5)
        el = vec(cx + s * 0.35, 0.35, 1.0)
        wr = vec(cx - 0.25 + s * 0.1, 0.25, 0.35)                                         # hands near the fire
        m.cyl(sh, el, 0.04, 0.035, segs=5, mat=FIGURE, smooth=False)
        m.cyl(el, wr, 0.035, 0.025, segs=5, mat=FIGURE, smooth=False)
        for f in range(3):
            m.cyl(wr, wr + vec(-0.18 - f * 0.03, 0.02 * (f - 1), -0.08), 0.01, 0.003, segs=4, mat=FIGURE, smooth=False)
    m.cyl((cx, -0.35, 0.6), (cx, -0.1, 1.1), 0.13, 0.15, segs=7, mat=FIGURE, smooth=False)  # torso, bent forward
    m.cyl((cx, -0.1, 1.1), (cx, 0.05, 1.52), 0.15, 0.17, segs=7, mat=FIGURE, smooth=False)
    m.cyl((cx, 0.05, 1.52), FALSE_FIRE_NECK, 0.05, 0.04, segs=5, mat=FIGURE, smooth=False)
    m.origin = vec(0, 0, 0)
    return m


def echo_false_fire_head():
    m = MB("Echo_FalseFireHead")
    rng = random.Random(27)
    n = vec(FALSE_FIRE_NECK)
    blob(m, n + vec(0, 0.08, 0.14), 0.12, FIGURE, rings=5, segs=8, squash=(0.75, 1.0, 1.35), rng=rng)
    m.cyl(n + vec(0, 0.12, 0.05), n + vec(0, 0.24, -0.02), 0.06, 0.035, segs=5, mat=FIGURE, smooth=False)  # jaw
    for s in (-1, 1):
        blob(m, n + vec(s * 0.04, 0.18, 0.18), 0.018, EYES, rings=3, segs=5, rng=rng)
    m.origin = n
    return m


# ---------------------------------------------------------------------- build
def builders():
    return [bolt_base(), bolt_pin(), bolt_lamp(), reply_console(), reply_key(), reply_timer_bar(),
            photo_print(),
            plank_stub("PlankStub_A", [0.19, 0.17, 0.176, 0.13, 0.142, 0.118, 0.124, 0.09, 0.098, 0.105, 0.082],
                       [(-0.06, 0.07), (0.04, 0.05)], 1),
            plank_stub("PlankStub_B", [0.085, 0.092, 0.11, 0.104, 0.15, 0.138, 0.162, 0.118, 0.126, 0.14, 0.133],
                       [(0.02, 0.08), (-0.08, 0.04)], 2),
            campfire(), flare(), smoke(), figure(),
            echo_eyes(), echo_eyes_glint(), echo_carcass(), echo_effigy(), echo_walts_camp(), echo_false_fire(),
            echo_false_fire_head()]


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
    register_material(GREY, "PaintedMetal", 1.0, color=(1, 1, 1, 1), rough=0.5)
    register_material(BRASS, "Brass", 1.0, color=(1, 1, 1, 1), rough=0.4)
    register_material(BLACK, color=(0.03, 0.03, 0.03, 1), rough=0.75)
    register_material(PAINT, color=(0.5, 0.075, 0.05, 1), rough=0.4)
    register_material(RED, color=(0.55, 0.05, 0.04, 1), rough=0.5)
    register_material(PAPER, color=(0.85, 0.83, 0.76, 1), rough=0.8)
    register_material(GLOW, color=(1, 0.86, 0.6, 1), emission=(1.0, 0.8, 0.5, 8.0), rough=0.3)
    register_material(PLANKS, "PlanksWeathered", 1.0, color=(1, 1, 1, 1), rough=0.8)
    register_material(PHOTO, color=(0.45, 0.6, 0.45, 1), rough=0.4)
    register_material(FIRE, color=(1, 0.35, 0.05, 1), emission=(1.0, 0.35, 0.05, 6.0))
    register_material(CORE, color=(1, 0.75, 0.2, 1), emission=(1.0, 0.75, 0.2, 8.0))
    register_material(FLARE, color=(1, 0.06, 0.04, 1), emission=(1.0, 0.06, 0.04, 8.0))
    register_material(SMOKE, color=(0.3, 0.32, 0.34, 1), rough=1.0)
    register_material(FIGURE, color=(0.55, 0.6, 0.55, 1), rough=1.0)
    register_material(CHAR, color=(0.04, 0.035, 0.03, 1), rough=1.0)
    register_material(FLARE_SMOKE, color=(0.5, 0.12, 0.1, 1), rough=1.0)
    register_material(TENT, color=(0.6, 0.32, 0.12, 1), emission=(0.6, 0.32, 0.12, 1.0))
    register_material(GEAR, color=(0.32, 0.3, 0.22, 1), rough=1.0)
    register_material(EYES, color=(1, 0.9, 0.4, 1), emission=(1.0, 0.9, 0.4, 8.0))
    register_material(HIDE, color=(0.3, 0.22, 0.16, 1), rough=1.0)
    register_material(BONE, color=(0.75, 0.72, 0.62, 1), rough=0.9)
    register_material(BLOOD, color=(0.22, 0.02, 0.02, 1), rough=0.6)
    register_material(COLD, color=(0.35, 0.7, 1, 1), emission=(0.35, 0.7, 1.0, 5.0))

    bs = builders()
    objects = [b.build() for b in bs]
    stats = {b.name: b.tri_count() for b in bs}
    os.makedirs(os.path.dirname(out), exist_ok=True)
    export_fbx(out, objects)
    return stats, objects


if __name__ == "__main__":
    print(main()[0])
