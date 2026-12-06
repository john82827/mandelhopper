# SPDX-License-Identifier: GPL-3.0-or-later
"""Mandelhopper 外掛主圖示：CPU（numpy）光線步進的 Mandelbulb（power 8），軌道陷阱著色，深色圓角底。
輸出 1024 母圖與各尺寸 PNG（Yak／Food4Rhino 用 512、256、128；GH 組件圖示用 24）。
用法：python tools/Icons/make_plugin_icon.py <輸出資料夾> [解析度=1024]"""
import sys, os, math
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

out = sys.argv[1]; N = int(sys.argv[2]) if len(sys.argv) > 2 else 1024
os.makedirs(out, exist_ok=True)
POWER, ITER, BAIL = 8.0, 10, 2.0

def de(p):
    """Mandelbulb 距離估計；回傳 (距離, 軌道陷阱值)。p: (n,3)"""
    z = p.copy(); dr = np.ones(len(p)); r = np.zeros(len(p)); trap = np.full(len(p), 1e9)
    alive = np.ones(len(p), bool)
    for _ in range(ITER):
        r = np.where(alive, np.linalg.norm(z, axis=1), r)
        alive &= r < BAIL
        if not alive.any(): break
        rr = np.maximum(r, 1e-12)
        th = np.arccos(np.clip(z[:, 2] / rr, -1, 1)); ph = np.arctan2(z[:, 1], z[:, 0])
        dr = np.where(alive, rr ** (POWER - 1) * POWER * dr + 1, dr)
        zr = rr ** POWER; th *= POWER; ph *= POWER
        nz = zr[:, None] * np.stack([np.sin(th) * np.cos(ph), np.sin(th) * np.sin(ph), np.cos(th)], 1) + p
        z = np.where(alive[:, None], nz, z)
        trap = np.where(alive, np.minimum(trap, np.abs(z[:, 2]) + 0.35 * np.linalg.norm(z[:, :2], axis=1)), trap)
    r = np.maximum(r, 1e-12)
    return 0.5 * np.log(r) * r / dr, trap

def normalize(v): return v / np.linalg.norm(v, axis=-1, keepdims=True)

# 相機：斜上方看，讓花瓣層次與縫隙明顯
eye = np.array([2.05, -1.55, 1.25]) * 1.45; target = np.array([0.0, 0.0, -0.08]); up = np.array([0, 0, 1.0])
fwd = normalize(target - eye); right = normalize(np.cross(fwd, up)); cup = np.cross(right, fwd)
fov = math.radians(40)
ys, xs = np.mgrid[0:N, 0:N]
u = (xs + 0.5) / N * 2 - 1; v = 1 - (ys + 0.5) / N * 2
dirs = normalize(fwd + math.tan(fov / 2) * (u[..., None] * right + v[..., None] * cup)).reshape(-1, 3)
pos = np.tile(eye, (len(dirs), 1)); t = np.zeros(len(dirs)); hit = np.zeros(len(dirs), bool); steps = np.zeros(len(dirs))
active = np.ones(len(dirs), bool); eps = 0.6 / N
for i in range(220):
    idx = np.nonzero(active)[0]
    if len(idx) == 0: break
    d, _ = de(pos[idx])
    t[idx] += d * 0.92; pos[idx] = eye + dirs[idx] * t[idx, None]; steps[idx] += 1
    h = d < eps * t[idx]; hit[idx[h]] = True
    gone = h | (t[idx] > 6)
    active[idx[gone]] = False
print('命中', hit.sum(), '/', len(hit))

col = np.zeros((len(dirs), 3))
hi = np.nonzero(hit)[0]; p = pos[hi]
e = 0.5 * eps * t[hi]
gx = de(p + np.stack([e, 0 * e, 0 * e], 1))[0] - de(p - np.stack([e, 0 * e, 0 * e], 1))[0]
gy = de(p + np.stack([0 * e, e, 0 * e], 1))[0] - de(p - np.stack([0 * e, e, 0 * e], 1))[0]
gz = de(p + np.stack([0 * e, 0 * e, e], 1))[0] - de(p - np.stack([0 * e, 0 * e, e], 1))[0]
nrm = normalize(np.stack([gx, gy, gz], 1))
_, trap = de(p)
# 環境遮蔽：沿法線取樣距離
ao = np.ones(len(p))
for k in range(1, 6):
    h = 0.012 * k
    dd, _ = de(p + nrm * h)
    ao -= (h - np.maximum(dd, 0)) * (2.2 / k)
ao = np.clip(ao, 0, 1) ** 1.3
light = normalize(np.array([0.55, -0.9, 1.1]))
diff = np.clip(nrm @ light, 0, 1)
# 柔和陰影
sh = np.ones(len(p)); st = np.full(len(p), 0.01); alive = np.ones(len(p), bool)
for _ in range(60):
    q = p + nrm * 0.004 + light * st[:, None]
    dd, _ = de(q)
    sh = np.where(alive, np.minimum(sh, 10 * dd / st), sh)
    st += np.clip(dd, 0.004, 0.08); alive &= (st < 2.5) & (dd > 1e-4)
sh = np.clip(sh, 0, 1)
fill = np.clip(nrm @ normalize(np.array([-0.8, 0.6, 0.2])), 0, 1)
rim = np.clip(1 + (nrm * dirs[hi]).sum(1), 0, 1) ** 3
# 軌道陷阱 → 漸層（深藍紫 → 洋紅 → 橘 → 金）
g = np.clip((trap - trap.min()) / (np.percentile(trap, 97) - trap.min() + 1e-9), 0, 1)
stops = np.array([[0.10, 0.12, 0.42], [0.42, 0.16, 0.66], [0.90, 0.25, 0.55], [1.00, 0.55, 0.20], [1.00, 0.86, 0.45]])
x = g * (len(stops) - 1); i0 = np.clip(x.astype(int), 0, len(stops) - 2); f = (x - i0)[:, None]
base = stops[i0] * (1 - f) + stops[i0 + 1] * f
shade = base * (0.18 + 1.05 * diff * sh)[:, None] * (0.35 + 0.65 * ao)[:, None] + base * 0.22 * fill[:, None] + np.array([0.55, 0.75, 1.0]) * 0.35 * rim[:, None] * ao[:, None]
spec = (np.clip((normalize(light - dirs[hi]) * nrm).sum(1), 0, 1) ** 40) * sh * 0.55
col[hi] = np.clip(shade + spec[:, None], 0, 1)
img = col.reshape(N, N, 3)
mask = hit.reshape(N, N)

# 背景：深色徑向漸層圓角方塊；碎形外圈加柔光
yy, xx = np.mgrid[0:N, 0:N] / N - 0.5
rad = np.sqrt(xx ** 2 + yy ** 2)
bg = np.stack([0.05 + 0.10 * (1 - rad), 0.05 + 0.06 * (1 - rad), 0.12 + 0.16 * (1 - rad)], -1)
glow = Image.fromarray((mask * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(N / 40))
glow = np.asarray(glow) / 255.0
bg = bg + glow[..., None] * np.array([0.35, 0.18, 0.55]) * 0.6
rgb = np.where(mask[..., None], img, bg)
rgb = (np.clip(rgb, 0, 1) ** (1 / 1.1) * 255).astype(np.uint8)
im = Image.fromarray(rgb).convert('RGBA')
corner = Image.new('L', (N, N), 0); ImageDraw.Draw(corner).rounded_rectangle([0, 0, N - 1, N - 1], radius=int(N * 0.18), fill=255)
im.putalpha(corner)
im.save(os.path.join(out, f'mandelhopper-icon-{N}.png'))
for s in (512, 256, 128, 64, 48, 32, 24):
    if s < N:
        small = im.resize((s, s), Image.LANCZOS)
        if s <= 48:  # 小尺寸加銳利度
            small = small.filter(ImageFilter.UnsharpMask(radius=1, percent=80, threshold=2))
        small.save(os.path.join(out, f'mandelhopper-icon-{s}.png'))
print('完成', out)
