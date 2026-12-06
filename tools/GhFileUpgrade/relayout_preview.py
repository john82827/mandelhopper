# SPDX-License-Identifier: GPL-3.0-or-later
# 把 --dump-layout 的 JSON 畫成俯視圖（物件外框、群組外框、接線），檢查重新排版的結果。
# 用法：python relayout_preview.py <layout.json> <out.png> [scale] [x0 y0 x1 y1]
import json
import sys
from PIL import Image, ImageDraw, ImageFont

objs = json.load(open(sys.argv[1], encoding="utf-8"))
out = sys.argv[2]
scale = float(sys.argv[3]) if len(sys.argv) > 3 else 0.06
by = {o["id"]: o for o in objs}
if len(sys.argv) > 7:
    x0, y0, x1, y1 = map(float, sys.argv[4:8])
else:
    xs = [o["x"] for o in objs] + [o["x"] + o["w"] for o in objs]
    ys = [o["y"] for o in objs] + [o["y"] + o["h"] for o in objs]
    x0, y0, x1, y1 = min(xs) - 50, min(ys) - 50, max(xs) + 50, max(ys) + 50
W, H = int((x1 - x0) * scale) + 1, int((y1 - y0) * scale) + 1
img = Image.new("RGB", (W, H), (212, 212, 212))
d = ImageDraw.Draw(img, "RGBA")
try:
    font = ImageFont.truetype("C:/Windows/Fonts/msjh.ttc", max(10, int(220 * scale)))
    small = ImageFont.truetype("C:/Windows/Fonts/msjh.ttc", max(8, int(110 * scale)))
except OSError:
    font = small = ImageFont.load_default()


def P(x, y):
    return ((x - x0) * scale, (y - y0) * scale)


groups = sorted([o for o in objs if o["group"]], key=lambda o: -o["w"] * o["h"])
for g in groups:
    c = g["group"]["colour"] & 0xFFFFFFFF
    a, r, gg, b = c >> 24, (c >> 16) & 255, (c >> 8) & 255, c & 255
    d.rectangle([P(g["x"], g["y"]), P(g["x"] + g["w"], g["y"] + g["h"])], fill=(r, gg, b, min(a, 90)), outline=(60, 60, 60, 160))
for o in objs:
    if o["group"]:
        continue
    for i in o["inputs"]:
        for s in i["sources"]:
            if s["obj"] in by and s["obj"] != o["id"]:
                a = by[s["obj"]]
                p0 = P(a["x"] + a["w"], a["y"] + a["h"] / 2)
                p1 = P(o["x"], o["y"] + o["h"] / 2)
                d.line([p0, p1], fill=(30, 30, 30, 110), width=1)
for o in objs:
    if o["group"]:
        continue
    col = (90, 90, 90, 255)
    if o["category"] == "Mandelhopper":
        col = (40, 40, 40, 255)
    if o["sub"] == "Input" or o["category"] == "Params":
        col = (150, 150, 150, 255)
    d.rectangle([P(o["x"], o["y"]), P(o["x"] + o["w"], o["y"] + o["h"])], fill=col, outline=(0, 0, 0, 255))
for g in groups:
    big = g["w"] * g["h"] > 2_000_000
    d.text(P(g["x"] + 20, g["y"] + 10), g["nick"][:70], fill=(0, 0, 0, 255), font=font if big else small)
img.save(out)
print(f"{out}：{W}×{H}")
