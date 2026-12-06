# SPDX-License-Identifier: GPL-3.0-or-later
# Mandelhopper icon 第二版（使用者回饋 2026-12-02）：
#  - 每個 icon 都不同（24px 像素雜湊檢查，重複時自動加區別）。
#  - Mandelhopper 分頁元件逐一依字面意思設計：主圖 ＋ 必要時右下角深色小方塊裡的輔助圖（設定＝滑桿、載入＝箭頭進、匯出＝箭頭出…）。
#  - 後綴（下標）：24px 直接以 3×5 點陣字繪製，高度 5px（主圖樣的 1/4），深色底、亮黃字，不用白色。
# 用法：python -X utf8 tools/Icons/icons.py sheet <inventory.tsv> <out.png> [--all]
#       python -X utf8 tools/Icons/icons.py export <inventory.tsv> <folder>
import importlib.util, math, sys, csv, collections, hashlib, pathlib
from PIL import Image, ImageDraw, ImageFont

_spec = importlib.util.spec_from_file_location('mk', str(pathlib.Path(__file__).with_name('make_icons.py')))
mk = importlib.util.module_from_spec(_spec); _spec.loader.exec_module(mk)
S, W, INK, LW, PANEL = mk.S, mk.W, mk.INK, mk.LW, mk.PANEL
DARK = (24, 24, 30, 255)
TEXT = (255, 214, 64, 255)

# ---------------------------------------------------------------- 3×5 點陣字
FONT = {
 '0': '111101101101111', '1': '010110010010111', '2': '111001111100111', '3': '111001111001111', '4': '101101111001001',
 '5': '111100111001111', '6': '111100111101111', '7': '111001010010010', '8': '111101111101111', '9': '111101111001111',
 'A': '010101111101101', 'B': '110101110101110', 'C': '011100100100011', 'D': '110101101101110', 'E': '111100110100111',
 'F': '111100110100100', 'G': '011100101101011', 'H': '101101111101101', 'I': '111010010010111', 'J': '001001001101010',
 'K': '101101110101101', 'L': '100100100100111', 'M': '101111111101101', 'N': '101111111111101', 'O': '010101101101010',
 'P': '110101110100100', 'Q': '010101101110011', 'R': '110101110101101', 'S': '011100010001110', 'T': '111010010010010',
 'U': '101101101101111', 'V': '101101101101010', 'W': '101101111111101', 'X': '101101010101101', 'Y': '101101010010010',
 'Z': '111001010100111', '+': '000010111010000', '-': '000000111000000', '&': '010101010101011', '/': '001001010100100',
 '.': '000000000000010', '^': '010101000000000',
}

def badge24(im, text):
    """24px 圖右下：5px 高的點陣字（主圖樣約 1/4 高），深色底。"""
    text = ''.join(ch for ch in text.upper().replace('Λ', 'L') if ch in FONT)[:5]
    if not text: return
    w = len(text) * 4 - 1
    x0 = (24 - (w + 2)) // 2; y0 = 24 - 8
    d = ImageDraw.Draw(im)
    d.rectangle([x0, y0, x0 + w + 1, y0 + 6], fill=DARK)
    for i, ch in enumerate(text):
        bits = FONT[ch]
        for k, b in enumerate(bits):
            if b == '1':
                d.point((x0 + 1 + i * 4 + k % 3, y0 + 1 + k // 3), fill=TEXT)

# ---------------------------------------------------------------- 基本筆畫（96px 畫布）
def C(d, x, y, r, fill=W, outline=None, width=LW):
    d.ellipse([x - r, y - r, x + r, y + r], fill=fill, outline=outline, width=width if outline else 0)

def arrow(d, x1, y1, x2, y2, width=6, head=12, fill=W):
    d.line([(x1, y1), (x2, y2)], fill=fill, width=width)
    a = math.atan2(y2 - y1, x2 - x1)
    p = [(x2, y2), (x2 - head * math.cos(a - 0.5), y2 - head * math.sin(a - 0.5)), (x2 - head * math.cos(a + 0.5), y2 - head * math.sin(a + 0.5))]
    d.polygon(p, fill=fill)

def bulb(d, x=48, y=40, r=20):
    C(d, x, y, r); d.rectangle([x - r * 0.45, y + r * 0.8, x + r * 0.45, y + r * 1.35], fill=W); d.line([(x - r * 0.45, y + r * 1.55), (x + r * 0.45, y + r * 1.55)], fill=W, width=5)

def sphere(d, x=48, y=46, r=30, hi=True):
    C(d, x, y, r);
    if hi: C(d, x - r * 0.35, y - r * 0.35, r * 0.22, fill=(255, 255, 255, 255))
    d.arc([x - r, y - r, x + r, y + r], 20, 160, fill=(0, 0, 0, 90), width=8)

def doc(d, x0=22, y0=12, w=46, h=64):
    d.polygon([(x0, y0), (x0 + w - 14, y0), (x0 + w, y0 + 14), (x0 + w, y0 + h), (x0, y0 + h)], fill=W)
    d.polygon([(x0 + w - 14, y0), (x0 + w, y0 + 14), (x0 + w - 14, y0 + 14)], fill=(0, 0, 0, 120))
    for k in range(3): d.line([(x0 + 8, y0 + 26 + k * 11), (x0 + w - 8, y0 + 26 + k * 11)], fill=(0, 0, 0, 150), width=4)

def table(d, x0=16, y0=18, w=64, h=56):
    d.rectangle([x0, y0, x0 + w, y0 + h], outline=W, width=5)
    for k in range(1, 4): d.line([(x0, y0 + k * h / 4), (x0 + w, y0 + k * h / 4)], fill=W, width=3)
    d.line([(x0 + w / 2, y0), (x0 + w / 2, y0 + h)], fill=W, width=3)

def cube(d, x=48, y=46, r=30, fill=False):
    top = [(x, y - r), (x + r, y - r / 2), (x, y), (x - r, y - r / 2)]
    d.polygon(top, fill=W)
    d.polygon([(x - r, y - r / 2), (x, y), (x, y + r), (x - r, y + r / 2)], fill=(255, 255, 255, 200) if fill else None, outline=W, width=5)
    d.polygon([(x + r, y - r / 2), (x, y), (x, y + r), (x + r, y + r / 2)], fill=(255, 255, 255, 140) if fill else None, outline=W, width=5)

def camera(d, x0=12, y0=30, w=56, h=40):
    d.rounded_rectangle([x0, y0, x0 + w, y0 + h], radius=6, fill=W); d.polygon([(x0 + w, y0 + 12), (x0 + w + 16, y0 + 4), (x0 + w + 16, y0 + h - 4), (x0 + w, y0 + h - 12)], fill=W)
    C(d, x0 + w / 2, y0 + h / 2, 12, fill=INK)

def eye(d, cx=48, cy=46):
    d.ellipse([cx - 36, cy - 20, cx + 36, cy + 20], outline=W, width=LW); C(d, cx, cy, 12); C(d, cx, cy, 5, fill=INK)

def sliders(d):
    for k, x in enumerate((26, 48, 70)):
        d.line([(x, 18), (x, 76)], fill=W, width=4); y = (30, 60, 42)[k]; d.rectangle([x - 9, y - 6, x + 9, y + 6], fill=W)

def cloud(d, ox=0, oy=0, s=1.0):
    for (x, y, r) in ((36, 52, 16), (54, 42, 20), (70, 54, 13), (26, 60, 10)):
        C(d, ox + x * s, oy + y * s, r * s)
    d.rectangle([ox + 24 * s, oy + 56 * s, ox + 72 * s, oy + 67 * s], fill=W)

def fog(d, n=3, y0=30):
    for k in range(n): d.line([(16 + k * 6, y0 + k * 16), (80 - k * 4, y0 + k * 16)], fill=W, width=6)

def film(d):
    d.rectangle([16, 14, 80, 80], outline=W, width=LW)
    for y in (22, 38, 54, 68): d.rectangle([21, y, 28, y + 6], fill=W); d.rectangle([68, y, 75, y + 6], fill=W)

def orbit(d, cx=48, cy=48):
    d.ellipse([12, 28, 84, 68], outline=W, width=5)
    for t in (0.3, 1.7, 3.6, 5.0): C(d, cx + 36 * math.cos(t), cy + 20 * math.sin(t), 6)

def swatches(d):
    for k, (x, y) in enumerate(((16, 16), (50, 16), (16, 50), (50, 50))):
        d.rounded_rectangle([x, y, x + 30, y + 30], radius=5, fill=(255, 255, 255, (255, 200, 150, 100)[k]))

def nebula(d):
    pts = [(48 + math.cos(t / 6) * t / 2.6, 46 + math.sin(t / 6) * t / 2.6) for t in range(0, 90)]
    d.line(pts, fill=W, width=4)
    for (x, y) in ((24, 24), (72, 30), (66, 70), (28, 68)): C(d, x, y, 3)

# ---------------------------------------------------------------- 角落輔助圖（44px 深色方塊內，畫在 96 畫布再縮小）
def c_slider(d):
    for k, x in enumerate((26, 48, 70)):
        d.line([(x, 14), (x, 82)], fill=W, width=8); y = (30, 62, 44)[k]; d.rectangle([x - 12, y - 9, x + 12, y + 9], fill=W)
def c_in(d): arrow(d, 14, 48, 70, 48, width=14, head=30); d.line([(80, 14), (80, 82)], fill=W, width=12)
def c_out(d): arrow(d, 26, 48, 84, 48, width=14, head=30); d.line([(14, 14), (14, 82)], fill=W, width=12)
def c_plug(d): d.rectangle([30, 34, 66, 66], fill=W); d.line([(38, 14), (38, 34)], fill=W, width=10); d.line([(58, 14), (58, 34)], fill=W, width=10); d.line([(48, 66), (48, 86)], fill=W, width=10)
def c_lens(d): C(d, 40, 40, 24, fill=None, outline=W, width=12); d.line([(58, 58), (84, 84)], fill=W, width=14)
def c_dropper(d): d.line([(20, 80), (60, 40)], fill=W, width=12); d.ellipse([54, 14, 84, 44], fill=W)
def c_rec(d): C(d, 48, 48, 30, fill=(235, 50, 50, 255))
def c_cube(d): cube(d, 48, 52, 32)
def c_bulb(d): bulb(d, 48, 36, 24)
def c_sun(d):
    C(d, 48, 48, 18)
    for k in range(8):
        a = k * math.pi / 4; d.line([(48 + math.cos(a) * 26, 48 + math.sin(a) * 26), (48 + math.cos(a) * 40, 48 + math.sin(a) * 40)], fill=W, width=8)
def c_dots(d):
    for (x, y) in ((24, 24), (60, 30), (34, 62), (70, 70), (50, 48)): C(d, x, y, 9)
def c_noise(d):
    for k in range(3):
        d.line([(10 + t, 26 + k * 22 + 8 * math.sin(t / 5 + k) + 5 * math.sin(t / 2 + k)) for t in range(0, 78, 3)], fill=W, width=8)
def c_info(d): C(d, 48, 22, 9); d.rectangle([40, 38, 56, 82], fill=W)
def c_tag(d): d.polygon([(14, 30), (56, 30), (82, 50), (56, 70), (14, 70)], fill=W); C(d, 30, 50, 7, fill=INK)
def c_question(d): d.arc([24, 10, 72, 56], 180, 90, fill=W, width=12); d.line([(48, 56), (48, 66)], fill=W, width=12); C(d, 48, 82, 7)
def c_disk(d): d.rectangle([14, 14, 82, 82], fill=W); d.rectangle([28, 14, 66, 38], fill=INK); d.rectangle([26, 54, 70, 82], fill=(0, 0, 0, 120))
def c_grid(d):
    for i in range(3):
        for j in range(3): d.rectangle([12 + i * 26, 12 + j * 26, 32 + i * 26, 32 + j * 26], fill=W)
def c_hammer(d): d.rectangle([20, 16, 76, 38], fill=W); d.line([(48, 38), (48, 84)], fill=W, width=14)
def c_pencil(d): d.polygon([(18, 78), (24, 58), (66, 16), (82, 32), (40, 74)], fill=W)
def c_gh(d):
    pts = [(48 + 34 * math.cos(k * math.pi / 3), 48 + 34 * math.sin(k * math.pi / 3)) for k in range(6)]
    d.polygon(pts, outline=W, width=10)
def c_sync(d): d.arc([16, 16, 80, 80], 200, 340, fill=W, width=10); d.arc([16, 16, 80, 80], 20, 160, fill=W, width=10); d.polygon([(80, 30), (84, 52), (64, 44)], fill=W); d.polygon([(16, 66), (12, 44), (32, 52)], fill=W)
def c_bolt(d): d.polygon([(54, 8), (22, 54), (46, 54), (38, 88), (74, 38), (50, 38)], fill=W)
def c_star(d):
    pts = []
    for k in range(10):
        r = 38 if k % 2 == 0 else 16; a = -math.pi / 2 + k * math.pi / 5; pts.append((48 + r * math.cos(a), 48 + r * math.sin(a)))
    d.polygon(pts, fill=W)
def c_list(d):
    for y in (20, 44, 68): C(d, 18, y, 7); d.line([(34, y), (84, y)], fill=W, width=10)
def c_dice(d): d.rounded_rectangle([14, 14, 82, 82], radius=12, fill=W); [C(d, x, y, 7, fill=INK) for (x, y) in ((32, 32), (64, 64), (48, 48), (64, 32), (32, 64))]

# ---------------------------------------------------------------- Mandelhopper 分頁：名稱 → (主圖, 角落)
def r(main, corner=None): return (main, corner)

def p_primitive(d): C(d, 34, 56, 18); d.rectangle([48, 18, 80, 50], fill=W); d.polygon([(52, 80), (66, 56), (80, 80)], fill=W)
def p_boolean(d): C(d, 34, 46, 24, fill=None, outline=W); C(d, 62, 46, 24, fill=None, outline=W); d.chord([38, 22, 86, 70], 120, 240, fill=W)
def p_repeat(d):
    for i in range(3):
        for j in range(3): cube(d, 22 + i * 26, 24 + j * 24, 10)
def p_limits(d):
    for k in range(0, 72, 12): d.line([(12 + k, 12), (18 + k, 12)], fill=W, width=4); d.line([(12 + k, 84), (18 + k, 84)], fill=W, width=4); d.line([(12, 12 + k), (12, 18 + k)], fill=W, width=4); d.line([(84, 12 + k), (84, 18 + k)], fill=W, width=4)
    mk.g_bulb(d, (48, 48), 22); d.rectangle([12, 54, 84, 84], fill=(0, 0, 0, 0))
def p_limits2(d):
    p_limits(d)
def p_hybrid9(d):
    for i in range(3):
        for j in range(3): d.rounded_rectangle([16 + i * 22, 16 + j * 22, 34 + i * 22, 34 + j * 22], radius=4, fill=W if (i + j) % 2 == 0 else (255, 255, 255, 130))
def p_slot(d): d.rounded_rectangle([14, 34, 82, 60], radius=6, outline=W, width=LW); arrow(d, 48, 10, 48, 44, width=6)
def p_progress(d): d.rounded_rectangle([12, 38, 84, 58], radius=8, outline=W, width=5); d.rounded_rectangle([16, 42, 58, 54], radius=5, fill=W)
def p_formula_src(d):
    f = ImageFont.truetype('C:/Windows/Fonts/timesbi.ttf', 54); d.text((48, 44), 'f', font=f, fill=W, anchor='mm'); d.arc([14, 14, 82, 82], 110, 250, fill=W, width=6); d.arc([14, 14, 82, 82], -70, 70, fill=W, width=6)
def p_delta(d): d.polygon([(48, 14), (84, 78), (12, 78)], outline=W, width=LW); C(d, 48, 56, 8)
def p_linear_offset(d): d.line([(10, 70), (86, 26)], fill=W, width=6); arrow(d, 30, 70, 30, 44, width=5); d.line([(10, 52), (86, 8)], fill=(255, 255, 255, 140), width=4)
def p_seed(d):
    for i in range(3):
        for j in range(3): C(d, 22 + i * 26, 22 + j * 26, 7 if (i, j) != (1, 1) else 11)
def p_global_folds(d): d.line([(14, 70), (48, 22), (82, 70)], fill=W, width=LW); d.ellipse([24, 52, 72, 80], outline=W, width=4)
def p_distance_modes(d): orbit(d); d.line([(20, 20), (76, 20)], fill=W, width=4); d.line([(20, 14), (20, 26)], fill=W, width=4); d.line([(76, 14), (76, 26)], fill=W, width=4)
def p_water(d):
    for k in range(3): d.line([(10 + t, 32 + k * 18 + 7 * math.sin(t / 8 + k)) for t in range(0, 78, 2)], fill=W, width=6)
def p_transform(d):
    arrow(d, 48, 48, 48, 12); arrow(d, 48, 48, 48, 84); arrow(d, 48, 48, 12, 48); arrow(d, 48, 48, 84, 48); C(d, 48, 48, 8, fill=INK)
def p_orbit_info(d): orbit(d)
def p_material_id(d): orbit(d)

def p_sun_dir(d):
    C(d, 26, 26, 14)
    for k in range(3): arrow(d, 34 + k * 14, 50 - k * 14 + 14, 70 + k * 6, 86 - k * 22 + 0, width=5, head=10)
def p_point(d): bulb(d)
def p_spot(d): d.polygon([(40, 14), (56, 14), (80, 80), (16, 80)], fill=(255, 255, 255, 180)); d.rectangle([36, 10, 60, 22], fill=W)
def p_projector(d):
    d.rectangle([10, 34, 36, 58], fill=W); d.polygon([(36, 38), (86, 18), (86, 76), (36, 54)], fill=(255, 255, 255, 120))
    for (x, y) in ((62, 36), (74, 50), (64, 60)): d.rectangle([x - 5, y - 5, x + 5, y + 5], fill=W)
def p_beam(d): C(d, 18, 48, 10); d.line([(18, 48), (88, 48)], fill=W, width=8); d.line([(18, 48), (88, 36)], fill=(255, 255, 255, 110), width=4); d.line([(18, 48), (88, 60)], fill=(255, 255, 255, 110), width=4)
def p_aux(d): bulb(d, 26, 34, 12); bulb(d, 50, 54, 12); bulb(d, 74, 30, 12)
def p_aux_dir(d): C(d, 22, 22, 10); [arrow(d, 20 + k * 22, 44, 34 + k * 22, 80, width=4, head=9) for k in range(3)]
def p_random(d):
    import random; rnd = random.Random(3)
    for _ in range(9): x, y = rnd.randint(14, 82), rnd.randint(14, 82); C(d, x, y, rnd.choice((3, 5, 7)))
def p_trap_lights(d): orbit(d); bulb(d, 48, 22, 10)
def p_lighting(d): C(d, 30, 34, 14); [d.line([(30 + math.cos(a) * 18, 34 + math.sin(a) * 18), (30 + math.cos(a) * 26, 34 + math.sin(a) * 26)], fill=W, width=4) for a in [k * math.pi / 4 for k in range(8)]]; bulb(d, 66, 50, 14)
def p_gi(d): sphere(d, 32, 58, 20, False); d.rectangle([10, 80, 86, 84], fill=W); arrow(d, 20, 14, 46, 40, width=4); arrow(d, 50, 40, 74, 18, width=4); arrow(d, 76, 22, 80, 74, width=4)
def p_material(d): sphere(d)
def p_surface(d): sphere(d, hi=False); d.chord([18, 16, 78, 76], 90, 270, fill=(255, 255, 255, 120))
def p_plastic(d): sphere(d, hi=False); C(d, 36, 34, 7, fill=INK); C(d, 36, 34, 4)
def p_metallic(d):
    sphere(d, hi=False)
    for k, y in enumerate((30, 44, 58)): d.line([(22, y), (74, y)], fill=(0, 0, 0, 110 - k * 30), width=6)
def p_rough(d):
    pts = [(48 + (30 + (4 if k % 2 else -3)) * math.cos(k * math.pi / 12), 46 + (30 + (4 if k % 2 else -3)) * math.sin(k * math.pi / 12)) for k in range(24)]
    d.polygon(pts, fill=W)
def p_luminosity(d):
    C(d, 48, 48, 20)
    for k in range(12): a = k * math.pi / 6; d.line([(48 + math.cos(a) * 26, 48 + math.sin(a) * 26), (48 + math.cos(a) * 38, 48 + math.sin(a) * 38)], fill=W, width=4)
def p_reflection(d): d.line([(12, 74), (84, 74)], fill=W, width=LW); arrow(d, 16, 16, 48, 70, width=5); arrow(d, 48, 70, 80, 16, width=5)
def p_reflection_color(d): p_reflection(d); d.rectangle([60, 46, 80, 64], fill=(255, 255, 255, 170))
def p_scene_reflections(d): C(d, 28, 52, 16); C(d, 68, 52, 16); arrow(d, 44, 46, 52, 46, width=4, head=8); arrow(d, 52, 58, 44, 58, width=4, head=8)
def p_glass(d): d.polygon([(30, 14), (66, 14), (60, 80), (36, 80)], outline=W, width=LW); d.line([(10, 30), (40, 44), (58, 64), (88, 74)], fill=W, width=4)
def p_glass_sampling(d): d.polygon([(30, 14), (66, 14), (60, 80), (36, 80)], outline=W, width=LW); [C(d, x, y, 4) for (x, y) in ((42, 30), (54, 40), (46, 54), (52, 66))]
def p_interior(d): d.polygon([(30, 14), (66, 14), (60, 80), (36, 80)], outline=W, width=LW); d.polygon([(34, 46), (62, 46), (60, 78), (37, 78)], fill=(255, 255, 255, 170))
def p_iridescence(d):
    for k, a in enumerate((255, 200, 150, 110)): d.arc([12 + k * 9, 20 + k * 9, 84 - k * 9, 92 - k * 9], 180, 360, fill=(255, 255, 255, a), width=7)
def p_gradient_layer(d): mk.m_gradient(d)
def p_texture_layer(d): mk.m_texture(d)
def p_tex_fractal(d):
    mk.m_texture(d); d.rectangle([48, 46, 80, 78], fill=INK)
    for i in range(2):
        for j in range(2):
            if (i + j) % 2 == 0: d.rectangle([48 + i * 16, 46 + j * 16, 64 + i * 16, 62 + j * 16], fill=W)
def p_perlin(d): mk.m_perlin(d)
def p_extra_initial(d): swatches(d); arrow(d, 6, 88, 30, 64, width=5)
def p_extra_orbit(d): swatches(d); C(d, 48, 48, 18, fill=None, outline=INK, width=6)
def p_extra_xyz(d): swatches(d); arrow(d, 20, 78, 20, 20, width=5, fill=INK); arrow(d, 20, 78, 80, 78, width=5, fill=INK)
def p_extra_curves(d): d.rectangle([12, 12, 84, 84], outline=W, width=4); d.line([(14, 80), (34, 64), (52, 36), (82, 18)], fill=W, width=6)
def p_extra_iteration(d): swatches(d); f = ImageFont.truetype('C:/Windows/Fonts/arialbd.ttf', 30); d.text((48, 48), 'n', font=f, fill=INK, anchor='mm')
def p_extra_assembly(d):
    for k in range(3): d.rounded_rectangle([14 + k * 8, 14 + k * 20, 70 + k * 8, 34 + k * 20], radius=5, fill=(255, 255, 255, 255 - k * 60))
def p_hybrid_weights(d):
    for k, h in enumerate((50, 30, 64, 20)): d.rectangle([14 + k * 18, 82 - h, 28 + k * 18, 82], fill=W)
def p_ao_fast(d): sphere(d, 48, 38, 24, False); d.ellipse([16, 64, 80, 80], fill=(0, 0, 0, 120))
def p_ao_ss(d): d.rectangle([10, 12, 86, 84], outline=W, width=4); sphere(d, 48, 42, 20, False); d.ellipse([22, 62, 74, 76], fill=(0, 0, 0, 120))
def p_ao_rays(d):
    sphere(d, 48, 56, 18, False)
    for k in range(7): a = math.pi + k * math.pi / 6; d.line([(48 + math.cos(a) * 22, 56 + math.sin(a) * 22), (48 + math.cos(a) * 40, 56 + math.sin(a) * 40)], fill=W, width=4)
def p_scene_materials(d): C(d, 26, 58, 14); C(d, 50, 40, 16); C(d, 72, 60, 13)
def p_material_settings(d): sphere(d, 40, 50, 26); d.rectangle([66, 20, 84, 76], fill=(255, 255, 255, 150))

def p_fog_dist(d): fog(d, 3, 28); arrow(d, 12, 80, 84, 80, width=4, head=9)
def p_fog_basic(d): fog(d, 3, 30)
def p_fog_iter(d): fog(d, 2, 24); f = ImageFont.truetype('C:/Windows/Fonts/arialbd.ttf', 30); d.text((48, 68), 'n', font=f, fill=W, anchor='mm')
def p_fog_sampling(d): fog(d, 3, 30); [C(d, x, 46 + (k % 2) * 16 - 8, 4, fill=INK) for k, x in enumerate((26, 42, 58, 74))]
def p_scatter(d): fog(d, 3, 30); d.polygon([(10, 10), (22, 10), (70, 84), (50, 84)], fill=(255, 255, 255, 130))
def p_cloud(d): cloud(d)
def p_cloud_volume(d): cloud(d, 6, 6, 0.8); d.rectangle([10, 10, 86, 86], outline=W, width=4)
def p_cloud_field(d): cloud(d, 0, -6, 0.9); [d.line([(16 + t, 80 + 3 * math.sin(t / 3)) for t in range(0, 64, 2)], fill=W, width=3)]
def p_chromatic(d): C(d, 40, 44, 22, fill=(255, 90, 90, 200)); C(d, 56, 44, 22, fill=(90, 160, 255, 200)); C(d, 48, 58, 22, fill=(120, 255, 120, 160))
def p_glow(d): mk.m_glow(d)
def p_hdr_blur(d):
    for k, a in enumerate((50, 90, 150)): d.rounded_rectangle([10 + k * 6, 30 + k * 6, 86 - k * 6, 66 - k * 6], radius=14, fill=(255, 255, 255, a))
    d.rectangle([30, 44, 66, 52], fill=W)
def p_background(d): d.rectangle([10, 16, 86, 80], outline=W, width=5); d.polygon([(14, 76), (38, 44), (54, 62), (66, 50), (82, 76)], fill=W); C(d, 68, 32, 7)
def p_envmap(d): C(d, 48, 48, 32, fill=None, outline=W, width=5); d.ellipse([16, 36, 80, 60], outline=W, width=3); d.line([(48, 16), (48, 80)], fill=W, width=3); d.ellipse([34, 16, 62, 80], outline=W, width=3)
def p_adjust(d): C(d, 48, 48, 30, fill=None, outline=W, width=5); d.pieslice([18, 18, 78, 78], 90, 270, fill=W)
def p_effects(d): c_star(d)
def p_aa(d):
    for k in range(4): d.rectangle([12 + k * 12, 70 - k * 12, 24 + k * 12, 82 - k * 12], fill=(255, 255, 255, 130))
    d.line([(52, 82), (86, 34)], fill=W, width=7)
def p_stereo(d): C(d, 34, 48, 20, fill=(255, 90, 90, 220)); C(d, 62, 48, 20, fill=(90, 230, 230, 200))
def p_dof(d): mk.m_dof(d); d.line([(10, 76), (86, 76)], fill=W, width=3); d.line([(30, 70), (30, 82)], fill=W, width=5)
def p_cam_effects(d): camera(d); C(d, 78, 18, 10)
def p_points_cams(d): camera(d, 8, 40, 44, 30); [C(d, x, y, 5) for (x, y) in ((76, 18), (84, 40), (70, 66))]
def p_orbit_cams(d):
    d.ellipse([14, 18, 82, 78], outline=W, width=4)
    for t in (0.4, 2.3, 4.2): x, y = 48 + 34 * math.cos(t), 48 + 30 * math.sin(t); d.rectangle([x - 8, y - 6, x + 8, y + 6], fill=W)
    C(d, 48, 48, 6)
def p_capture_camera(d): camera(d)
def p_view_bridge(d): camera(d, 6, 34, 36, 26); d.rectangle([56, 24, 90, 66], outline=W, width=4); arrow(d, 44, 46, 56, 46, width=4, head=8)
def p_near_clip(d): d.polygon([(12, 48), (84, 16), (84, 80)], outline=W, width=4); d.line([(40, 26), (40, 70)], fill=W, width=LW)
def p_lens(d): d.ellipse([30, 12, 66, 84], outline=W, width=LW); d.line([(10, 36), (86, 60)], fill=W, width=3); d.line([(10, 60), (86, 36)], fill=W, width=3)
def p_orientation(d): d.rectangle([20, 26, 76, 70], outline=W, width=5); d.arc([10, 10, 86, 86], 200, 320, fill=W, width=5); d.polygon([(76, 20), (86, 34), (70, 34)], fill=W)
def p_dispersion(d):
    d.polygon([(48, 14), (78, 74), (18, 74)], outline=W, width=5)
    for k, a in enumerate((255, 200, 140)): d.line([(60, 50), (88, 56 + k * 9)], fill=(255, 255, 255, a), width=4)
    d.line([(8, 54), (40, 50)], fill=W, width=4)
def p_mc(d): c_dice(d)
def p_precision(d): C(d, 48, 48, 32, fill=None, outline=W, width=5); C(d, 48, 48, 16, fill=None, outline=W, width=5); C(d, 48, 48, 5)
def p_march(d):
    d.line([(10, 70), (86, 26)], fill=W, width=4)
    for k, rr in enumerate((14, 10, 7, 4)): x, y = 18 + k * 18, 65 - k * 10; C(d, x, y, rr, fill=None, outline=W, width=3)
def p_preview_settings(d): eye(d)
def p_fog_settings(d): fog(d, 3, 30)
def p_render_effects(d): c_star(d)

# 05 Render
def p_projection_capture(d):
    C(d, 48, 48, 32, fill=None, outline=W, width=5)
    for y in (32, 48, 64): d.line([(18, y), (78, y)], fill=W, width=3)
    d.ellipse([30, 16, 66, 80], outline=W, width=3)
def p_large_image(d):
    d.rectangle([8, 14, 88, 82], outline=W, width=5)
    for k in range(1, 4): d.line([(8, 14 + k * 17), (88, 14 + k * 17)], fill=W, width=3)
def p_batch(d):
    for k in range(3): d.rectangle([14 + k * 10, 14 + k * 10, 62 + k * 10, 54 + k * 10], fill=(255, 255, 255, 120 + k * 60), outline=W, width=3)
def p_preset_capture(d): camera(d)
def p_anim_capture(d): film(d)
def p_timeline(d):
    d.line([(10, 60), (86, 60)], fill=W, width=5)
    for x in (22, 46, 74): d.polygon([(x, 46), (x + 8, 54), (x, 62), (x - 8, 54)], fill=W)
    d.line([(58, 24), (58, 76)], fill=W, width=3)
def p_keyvalues(d):
    for k, (x, y) in enumerate(((20, 64), (40, 36), (62, 54), (80, 24))): d.polygon([(x, y - 8), (x + 8, y), (x, y + 8), (x - 8, y)], fill=W)
    d.line([(20, 64), (40, 36), (62, 54), (80, 24)], fill=W, width=3)
def p_anim_frame(d): d.rectangle([20, 18, 76, 76], outline=W, width=LW); [d.rectangle([22, y, 28, y + 6], fill=W) for y in (26, 44, 62)]
def p_data(d): table(d)
def p_measure(d):
    d.rectangle([8, 36, 88, 60], outline=W, width=5)
    for x in range(16, 84, 10): d.line([(x, 36), (x, 46 if x % 20 else 52)], fill=W, width=3)
def p_region(d):
    for k in range(0, 60, 12): d.line([(14 + k, 14), (20 + k, 14)], fill=W, width=4); d.line([(14 + k, 70), (20 + k, 70)], fill=W, width=4); d.line([(14, 14 + k), (14, 20 + k)], fill=W, width=4); d.line([(70, 14 + k), (70, 20 + k)], fill=W, width=4)
def p_surface_geometry(d):
    pts = [(16, 76), (48, 20), (80, 76)]; d.polygon(pts, outline=W, width=5); d.line([(32, 48), (64, 48)], fill=W, width=4); d.line([(48, 76), (32, 48)], fill=W, width=4); d.line([(48, 76), (64, 48)], fill=W, width=4)
def p_volume(d): cube(d, fill=True)
def p_volume_mesh(d): cube(d); d.line([(18, 31), (48, 76)], fill=W, width=3); d.line([(78, 31), (48, 76)], fill=W, width=3)
def p_voxel_stack(d):
    for k in range(4): d.polygon([(48, 16 + k * 14), (82, 28 + k * 14), (48, 40 + k * 14), (14, 28 + k * 14)], fill=(255, 255, 255, 120 + k * 40), outline=W, width=2)
def p_volume_section(d): cube(d); d.polygon([(14, 50), (82, 30), (82, 46), (14, 66)], fill=(255, 255, 255, 200))
def p_devices(d):
    d.rectangle([24, 24, 72, 72], fill=W); d.rectangle([36, 36, 60, 60], fill=INK)
    for k in range(4): x = 30 + k * 12; d.line([(x, 12), (x, 24)], fill=W, width=4); d.line([(x, 72), (x, 84)], fill=W, width=4); d.line([(12, x), (24, x)], fill=W, width=4); d.line([(72, x), (84, x)], fill=W, width=4)
def p_official_preview(d): eye(d);
def p_catalog(d):
    for i in range(2):
        for j in range(2): d.rectangle([14 + i * 36, 14 + j * 36, 44 + i * 36, 46 + j * 36], fill=W)
def p_doc(d): doc(d)
def p_presets(d): sliders(d)
def p_nebula(d): nebula(d)

RECIPES = {
 # 00 Tools
 'Primitive Field': r(p_primitive), 'Boolean Field': r(p_boolean), 'Orbit Program Info': r(p_orbit_info, c_info), 'Orbit Material ID': r(p_material_id, c_tag),
 'Field Repeat': r(p_repeat), 'Nine Slot Hybrid': r(p_hybrid9), 'Hybrid Slot': r(p_slot), 'Viewport Progress': r(p_progress), 'Official Formula Source': r(p_formula_src),
 'Field Limits': r(p_limits), 'Delta Precision': r(p_delta), 'Linear DE Offset': r(p_linear_offset), 'Seed Repeat': r(p_seed), 'Global Orbit Folds': r(p_global_folds),
 'Orbit Distance Modes': r(p_distance_modes), 'Water Waves': r(p_water), 'Field Transform': r(p_transform),
 # 03 Surface & Light
 'Beam Light Settings': r(p_beam), 'Reflection Material Settings': r(p_reflection), 'Projection Light Settings': r(p_projector),
 'Fast Ambient Occlusion Settings': r(p_ao_fast, c_bolt), 'Screen Space Ambient Occlusion Settings': r(p_ao_ss), 'Luminosity Material Settings': r(p_luminosity),
 'Extra Color Initial Condition': r(p_extra_initial), 'Surface Material Settings': r(p_surface), 'Transmission Sampling Settings': r(p_glass_sampling),
 'Extra Color Orbit / Radius': r(p_extra_orbit), 'Material Settings': r(p_material_settings), 'Extra Coloring Assembly': r(p_extra_assembly),
 'Metallic Specular Settings': r(p_metallic), 'Gradient Layer': r(p_gradient_layer), 'Transmission Material Settings': r(p_glass), 'Texture Layer': r(p_texture_layer),
 'Plastic Specular Settings': r(p_plastic), 'Auxiliary Directional Light Settings': r(p_aux_dir), 'Extra Color XYZ Bias': r(p_extra_xyz), 'Orbit Trap Lights': r(p_trap_lights),
 'Perlin Layer': r(p_perlin), 'Iridescence Settings': r(p_iridescence), 'Texture Fractalization Settings': r(p_tex_fractal), 'Random Lights Settings': r(p_random),
 'Interior Medium Settings': r(p_interior), 'Global Illumination': r(p_gi, c_list), 'Scene Reflections': r(p_scene_reflections, c_list), 'Directional Light Settings': r(p_sun_dir),
 'Multiple Rays Ambient Occlusion Settings': r(p_ao_rays), 'Auxiliary Lights': r(p_aux), 'Rough Surface Settings': r(p_rough), 'Extra Color Palette Curves': r(p_extra_curves),
 'Extra Color Iteration': r(p_extra_iteration), 'Point Light Settings': r(p_point), 'Reflection Color': r(p_reflection_color), 'Scene Materials': r(p_scene_materials, c_list),
 'Scene Reflection Settings': r(p_scene_reflections, c_slider), 'Scene Material Settings': r(p_scene_materials, c_slider), 'Lighting Settings': r(p_lighting),
 'GI Settings': r(p_gi, c_slider), 'Hybrid Color Weights': r(p_hybrid_weights), 'Spot Light Settings': r(p_spot),
 # 04 Scene & Settings
 'Distance Fog Settings': r(p_fog_dist), 'Chromatic Aberration Settings': r(p_chromatic), 'Cloud Volume Settings': r(p_cloud_volume), 'Background Settings': r(p_background),
 'Glow Settings': r(p_glow), 'Environment Mapping Settings': r(p_envmap), 'Cloud Settings': r(p_cloud), 'Capture Point Cameras': r(p_points_cams),
 'Capture Orbit Cameras': r(p_orbit_cams), 'Capture Camera Source': r(p_capture_camera, c_plug), 'Preview Settings': r(p_preview_settings, c_slider), 'Fog Sampling': r(p_fog_sampling, c_list),
 'Capture Viewport Sync': r(p_capture_camera, c_sync), 'HDR Blur Settings': r(p_hdr_blur), 'Stereo Settings': r(p_stereo), 'Volumetric Scattering Settings': r(p_scatter),
 'Capture Camera': r(p_capture_camera), 'MC Camera Dispersion': r(p_dispersion), 'Basic Fog Settings': r(p_fog_basic), 'Camera Effects Settings': r(p_cam_effects),
 'Iteration Fog Settings': r(p_fog_iter), 'Depth of Field Settings': r(p_dof), 'Image Adjustments Settings': r(p_adjust), 'Anti-Aliasing Settings': r(p_aa),
 'Capture View Bridge': r(p_view_bridge), 'View Near Clip': r(p_near_clip, c_list), 'Native Camera Lens': r(p_lens, c_list), 'Primary Monte Carlo': r(p_mc, c_list),
 'Native Lens Settings': r(p_lens, c_slider), 'Primary MC Settings': r(p_mc, c_slider), 'Fog Sampling Settings': r(p_fog_sampling, c_slider), 'Ray March Precision': r(p_precision),
 'Near Clip Settings': r(p_near_clip, c_slider), 'Image Orientation': r(p_orientation), 'Fog Settings': r(p_fog_settings, c_slider), 'Ray March Settings': r(p_march),
 'Render Effects Settings': r(p_render_effects), 'Cloud Field Settings': r(p_cloud_field), 'Cloud Lighting Settings': r(p_cloud, c_sun),
 # 05 Render
 'Projection Capture': r(p_projection_capture, c_rec), 'Render Data Sample': r(p_data, c_dropper), 'Field Volume Export': r(p_volume, c_out), 'Field Volume Mesh': r(p_volume_mesh),
 'Render Data Load': r(p_data, c_in), 'Batch Capture': r(p_batch, c_rec), 'Preset Preview': r(p_official_preview), 'Render Data Source': r(p_data, c_plug), 'OpenCL Devices': r(p_devices),
 'Field Voxel Stack Export': r(p_voxel_stack, c_out), 'Large Image Capture': r(p_large_image, c_rec), 'Preset Capture': r(p_preset_capture, c_rec), 'Render Region Inspect': r(p_region, c_lens),
 'Field Volume Section': r(p_volume_section), 'Fract GH Export': r(p_doc, c_gh), 'Animation Timeline': r(p_timeline), 'Animation Keyframe Values': r(p_keyvalues),
 'Animation Frame': r(p_anim_frame), 'Animation Capture': r(p_anim_capture, c_rec), 'Field Volume Sample': r(p_volume, c_dropper), 'Field Volume Load': r(p_volume, c_in),
 'Nebula Settings': r(p_nebula, c_slider), 'Nebula Capture': r(p_nebula, c_rec), 'Fract Load': r(p_doc, c_in), 'Fract Inspect': r(p_doc, c_lens), 'Fract Patch': r(p_doc, c_pencil),
 'Fract Export': r(p_doc, c_out), 'Fract Scene': r(p_doc, c_cube), 'Fract Build': r(p_doc, c_hammer), 'Fract Source': r(p_doc, c_plug), 'Official Kernel Preview': r(p_official_preview, c_star),
 'Fract Example Catalog': r(p_catalog), 'Render Data Measure': r(p_measure), 'Preset Library Save': r(p_presets, c_disk), 'Preset Library Load': r(p_presets, c_in),
 'Preset Library Browse': r(p_presets, c_grid), 'Capture Preset Source': r(p_presets, c_plug), 'Field Volume Query': r(p_volume, c_question), 'Render Data EXR': r(p_data, c_star),
 'Capture Preset': r(p_presets), 'Render Data Export': r(p_data, c_out), 'Render Surface Geometry': r(p_surface_geometry),
}


# ---- 0.3.77-beta.20：隱藏但仍會出現在畫布上的元件／參數、暫時測試元件
def p_field_place(d):
    d.polygon([(10, 70), (50, 56), (86, 70), (46, 86)], outline=W, width=5); cube(d, 48, 40, 22)
def p_field_join(d):
    cube(d, 26, 40, 14); cube(d, 70, 40, 14); cube(d, 48, 66, 14); d.line([(40, 50), (56, 50)], fill=W, width=5)
def p_field_param(d):
    cube(d, 48, 48, 32, fill=True)
def p_orbit_sequence(d):
    for k in range(3): d.rounded_rectangle([14, 16 + k * 24, 82, 32 + k * 24], radius=4, outline=W, width=5)
    arrow(d, 88, 18, 88, 80, width=4, head=10)
def p_orbit_profile(d): orbit(d); d.line([(20, 84), (76, 84)], fill=W, width=6)
def p_input_default(d):
    d.rounded_rectangle([12, 30, 50, 66], radius=6, outline=W, width=5); arrow(d, 52, 48, 84, 48, width=6)
def p_step_test(d):
    eye(d); d.line([(14, 84), (34, 84), (34, 72), (54, 72), (54, 60), (74, 60)], fill=W, width=6)

RECIPES.update({
 "Field Place": r(p_field_place), "Field Join": r(p_field_join), "Mandelhopper Field": r(p_field_param),
 "Orbit Sequence": r(p_orbit_sequence), "Orbit Profile Settings": r(p_orbit_profile, c_slider), "Input Default": r(p_input_default),
 "Preview Auto Step (Temporary)": r(p_step_test),
})

def corner(im, fn):
    layer = Image.new('RGBA', (S, S), (0, 0, 0, 0)); fn(ImageDraw.Draw(layer))
    small = layer.resize((36, 36), Image.LANCZOS)
    d = ImageDraw.Draw(im); d.rounded_rectangle([S - 46, S - 46, S - 4, S - 4], radius=8, fill=DARK)
    im.alpha_composite(small, (S - 43, S - 43))

def render(name, panel, extra='', param=False):
    bg = PANEL.get(panel, (90, 90, 90))
    im, d = mk.canvas(bg)
    label = ''
    if panel.startswith('Mandelhopper Formulas'):
        fn, label = mk.split_name(name, mk.FAMILIES)
        (fn or mk.g_algebra)(d, (48, 42 if label else 48), 28 if label else 30)
    elif panel.startswith('Mandelhopper Transforms'):
        fn, label = mk.split_name(name, mk.TRANSFORMS)
        layer = Image.new('RGBA', (S, S)); (fn or mk.t_add)(ImageDraw.Draw(layer))
        if label: layer = layer.resize((84, 84), Image.LANCZOS); tmp = Image.new('RGBA', (S, S)); tmp.alpha_composite(layer, (6, 0)); layer = tmp
        im.alpha_composite(layer)
    elif panel == '02 Clusters':
        parts = [p.split('(')[0].strip() for p in name.split('+')]
        for k, part in enumerate(parts[:3]):
            fn = mk.split_name(part, mk.FAMILIES)[0]; tf = mk.split_name(part, mk.TRANSFORMS)[0]
            n = min(len(parts), 3); x = 48 + (k - (n - 1) / 2) * (88 / n)
            if fn: fn(d, (x, 40), int(32 / n + 4))
            else:
                layer = Image.new('RGBA', (S, S)); (tf or mk.t_add)(ImageDraw.Draw(layer)); layer = layer.resize((int(96 / n * 0.9),) * 2, Image.LANCZOS); im.alpha_composite(layer, (int(x - layer.width / 2), 40 - layer.height // 2))
        # 下標：每個成員公式的後綴（有的話），以 + 連接
        subs = [(lambda f: f[1] if f[0] else mk.split_name(p, mk.TRANSFORMS)[1])(mk.split_name(p, mk.FAMILIES)) for p in parts]
        label = '+'.join(s for s in subs if s)[:5]
    else:
        main, cor = RECIPES.get(name, (None, None))
        if main is None:
            for key, fn in mk.KEYWORDS:
                if key.lower() in name.lower(): fn(d); break
        else:
            main(d)
        if cor: corner(im, cor)
    out = im.resize((24, 24), Image.LANCZOS)
    if param: label = 'P' + label
    label = (label[:5 - len(extra)] + extra) if extra else label[:5]
    badge24(out, label)
    return out, label

def build(rows):
    """全部 icon；24px 像素完全相同的，後出現者加上名稱首字母直到不同。"""
    seen = {}; result = []
    for row in rows:
        panel, name = row[0], row[1]; param = len(row) > 2 and row[2]
        extra = ''; initials = ''.join(w[0] for w in name.replace('T>', '').replace('-', ' ').split() if w[0].isalnum()).upper()
        for attempt in range(8):
            ic, label = render(name, panel, extra, param)
            h = hashlib.sha1(ic.tobytes()).hexdigest()
            if h not in seen: break
            extra = initials[:attempt + 1] if attempt < len(initials) else str(attempt)
        seen[h] = name
        result.append((panel, name + ('#param' if param else ''), ic, label))
    return result

def sheet(result, out, picks=None):
    items = [x for x in result if picks is None or x[1] in picks]
    cols = 6; cw, ch = 330, 96
    H = ((len(items) + cols - 1) // cols) * ch + 20
    im = Image.new('RGB', (cols * cw, H), (246, 246, 246)); d = ImageDraw.Draw(im)
    f = ImageFont.truetype('C:/Windows/Fonts/msjh.ttc', 15); fs = ImageFont.truetype('C:/Windows/Fonts/msjh.ttc', 12)
    for i, (panel, name, ic, label) in enumerate(items):
        x, y = (i % cols) * cw + 10, (i // cols) * ch + 10
        big = ic.resize((72, 72), Image.NEAREST); im.paste(big, (x, y), big); im.paste(ic, (x + 82, y), ic)
        d.text((x + 112, y + 2), name[:28], font=f, fill=(20, 20, 20))
        d.text((x + 82, y + 30), panel.replace('Mandelhopper ', '')[:36], font=fs, fill=(110, 110, 110))
        if label: d.text((x + 82, y + 48), '下標：' + label, font=fs, fill=(150, 60, 60))
    im.save(out); return len(items)

def load(inv):
    rows = []; hidden = []
    for r_ in list(csv.reader(open(inv, encoding='utf-8'), delimiter='\t'))[1:]:
        kind, sub, exp, name = r_[0], r_[1], r_[2], r_[3]
        if exp == 'hidden':
            if '--include-hidden' in sys.argv and sub.startswith('Mandelhopper/'):
                hidden.append((sub, name, r_[6].endswith('Parameter') or r_[6].endswith('Param')))
            continue
        if sub.startswith('Mandelhopper/') or sub.startswith('Mandelhopper Formulas') or sub.startswith('Mandelhopper Transforms') or sub == '02 Clusters':
            rows.append((sub, name))
    order = list(PANEL); rows.sort(key=lambda t: (order.index(t[0]) if t[0] in order else 99, t[1]))
    if '--include-hidden' in sys.argv:
        hidden.sort(key=lambda t: (order.index(t[0]) if t[0] in order else 99, t[1], t[2]))
        # 暫時測試元件（獨立的 Mandelhopper.PreviewStepper.Temp 外掛，向這個圖集取 icon）
        rows += hidden + [('Mandelhopper/00 Tools', 'Preview Auto Step (Temporary)')]
    return rows

if __name__ == '__main__':
    rows = load(sys.argv[2]); result = build(rows)
    hashes = collections.Counter(hashlib.sha1(ic.tobytes()).hexdigest() for _, _, ic, _ in result)
    print('icon', len(result), '個；重複', sum(1 for v in hashes.values() if v > 1), '組')
    if sys.argv[1] == 'sheet':
        if '--all' in sys.argv: print(sheet(result, sys.argv[3]))
        else:
            groups = collections.OrderedDict()
            for p, n, _, _ in result: groups.setdefault(p, []).append(n)
            picks = set()
            for p, names in groups.items():
                take = 12 if p.startswith('Mandelhopper/') else 6
                picks.update(names[:take])
            # 字面意思的檢查重點
            picks.update(['Field Transform', 'Field Repeat', 'Field Limits', 'Seed Repeat', 'Directional Light Settings', 'Point Light Settings', 'Spot Light Settings',
                          'Projection Light Settings', 'Beam Light Settings', 'Auxiliary Lights', 'Random Lights Settings', 'Orbit Trap Lights', 'Lighting Settings', 'GI Settings',
                          'Global Illumination', 'Mandelbulb', 'Mandelbar', 'Menger - Mod 1', 'Sierpinski 4D', 'Mandelbulb Abs'])
            print(sheet(result, sys.argv[3], picks))
    elif sys.argv[1] == 'export':
        folder = pathlib.Path(sys.argv[3]); folder.mkdir(parents=True, exist_ok=True)
        for p, n, ic, _ in result:
            safe = ''.join(ch if ch.isalnum() else '_' for ch in (p.split('/')[-1] + '__' + n))
            ic.save(folder / (safe + '.png'))

def export_atlas(result, png, index_json):
    """全部 icon 放進一張 24px 格子的圖集（32 欄）＋索引 {"分類/面板|名稱": 序號}，內嵌到外掛。"""
    import json
    cols = 32; rows_ = (len(result) + cols - 1) // cols
    atlas = Image.new('RGBA', (cols * 24, rows_ * 24), (0, 0, 0, 0)); index = {}
    for i, (panel, name, ic, _) in enumerate(result):
        atlas.paste(ic, ((i % cols) * 24, (i // cols) * 24)); index[panel + '|' + name] = i
    atlas.save(png); json.dump({'columns': cols, 'size': 24, 'icons': index}, open(index_json, 'w', encoding='utf-8'), ensure_ascii=False, indent=0)
    return len(index)

if __name__ == '__main__' and sys.argv[1] == 'atlas':
    print('atlas', export_atlas(build(load(sys.argv[2])), sys.argv[3], sys.argv[4]))
