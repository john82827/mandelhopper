# SPDX-License-Identifier: GPL-3.0-or-later
# Mandelhopper 元件 icon 產生器（24×24，GH 元件圖示）。
#  - 同一面板（類別）同一底色；分頁決定色系。
#  - 碎形公式：簡化的碎形特徵圖形；名稱有後綴（Mod 1、V3、4D、Abs…）時在下半部疊上 1～3 字（最多 5 字）的縮寫。
#  - Transform：運算本身的抽象符號（abs、add、fold、球面反轉、旋轉、縮放、dIFS 形狀…），後綴同上。
#  - Mandelhopper 分頁元件：功能的抽象圖示（光源、材質、霧、相機、出圖…）。
#  - 02 Clusters：兩個公式圖形左右並排。
# 用法：
#   python -X utf8 tools/Icons/make_icons.py sheet <inventory.tsv> <out.png> [--all]
import math, re, sys, csv, collections
from PIL import Image, ImageDraw, ImageFont

S = 96                     # 繪製解析度（輸出縮成 24）
W = (255, 255, 255, 255)
INK = (30, 30, 34, 255)

# ---------------------------------------------------------------- 底色（類別）
PANEL = {
    'Mandelhopper/00 Tools': (96, 104, 116),
    'Mandelhopper/03 Surface & Light': (196, 132, 30),
    'Mandelhopper/04 Scene & Settings': (32, 140, 132),
    'Mandelhopper/05 Render': (40, 98, 186),
    '02 Clusters': (120, 72, 160),
    'Mandelhopper Formulas/Mandelbulb A': (178, 52, 62),
    'Mandelhopper Formulas/Mandelbulb B': (196, 78, 58),
    'Mandelhopper Formulas/Bulb Variants': (200, 96, 120),
    'Mandelhopper Formulas/Mandelbox & Surf': (138, 82, 46),
    'Mandelhopper Formulas/Abox': (160, 112, 56),
    'Mandelhopper Formulas/Menger': (70, 120, 64),
    'Mandelhopper Formulas/Kleinian & DE': (46, 110, 150),
    'Mandelhopper Formulas/Algebra': (104, 76, 150),
    'Mandelhopper Formulas/dIFS': (58, 138, 108),
    'Mandelhopper Transforms/Abs & Add': (74, 84, 96),
    'Mandelhopper Transforms/Box Fold A': (92, 92, 70),
    'Mandelhopper Transforms/Box Fold B': (112, 98, 64),
    'Mandelhopper Transforms/Spherical': (64, 96, 128),
    'Mandelhopper Transforms/Rotation & Scale': (88, 76, 112),
    'Mandelhopper Transforms/Trig & Benesi': (118, 74, 96),
    'Mandelhopper Transforms/dIFS Transform A': (56, 112, 98),
    'Mandelhopper Transforms/dIFS Transform B': (66, 124, 84),
}

def canvas(bg):
    im = Image.new('RGBA', (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    d.rounded_rectangle([2, 2, S - 3, S - 3], radius=16, fill=bg + (255,))
    return im, d

LW = 7  # 線寬（96px 時；縮成 24px 約 1.75px）

# ---------------------------------------------------------------- 碎形圖形
def g_bulb(d, c=(48, 44), r=26):
    cx, cy = c
    d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=W)
    for k in range(8):
        a = k * math.pi / 4
        x, y = cx + math.cos(a) * r, cy + math.sin(a) * r
        d.ellipse([x - 8, y - 8, x + 8, y + 8], fill=W)
    d.ellipse([cx - 9, cy - 9, cx + 9, cy + 9], outline=INK, width=4)

def g_box(d, c=(48, 44), r=28):
    cx, cy = c
    d.rectangle([cx - r, cy - r, cx + r, cy + r], outline=W, width=LW)
    q = r // 2
    d.rectangle([cx - q, cy - q, cx + q, cy + q], fill=W)
    for sx in (-1, 1):
        for sy in (-1, 1):
            d.line([cx + sx * q, cy + sy * q, cx + sx * r, cy + sy * r], fill=W, width=4)

def g_menger(d, c=(48, 44), r=30):
    cx, cy = c; s = 2 * r / 3
    for i in range(3):
        for j in range(3):
            if i == 1 and j == 1: continue
            x0, y0 = cx - r + i * s, cy - r + j * s
            d.rectangle([x0 + 2, y0 + 2, x0 + s - 2, y0 + s - 2], fill=W)

def g_sierpinski(d, c=(48, 44), r=32):
    cx, cy = c
    p = [(cx, cy - r), (cx - r, cy + r * 0.8), (cx + r, cy + r * 0.8)]
    d.polygon(p, fill=W)
    m = [((p[0][0] + p[1][0]) / 2, (p[0][1] + p[1][1]) / 2), ((p[1][0] + p[2][0]) / 2, (p[1][1] + p[2][1]) / 2), ((p[0][0] + p[2][0]) / 2, (p[0][1] + p[2][1]) / 2)]
    d.polygon(m, fill=INK)

def g_kleinian(d, c=(48, 44), r=30):
    cx, cy = c
    d.ellipse([cx - r, cy - r, cx + r, cy + r], outline=W, width=LW)
    for (dx, dy, rr) in ((-12, -8, 10), (12, -8, 10), (0, 12, 10), (0, -2, 4)):
        d.ellipse([cx + dx - rr, cy + dy - rr, cx + dx + rr, cy + dy + rr], fill=W)

def g_pseudokleinian(d, c=(48, 44), r=30):
    cx, cy = c
    d.rectangle([cx - r, cy - r, cx + r, cy + r], outline=W, width=LW)
    for (dx, dy, rr) in ((-12, -10, 11), (12, -10, 11), (0, 12, 11)):
        d.ellipse([cx + dx - rr, cy + dy - rr, cx + dx + rr, cy + dy + rr], fill=W)

def g_surf(d, c=(48, 44), r=30):
    cx, cy = c
    for k, yy in enumerate((-16, 0, 16)):
        pts = [(cx - r + t, cy + yy + 8 * math.sin(t / 7 + k)) for t in range(0, 2 * r + 1, 4)]
        d.line(pts, fill=W, width=LW)

def g_abox(d, c=(48, 44), r=28):
    cx, cy = c
    d.rectangle([cx - r, cy - r, cx + r, cy + r], outline=W, width=LW)
    d.line([cx - r, cy + r, cx + r, cy - r], fill=W, width=LW)
    d.ellipse([cx - 9, cy - 9, cx + 9, cy + 9], fill=W)

def g_quaternion(d, c=(48, 44), r=28):
    cx, cy = c
    for a in (0, math.pi / 2):
        for s in (-1, 1):
            x, y = cx + s * math.cos(a) * r * 0.55, cy + s * math.sin(a) * r * 0.55
            d.ellipse([x - 14, y - 14, x + 14, y + 14], fill=W)
    d.ellipse([cx - 6, cy - 6, cx + 6, cy + 6], fill=INK)

def g_algebra(d, c=(48, 44), r=28):
    cx, cy = c
    d.ellipse([cx - r, cy - r, cx + r, cy + r], outline=W, width=LW)
    pts = [(cx + math.cos(t / 10) * (t / 3.2), cy + math.sin(t / 10) * (t / 3.2)) for t in range(0, 80)]
    d.line(pts, fill=W, width=5)

def g_ifs(d, c=(48, 44), r=30):
    cx, cy = c
    pts = [(cx + math.cos(k * math.pi / 3 - math.pi / 2) * r, cy + math.sin(k * math.pi / 3 - math.pi / 2) * r) for k in range(6)]
    d.polygon(pts, outline=W, width=LW)
    for p in pts:
        d.line([cx, cy, p[0], p[1]], fill=W, width=4)

def g_koch(d, c=(48, 44), r=30):
    cx, cy = c
    def seg(a, b, n):
        if n == 0: return [a, b]
        (x1, y1), (x2, y2) = a, b
        dx, dy = (x2 - x1) / 3, (y2 - y1) / 3
        p1 = (x1 + dx, y1 + dy); p3 = (x1 + 2 * dx, y1 + 2 * dy)
        p2 = (p1[0] + dx * 0.5 + dy * 0.866, p1[1] + dy * 0.5 - dx * 0.866)
        out = []
        for u, v in ((a, p1), (p1, p2), (p2, p3), (p3, b)):
            s = seg(u, v, n - 1); out += s[:-1]
        return out + [b]
    tri = [(cx, cy - r), (cx + r * 0.87, cy + r * 0.5), (cx - r * 0.87, cy + r * 0.5)]
    pts = []
    for i in range(3):
        pts += seg(tri[i], tri[(i + 1) % 3], 2)[:-1]
    d.polygon(pts, fill=W)

def g_spheres(d, c=(48, 44), r=30):
    cx, cy = c
    d.ellipse([cx - 16, cy - 16, cx + 16, cy + 16], fill=W)
    for k in range(6):
        a = k * math.pi / 3
        x, y = cx + math.cos(a) * 24, cy + math.sin(a) * 24
        d.ellipse([x - 7, y - 7, x + 7, y + 7], fill=W)

def g_knot(d, c=(48, 44), r=26):
    cx, cy = c
    pts = [(cx + r * (math.sin(t) + 2 * math.sin(2 * t)) / 3, cy + r * (math.cos(t) - 2 * math.cos(2 * t)) / 3) for t in [i / 40 * 2 * math.pi for i in range(41)]]
    d.line(pts, fill=W, width=LW)

def g_difs(d, c=(48, 44), r=28):
    cx, cy = c
    d.rectangle([cx - r, cy - 4, cx - 4, cy + r], fill=W)
    d.ellipse([cx + 2, cy - r, cx + r, cy - 2], fill=W)
    d.polygon([(cx + 2, cy + r), (cx + r, cy + r), (cx + r / 2 + 1, cy + 4)], fill=W)

def g_torus(d, c=(48, 44), r=30):
    cx, cy = c
    d.ellipse([cx - r, cy - r * 0.6, cx + r, cy + r * 0.6], outline=W, width=10)

def g_collatz(d, c=(48, 44), r=28):
    cx, cy = c
    pts = [(cx - r, cy + r), (cx - r / 2, cy - r / 3), (cx, cy + r / 3), (cx + r / 2, cy - r), (cx + r, cy)]
    d.line(pts, fill=W, width=LW)
    for p in pts: d.ellipse([p[0] - 6, p[1] - 6, p[0] + 6, p[1] + 6], fill=W)

FAMILIES = [  # (名稱開頭, 圖形) 長的在前
    ('Pseudo Kleinian', g_pseudokleinian), ('JosLeys-Kleinian', g_kleinian), ('Kaleidoscopic IFS', g_ifs), ('Mandalay KIFS', g_ifs),
    ('Box Fold Bulb', g_bulb), ('Box Fold 4D Bulb', g_bulb), ('Box Fold Quat', g_quaternion), ('Mandelbox', g_box), ('Mandalay Box', g_box),
    ('Generalized Fold Box', g_box), ('Fold Box', g_box), ('Amazing Surf', g_surf), ('Amazing IFS', g_ifs), ('Ifs', g_ifs), ('Koch IFS', g_koch),
    ('Kalisets', g_ifs), ('Mandelbulb', g_bulb), ('Mandelbar', g_bulb), ('Mandelnest', g_bulb), ('Mandeltorus', g_torus), ('Mandelcup', g_bulb),
    ('Msltoe', g_bulb), ('Riemann', g_bulb), ('Menger', g_menger), ('Sierpinski', g_sierpinski), ('Mix Pinski', g_sierpinski), ('Vicsek', g_menger),
    ('Abox', g_abox), ('Collatz', g_collatz), ('Koch', g_koch), ('Sphere Cluster', g_spheres), ('Spheretree', g_spheres), ('Knot', g_knot),
    ('Fold Cut Cube', g_box), ('Octahedron', g_ifs), ('T>DE', g_box), ('DIFS', g_difs), ('Quaternion', g_quaternion), ('Quick Dudley', g_quaternion),
    ('Benesi', g_algebra), ('Newton', g_algebra), ('Bristorbrot', g_algebra), ('Xenodreambuie', g_algebra), ('Coastalbrot', g_algebra),
    ('Hypercomplex', g_quaternion), ('Scator', g_algebra), ('Ides', g_algebra), ('IQ Bulb', g_bulb), ('Aexion', g_algebra), ('Buffalo', g_algebra),
    ('Lkmitch', g_algebra), ('Makin3D', g_algebra),
]

# ---------------------------------------------------------------- Transform 圖形
def t_abs(d):
    d.line([(20, 24), (48, 66), (76, 24)], fill=W, width=LW)

def t_add(d):
    d.line([(48, 20), (48, 72)], fill=W, width=LW + 2); d.line([(22, 46), (74, 46)], fill=W, width=LW + 2)

def t_absadd(d):
    d.line([(16, 26), (34, 62), (52, 26)], fill=W, width=LW - 1)
    d.line([(68, 30), (68, 62)], fill=W, width=LW - 1); d.line([(52, 46), (84, 46)], fill=W, width=LW - 1)

def t_cpixel(d):
    d.rectangle([20, 22, 50, 52], outline=W, width=5); d.ellipse([30, 32, 40, 42], fill=W)
    d.line([(68, 30), (68, 62)], fill=W, width=LW - 1); d.line([(52, 46), (84, 46)], fill=W, width=LW - 1)

def t_boxfold(d):
    d.rectangle([22, 22, 74, 70], outline=W, width=LW)
    d.line([(10, 46), (34, 46)], fill=W, width=5); d.polygon([(34, 38), (44, 46), (34, 54)], fill=W)
    d.line([(86, 46), (62, 46)], fill=W, width=5); d.polygon([(62, 38), (52, 46), (62, 54)], fill=W)

def t_fold(d):
    d.line([(18, 70), (48, 22), (78, 70)], fill=W, width=LW); d.line([(48, 22), (48, 70)], fill=W, width=3)

def t_spherical(d):
    d.ellipse([18, 16, 78, 76], outline=W, width=LW); d.ellipse([38, 36, 58, 56], fill=W)
    for a in range(4):
        t = a * math.pi / 2 + math.pi / 4
        d.line([(48 + math.cos(t) * 26, 46 + math.sin(t) * 26), (48 + math.cos(t) * 14, 46 + math.sin(t) * 14)], fill=W, width=4)

def t_invert(d):
    d.ellipse([18, 16, 78, 76], outline=W, width=LW); d.line([(30, 64), (66, 28)], fill=W, width=5); d.ellipse([60, 22, 72, 34], fill=W); d.ellipse([28, 56, 38, 66], fill=W)

def t_rotation(d):
    d.arc([18, 16, 78, 76], 30, 320, fill=W, width=LW); d.polygon([(72, 26), (82, 46), (60, 40)], fill=W)

def t_scale(d):
    d.rectangle([18, 40, 46, 70], outline=W, width=5); d.rectangle([30, 22, 78, 70], outline=W, width=LW)
    d.line([(46, 40), (70, 30)], fill=W, width=4)

def t_trig(d):
    pts = [(14 + t, 46 - 20 * math.sin(t / 11)) for t in range(0, 70, 2)]
    d.line(pts, fill=W, width=LW)

def t_benesi(d):
    d.ellipse([16, 20, 52, 56], outline=W, width=5); d.rectangle([46, 38, 80, 72], outline=W, width=5)
    d.line([(40, 60), (58, 34)], fill=W, width=4)

def t_difs(d):
    for x in (22, 48, 74):
        for y in (20, 46, 72):
            d.ellipse([x - 7, y - 7, x + 7, y + 7], fill=W)

TRANSFORMS = [  # (關鍵字, 圖形)
    ('Abs Add', t_absadd), ('Abs', t_abs), ('Add Cpixel', t_cpixel), ('Add', t_add), ('Spherical Invert', t_invert), ('Inverse', t_invert),
    ('Reciprocal', t_invert), ('Spherical', t_spherical), ('Rpow', t_spherical), ('R^Power', t_spherical), ('Box Fold', t_boxfold), ('Box', t_boxfold),
    ('Fold', t_fold), ('Rotation', t_rotation), ('Scale', t_scale), ('Surf', t_fold), ('Sin', t_trig), ('Smooth', t_trig), ('Benesi', t_benesi),
    ('Blockify', t_boxfold), ('DIFS', t_difs),
]

# ---------------------------------------------------------------- 後綴
WORD = {'mod': 'M', 'power': 'P', 'pow': 'P', 'pwr': 'P', 'smooth': 'Sm', 'multi': 'Mu', 'fast': 'F', 'kali': 'K', 'klein': 'Kl', 'chebyshev': 'Ch',
        'cross': 'X', 'julia': 'J', 'juliabulb': 'J', 'tetra': 'T', 'donut': 'Dn', 'sphere': 'Sp', 'abs': 'Abs', 'quat': 'Q', 'vary': 'Va',
        'variable': 'Va', 'atan2': 'At', 'lambda': 'λ', 'modulus': 'Md', 'eye': 'E', 'plus': '+', 'z': 'Z', 'iq': 'IQ', 'tails': 'Tl', 'sin': 'S',
        'cos': 'C', 'quadrat': 'Qd', 'full': 'F', 'torus': 'To', 'cup': 'Cu', 'nest': 'N', 'bar': 'B', 'prism': 'Pr', 'shape': '', 'shape2': '2',
        'octo': 'O', 'pyramid': 'Py', 'middle': 'Mi', 'polynomial': 'Pl', 'poly': 'Pl', 'fold': 'F', 'sponge': '', 'stdde': 'De', 'm3d': 'M3',
        'kosalos': 'Ko', 'bermarte': 'Be', 'pupuku': 'Pu', 'surf': 'Sf', 'menger': 'Mg', 'eiffie': 'Ei', 'icen1': 'Ic', 'ix': 'Ix', 'hun': 'Hu',
        'symmetrical': 'Sy', 'sym2': 'S2', 'sym3': 'S3', 'sym4': 'S4', 'toroidal': 'To', 'hobold': 'Ho', 'gen': 'G', 'xy': 'XY', 'conditional': 'C',
        'conditional2': 'C2', 'constant': 'C', 'cpixel': 'Cp', 'neg': '-', 'tglad': 'Tg', 'rec': 'R', 'scator': 'Sc', 'rotated': 'R', 'tile': 'Ti',
        'invert': 'I', 'norm': 'N', 'swap': 'Sw', 'axis': '', 'or': '/', 'and': '&', 'and2': '&'}

def suffix(rest):
    rest = rest.replace(':', ' ').replace('_', ' ')
    toks = [t for t in re.split(r'[\s\-–>]+', rest) if t]
    full = _suffix(toks, False)
    if len(full) <= 3: return full
    return _suffix(toks, True)[:5]  # 超過 3 字：文字詞只留首字母（數字、V幾、4D 保留）

def _suffix(toks, short):
    out = ''
    for t in toks:
        low = t.lower()
        if short and not re.search(r'\d', low) and low not in ('abs',):
            w = WORD.get(low, t[:1].upper())
            out += w[:1] if w else ''
            continue
        if short and low == 'abs': out += 'A'; continue
        m = re.fullmatch(r'v(\d+)', low)
        if m: out += 'V' + m.group(1); continue
        if re.fullmatch(r'\d+d', low): out += t.upper(); continue
        if re.fullmatch(r'\d+(\.\d+)?', low): out += low; continue
        m = re.fullmatch(r'(mod|pow|power|pwr|v)(\d+)', low)
        if m: out += WORD.get(m.group(1), m.group(1)[0].upper()) + m.group(2); continue
        if low in WORD: out += WORD[low]; continue
        out += t[:2].capitalize()
    return out

def split_name(name, table):
    base = name[2:] if name.startswith('T>') else name
    for key, fn in table:
        if base.lower().startswith(key.lower()):
            return fn, suffix(base[len(key):])
    return None, suffix(base)

def badge(im, text, bg):
    if not text: return
    d = ImageDraw.Draw(im)
    size = 40 if len(text) <= 2 else 34 if len(text) == 3 else 28
    f = ImageFont.truetype('C:/Windows/Fonts/arialbd.ttf', size)
    w = d.textlength(text, font=f)
    x0 = (S - w) / 2 - 5
    d.rounded_rectangle([x0, S - 46, x0 + w + 10, S - 5], radius=8, fill=(255, 255, 255, 235))
    d.text((S / 2, S - 25), text, font=f, fill=bg + (255,), anchor='mm')

# ---------------------------------------------------------------- Mandelhopper 分頁元件（依名稱關鍵字）
def m_light(d):
    d.ellipse([30, 16, 66, 52], fill=W); d.rectangle([40, 52, 56, 64], fill=W); d.line([(38, 70), (58, 70)], fill=W, width=5)

def m_sun(d):
    d.ellipse([34, 32, 62, 60], fill=W)
    for k in range(8):
        a = k * math.pi / 4; d.line([(48 + math.cos(a) * 20, 46 + math.sin(a) * 20), (48 + math.cos(a) * 32, 46 + math.sin(a) * 32)], fill=W, width=5)

def m_spot(d):
    d.polygon([(40, 16), (56, 16), (78, 74), (18, 74)], fill=W); d.rectangle([36, 12, 60, 22], fill=INK)

def m_material(d):
    d.ellipse([16, 14, 80, 78], fill=W); d.ellipse([28, 24, 46, 42], fill=(255, 255, 255, 255)); d.arc([16, 14, 80, 78], 20, 160, fill=INK, width=6)

def m_glass(d):
    d.polygon([(30, 16), (66, 16), (60, 76), (36, 76)], outline=W, width=LW); d.line([(38, 30), (36, 60)], fill=W, width=4)

def m_mirror(d):
    d.rectangle([20, 18, 76, 74], outline=W, width=LW); d.line([(30, 64), (66, 28)], fill=W, width=4); d.line([(42, 66), (66, 42)], fill=W, width=3)

def m_gradient(d):
    for i in range(10):
        v = int(60 + i * 19); d.rectangle([14 + i * 7, 30, 21 + i * 7, 62], fill=(v, v, v, 255))
    d.rectangle([14, 30, 84, 62], outline=W, width=4)

def m_texture(d):
    for i in range(4):
        for j in range(4):
            if (i + j) % 2 == 0: d.rectangle([16 + i * 16, 14 + j * 16, 32 + i * 16, 30 + j * 16], fill=W)
    d.rectangle([16, 14, 80, 78], outline=W, width=3)

def m_perlin(d):
    for k in range(3):
        pts = [(14 + t, 30 + k * 16 + 6 * math.sin(t / 5 + k) + 4 * math.sin(t / 2.3 + k * 2)) for t in range(0, 70, 2)]
        d.line(pts, fill=W, width=4)

def m_ao(d):
    d.ellipse([22, 14, 70, 62], fill=W); d.ellipse([16, 64, 80, 80], fill=(0, 0, 0, 110))

def m_fog(d):
    for k, y in enumerate((30, 46, 62)):
        d.line([(16 + k * 6, y), (80 - k * 4, y)], fill=W, width=6)

def m_cloud(d):
    for (x, y, r) in ((36, 50, 16), (54, 42, 20), (68, 54, 13), (26, 58, 10)):
        d.ellipse([x - r, y - r, x + r, y + r], fill=W)
    d.rectangle([24, 54, 72, 66], fill=W)

def m_camera(d):
    d.rounded_rectangle([14, 30, 72, 70], radius=6, fill=W); d.polygon([(72, 42), (86, 34), (86, 66), (72, 58)], fill=W); d.ellipse([30, 38, 54, 62], fill=INK)

def m_capture(d):
    m_camera(d); d.ellipse([60, 14, 82, 36], fill=(220, 40, 40, 255))

def m_eye(d):
    d.ellipse([12, 28, 84, 66], outline=W, width=LW); d.ellipse([36, 35, 60, 59], fill=W); d.ellipse([43, 42, 53, 52], fill=INK)

def m_sliders(d):
    for k, x in enumerate((26, 48, 70)):
        d.line([(x, 18), (x, 74)], fill=W, width=4); y = (30, 58, 40)[k]; d.rectangle([x - 8, y - 6, x + 8, y + 6], fill=W)

def m_doc(d):
    d.polygon([(24, 12), (60, 12), (74, 26), (74, 80), (24, 80)], fill=W); d.polygon([(60, 12), (74, 26), (60, 26)], fill=INK)
    for y in (40, 52, 64): d.line([(32, y), (66, y)], fill=INK, width=4)

def m_cube(d):
    d.polygon([(48, 14), (80, 30), (48, 46), (16, 30)], fill=W); d.polygon([(16, 30), (48, 46), (48, 80), (16, 64)], outline=W, width=5)
    d.polygon([(80, 30), (48, 46), (48, 80), (80, 64)], outline=W, width=5)

def m_film(d):
    d.rectangle([18, 16, 78, 78], outline=W, width=LW)
    for y in (24, 40, 56, 70): d.rectangle([22, y, 28, y + 6], fill=W); d.rectangle([68, y, 74, y + 6], fill=W)

def m_data(d):
    for k in range(4): d.rectangle([20, 18 + k * 15, 76, 28 + k * 15], fill=W if k % 2 == 0 else (255, 255, 255, 150))

def m_nebula(d):
    pts = [(48 + math.cos(t / 6) * t / 2.6, 46 + math.sin(t / 6) * t / 2.6) for t in range(0, 90)]
    d.line(pts, fill=W, width=4)
    for (x, y) in ((24, 24), (72, 30), (66, 70), (28, 68)): d.ellipse([x - 3, y - 3, x + 3, y + 3], fill=W)

def m_tools(d):
    d.line([(24, 72), (60, 36)], fill=W, width=10); d.ellipse([52, 14, 82, 44], outline=W, width=LW)

def m_boolean(d):
    d.ellipse([12, 22, 60, 70], outline=W, width=LW); d.ellipse([36, 22, 84, 70], outline=W, width=LW)

def m_hybrid(d):
    for k, y in enumerate((20, 40, 60)): d.rounded_rectangle([20, y, 76, y + 14], radius=4, fill=W if k != 1 else (255, 255, 255, 150))

def m_glow(d):
    for r, a in ((34, 70), (26, 120), (16, 255)): d.ellipse([48 - r, 46 - r, 48 + r, 46 + r], fill=(255, 255, 255, a))

def m_dof(d):
    d.ellipse([16, 30, 44, 58], fill=W); d.ellipse([54, 28, 84, 58], fill=(255, 255, 255, 110))

KEYWORDS = [  # Mandelhopper 分頁：關鍵字 → 圖形（依序比對）
    ('Nebula', m_nebula), ('Preview', m_eye), ('Viewport', m_eye), ('Capture Preset', m_sliders), ('Capture', m_capture), ('Camera', m_camera),
    ('View', m_camera), ('Lens', m_camera), ('Clip', m_camera), ('Fract', m_doc), ('Preset', m_sliders), ('Render Data', m_data), ('Volume', m_cube),
    ('Voxel', m_cube), ('Animation', m_film), ('Projection Light', m_spot), ('Spot', m_spot), ('Beam', m_spot), ('Light', m_light), ('GI', m_sun),
    ('Global Illumination', m_sun), ('Ambient Occlusion', m_ao), ('Transmission', m_glass), ('Interior', m_glass), ('Reflection', m_mirror),
    ('Gradient', m_gradient), ('Texture', m_texture), ('Perlin', m_perlin), ('Color', m_gradient), ('Coloring', m_gradient), ('Material', m_material),
    ('Specular', m_material), ('Surface', m_material), ('Rough', m_material), ('Iridescence', m_material), ('Luminosity', m_glow), ('Glow', m_glow),
    ('Cloud', m_cloud), ('Fog', m_fog), ('Scattering', m_fog), ('Depth of Field', m_dof), ('Boolean', m_boolean), ('Hybrid', m_hybrid),
    ('Primitive', m_cube), ('Field', m_cube), ('OpenCL', m_tools), ('', m_tools),
]

def icon(name, panel):
    bg = PANEL.get(panel, (90, 90, 90))
    im, d = canvas(bg)
    label = ''
    if panel.startswith('Mandelhopper Formulas'):
        fn, label = split_name(name, FAMILIES)
        (fn or g_algebra)(d, (48, 40 if label else 48), 26 if label else 30)
    elif panel.startswith('Mandelhopper Transforms'):
        fn, label = split_name(name, TRANSFORMS)
        (fn or t_add)(d)
    elif panel == '02 Clusters':
        parts = [p.strip() for p in name.split('+')]
        fns = [split_name(p, FAMILIES)[0] or split_name(p, TRANSFORMS)[0] for p in parts[:2]]
        sub = Image.new('RGBA', (S, S)); sd = ImageDraw.Draw(sub)
        for k, fn in enumerate(fns):
            if fn in [f for _, f in TRANSFORMS]:
                t = Image.new('RGBA', (S, S)); fn(ImageDraw.Draw(t)); t = t.resize((48, 48), Image.LANCZOS); im.alpha_composite(t, (2 + k * 46, 24))
            else:
                (fn or g_algebra)(d, (26 + k * 44, 46), 17)
        label = '+' if len(parts) == 2 else '+' + str(len(parts) - 1)
        if len(parts) > 2: label = str(len(parts))
        label = ''
    else:
        for key, fn in KEYWORDS:
            if key.lower() in name.lower(): fn(d); break
    badge(im, label, bg)
    return im.resize((24, 24), Image.LANCZOS), label

def sheet(rows, out, per_panel=5):
    groups = collections.OrderedDict()
    for panel, name in rows: groups.setdefault(panel, []).append(name)
    picks = [(p, n) for p, names in groups.items() for n in (names if per_panel <= 0 else names[:per_panel])]
    cols = 6; cw, ch = 330, 120
    H = ((len(picks) + cols - 1) // cols) * ch + 20
    im = Image.new('RGB', (cols * cw, H), (246, 246, 246))
    d = ImageDraw.Draw(im)
    f = ImageFont.truetype('C:/Windows/Fonts/msjh.ttc', 15); fs = ImageFont.truetype('C:/Windows/Fonts/msjh.ttc', 12)
    for i, (panel, name) in enumerate(picks):
        x, y = (i % cols) * cw + 10, (i // cols) * ch + 10
        ic, label = icon(name, panel)
        im.paste(ic.resize((72, 72), Image.NEAREST), (x, y + 4), ic.resize((72, 72), Image.NEAREST))
        im.paste(ic, (x + 82, y + 4), ic)
        d.text((x + 82, y + 34), name[:30], font=f, fill=(20, 20, 20))
        d.text((x + 82, y + 56), panel.replace('Mandelhopper ', '')[:34], font=fs, fill=(110, 110, 110))
        if label: d.text((x + 82, y + 74), '後綴：' + label, font=fs, fill=(150, 60, 60))
    im.save(out)
    return len(picks)

if __name__ == '__main__':
    inv = sys.argv[2]
    rows = []
    for r in list(csv.reader(open(inv, encoding='utf-8'), delimiter='\t'))[1:]:
        kind, sub, exp, name = r[0], r[1], r[2], r[3]
        if exp == 'hidden': continue
        if sub.startswith('Mandelhopper/') or sub.startswith('Mandelhopper Formulas') or sub.startswith('Mandelhopper Transforms') or sub == '02 Clusters':
            rows.append((sub, name))
    order = list(PANEL)
    rows.sort(key=lambda t: (order.index(t[0]) if t[0] in order else 99, t[1]))
    if sys.argv[1] == 'sheet':
        n = sheet(rows, sys.argv[3], 0 if '--all' in sys.argv else 5)
        print('icons', n)

# 共用同一圖形的家族：固定簡寫放在後綴前（基本款 Mandelbulb／Mandelbox／Menger／Sierpinski 等不加）
FAMILY_TAG = {'Mandelbar': 'BAR', 'Mandelnest': 'NST', 'Mandelcup': 'CUP', 'Msltoe': 'MS', 'Riemann': 'RM', 'IQ Bulb': 'IQ', 'Box Fold Bulb': 'BF',
              'Box Fold 4D Bulb': 'BF4', 'Box Fold Quat': 'BFQ', 'Mandalay Box': 'MLB', 'Generalized Fold Box': 'GFB', 'Fold Box': 'FB', 'Fold Cut Cube': 'FCC',
              'T>DE': 'DE', 'Amazing IFS': 'AIF', 'Ifs': 'IFS', 'Kalisets': 'KS', 'Mandalay KIFS': 'MLK', 'Octahedron': 'OCT', 'Mix Pinski': 'MIX',
              'Vicsek': 'VIC', 'Quick Dudley': 'QD', 'Hypercomplex': 'HC', 'Benesi': 'BN', 'Newton': 'NW', 'Bristorbrot': 'BR', 'Xenodreambuie': 'XD',
              'Coastalbrot': 'CB', 'Scator': 'SC', 'Ides': 'ID', 'Aexion': 'AX', 'Buffalo': 'BU', 'Lkmitch': 'LK', 'Makin3D': 'MK', 'Spheretree': 'ST',
              'Koch IFS': 'KI', 'JosLeys-Kleinian': '', 'Pseudo Kleinian': ''}

def split_name(name, table, _orig=split_name):
    fn, label = _orig(name, table)
    if table is FAMILIES:
        base = name
        for key, f in table:
            if base.lower().startswith(key.lower()):
                tag = FAMILY_TAG.get(key, '')
                if tag:
                    room = 5 - len(tag)
                    label = ''.join(ch for ch in label if not ch.islower()) if len(label) > room else label
                    while len(label) > room and any(ch.isalpha() for ch in label):
                        i = next(i for i, ch in enumerate(label) if ch.isalpha()); label = label[:i] + label[i + 1:]
                    label = tag + label[:room]
                break
    return fn, label
