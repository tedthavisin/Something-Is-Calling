"""Procedural textures for Assets/Atmosphere/Textures (snow ground layer, Echo's footprint, eyeshine glint,
breath puff, binocular eyepiece mask). Run from the project root: python3 Tools/Atmosphere/make_textures.py Assets/Atmosphere/Textures"""
import sys, os
import numpy as np
from PIL import Image

out = sys.argv[1]
rng = np.random.default_rng(590)

def periodic_noise(n, beta, seed):
    """Tileable fractal noise in 0..1: white noise shaped to a 1/f^beta spectrum."""
    r = np.random.default_rng(seed)
    f = np.fft.fftfreq(n)
    fx, fy = np.meshgrid(f, f)
    k = np.sqrt(fx * fx + fy * fy)
    k[0, 0] = 1.0
    spec = np.fft.fft2(r.standard_normal((n, n))) / k ** beta
    spec[0, 0] = 0
    v = np.real(np.fft.ifft2(spec))
    v = (v - v.min()) / (v.max() - v.min())
    return v

def save(arr, name, mode):
    arr = np.clip(arr, 0, 1)
    Image.fromarray((arr * 255 + 0.5).astype(np.uint8), mode).save(os.path.join(out, name))
    print("wrote", name)

# --- Snow ground layer (1024, tiles every 3 m on the terrain) ---
N = 1024
broad = periodic_noise(N, 1.6, 1)          # soft drifts
fine = periodic_noise(N, 0.9, 2)           # grain
lumps = periodic_noise(N, 2.2, 3)
height = 0.55 * broad + 0.3 * lumps + 0.15 * fine
shade = 0.86 + 0.08 * (broad - 0.5) + 0.05 * (fine - 0.5)
alb = np.stack([shade * 0.93, shade * 0.96, shade * 1.0], -1)   # a touch blue
# sparse dark specks: needles and grit that fell on the snow
specks = (periodic_noise(N, 0.2, 4) > 0.985).astype(float)
alb *= (1 - 0.35 * specks[..., None])
save(alb, "T_Snow_Albedo.png", "RGB")

# normal from height (tileable gradient)
h = height * 6.0
dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5
dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5
nrm = np.stack([-dx, -dy, np.ones_like(h)], -1)
nrm /= np.linalg.norm(nrm, axis=-1, keepdims=True)
save(nrm * 0.5 + 0.5, "T_Snow_Normal.png", "RGB")

# URP terrain mask map: R metallic, G occlusion, B height, A smoothness
mask = np.stack([np.zeros_like(h), 0.9 + 0.1 * broad, height, 0.25 + 0.1 * fine], -1)
save(mask, "T_Snow_Mask.png", "RGBA")

# --- Echo's footprint (256x256, toes toward +V / the top of the image) ---
S = 256
y, x = np.mgrid[0:S, 0:S] / (S - 1)
x = x * 2 - 1           # -1..1 across
y = 1 - y * 2           # -1 at the heel (bottom) .. 1 at the toes (top)

def ellipse(cx, cy, rx, ry, ang=0.0):
    c, s = np.cos(ang), np.sin(ang)
    u = ((x - cx) * c + (y - cy) * s) / rx
    v = (-(x - cx) * s + (y - cy) * c) / ry
    return np.sqrt(u * u + v * v)

def soft(d, edge=0.18):
    return np.clip((1 - d) / edge, 0, 1)

# A sole that is almost human but too long and too narrow, long toes, and a claw drag past each toe.
depth = np.maximum(soft(ellipse(0.0, -0.62, 0.17, 0.24), 0.3),           # heel
                   soft(ellipse(0.02, -0.05, 0.26, 0.3), 0.3))            # ball
depth = np.maximum(depth, 0.8 * soft(ellipse(0.06, -0.36, 0.11, 0.26, -0.1), 0.4))   # arch
for cx, cy, ang, ln in [(-0.27, 0.3, 0.38, 0.2), (-0.12, 0.38, 0.16, 0.24), (0.04, 0.4, 0.0, 0.25),
                        (0.19, 0.36, -0.18, 0.22), (0.31, 0.25, -0.42, 0.17)]:
    depth = np.maximum(depth, soft(ellipse(cx, cy, 0.055, ln, ang), 0.35))
    dx_, dy_ = -np.sin(ang), np.cos(ang)
    tip_x, tip_y = cx + dx_ * (ln + 0.1), cy + dy_ * (ln + 0.1)
    depth = np.maximum(depth, 0.9 * soft(ellipse(tip_x, tip_y, 0.018, 0.12, ang), 0.6))
grain = periodic_noise(S, 1.2, 7)
depth = np.clip(depth * (0.8 + 0.4 * grain), 0, 1)
# R: multiply colour (dark inside, slightly bright rim where the snow was pushed up), A: coverage
rim = np.clip(soft(ellipse(0.0, -0.05, 0.5, 0.98), 0.35) - depth, 0, 1) * 0.12
col = 1 - 0.62 * depth + rim
cov = np.clip(depth * 1.2 + rim * 2.0, 0, 1)
fp = np.stack([col, col, col * 1.03, cov], -1)
save(fp, "T_EchoFootprint.png", "RGBA")

# --- Eyeshine glint (128, additive: hot core, soft halo, faint horizontal flare) ---
G = 128
y, x = np.mgrid[0:G, 0:G] / (G - 1) * 2 - 1
r = np.sqrt(x * x + y * y)
core = np.exp(-(r / 0.12) ** 2)
halo = np.exp(-(r / 0.45) ** 2) * 0.35
flare = np.exp(-(y / 0.05) ** 2) * np.exp(-(np.abs(x) / 0.6) ** 2) * 0.25
g = np.clip(core + halo + flare, 0, 1) * np.clip((1 - r) / 0.2, 0, 1)
one = np.ones_like(g)
save(np.stack([one, one, one, g], -1), "T_EyeshineGlint.png", "RGBA")   # white; brightness in alpha (additive, SrcAlpha One)

# --- Breath puff (128, soft lumpy blob, white with alpha) ---
B = 128
y, x = np.mgrid[0:B, 0:B] / (B - 1) * 2 - 1
r = np.sqrt(x * x + y * y)
lump = periodic_noise(B, 1.4, 9)
a = np.clip(1 - r / (0.75 + 0.25 * lump), 0, 1) ** 1.6 * (0.6 + 0.4 * lump)
save(np.stack([np.ones_like(a), np.ones_like(a), np.ones_like(a), a], -1), "T_BreathPuff.png", "RGBA")

# --- Binocular eyepiece mask (1024x512: black, with two overlapping soft-edged circles cut out) ---
W, H = 1024, 512
y, x = np.mgrid[0:H, 0:W].astype(float)
x = (x - W / 2) / (H / 2)
y = (y - H / 2) / (H / 2)
rad = 0.96
d = np.minimum(np.sqrt((x + 0.52) ** 2 + y ** 2), np.sqrt((x - 0.52) ** 2 + y ** 2))
hole = np.clip((rad - d) / 0.07, 0, 1)
vign = np.clip(1 - np.clip((d - 0.55) / (rad - 0.55), 0, 1) ** 2 * 0.55, 0, 1)   # darker toward the rims
alpha = 1 - hole * vign
save(np.stack([np.zeros_like(alpha)] * 3 + [alpha], -1), "T_BinocularMask.png", "RGBA")
