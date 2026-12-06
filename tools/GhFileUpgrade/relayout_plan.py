# SPDX-License-Identifier: GPL-3.0-or-later
# GH 檔重新排版：讀 GhFileUpgrade --dump-layout 的 JSON，計算每個物件的新位置與分區群組，輸出給 --relayout-apply 的計畫。
#
# 版面規則：
# - 單元：一個主要元件＋只接給它的控制項（slider、panel…），控制項靠右對齊疊在元件左邊。
# - 區塊：既有的功能群組是一個區塊；沒有群組的單元依功能分區後，以接線相連的單元組成區塊。
#   區塊內依接線分層，由左到右排成欄（上游在左），同一欄依上游位置排序以減少交叉。
# - 分區：碎形公式、02 Clusters、Field 組合、材質與光照、場景設定、預覽、Capture、Render Data、Nebula、.fract。
#   分區內以 skyline 方式緊密擺放區塊、保留間隔，分區外框用新群組標示。
import json
import math
import uuid
import sys
from collections import defaultdict

src_file, plan_file = sys.argv[1], sys.argv[2]
objs = json.load(open(src_file, encoding="utf-8"))
by = {o["id"]: o for o in objs}
groups = {o["id"]: o for o in objs if o["group"]}
items = [o for o in objs if not o["group"]]

CTRL_GAP_X = 30      # 控制項與元件的水平距離
CTRL_GAP_Y = 4       # 控制項之間
UNIT_GAP_Y = 18      # 同一欄的單元之間
COL_GAP = 70         # 欄之間
MAX_COL_H = 1100     # 一欄的最大高度，超過就分子欄
BLOCK_GAP = 90       # 區塊之間（群組外框與標題需要空間）
ZONE_PAD = 120       # 分區外框內距
ZONE_GAP = 400       # 分區之間
TITLE_H = 170        # 分區標題（Scribble）高度
TITLE_SIZE = 72

FORMULA_SUBS = ["Mandelbulb A", "Mandelbulb B", "Bulb Variants", "Mandelbox & Surf", "Abox", "Menger", "Kleinian & DE",
                "Algebra", "dIFS", "Abs & Add", "Box Fold A", "Box Fold B", "Rotation & Scale", "Spherical",
                "Trig & Benesi", "dIFS Transform A", "dIFS Transform B"]

ZONES = [
    ("fractal", "A｜碎形公式", (255, 120, 170, 255)),
    ("cluster", "B｜02 Clusters", (255, 150, 120, 230)),
    ("field", "C｜Field 組合", (255, 120, 200, 160)),
    ("material", "D｜材質與光照", (255, 240, 190, 110)),
    ("scene", "E｜場景與渲染設定", (255, 140, 200, 240)),
    ("preview", "F｜預覽", (255, 250, 150, 150)),
    ("capture", "G｜Capture／相機／動畫", (255, 190, 160, 240)),
    ("renderdata", "H｜Render Data／Volume", (255, 160, 230, 200)),
    ("nebula", "I｜Nebula", (255, 200, 170, 250)),
    ("fract", "J｜.fract 匯入匯出", (255, 230, 200, 160)),
]
ZONE_ROWS = [["fractal", "cluster", "field"], ["material", "scene", "preview"], ["capture", "renderdata"], ["nebula", "fract"]]

GROUP_RULES = [
    ("nebula", "nebula"), ("official fract", "fract"), (".fract", "fract"),
    ("render data", "renderdata"), ("field volume", "renderdata"), ("volume query", "renderdata"), ("openexr", "renderdata"),
    ("preset library", "capture"), ("animation", "capture"), ("batch", "capture"), ("panorama", "capture"),
    ("large image", "capture"), ("cameras", "capture"), ("viewport sync", "capture"),
    ("viewport progress", "preview"),
    ("transmission", "material"), ("glass", "material"), ("reflection", "material"), ("material", "material"),
    ("global illumination", "material"), ("hybrid colors", "material"), ("orbit trap lights", "material"),
    ("iridescence", "material"), ("texture fractal", "material"), ("random lights", "material"),
    ("interior medium", "material"), ("transparency", "material"),
    ("manual preset", "scene"), ("march settings", "scene"), ("fog sampling", "scene"), ("dispersion", "scene"),
    ("nine slot", "field"), ("primitive", "field"), ("boolean", "field"), ("fractal official source", "field"),
    ("linear de", "field"), ("delta de", "field"), ("field repeat", "field"), ("orbit material", "field"),
    ("seed repeat", "field"), ("field scene placement", "field"),
]


def own_zone(o):
    """只看物件本身能判斷的分區；通用 GH 元件回傳 None，之後依接線推。"""
    sub, name = o["sub"] or "", o["name"] or ""
    if sub in FORMULA_SUBS:
        return "fractal"
    if sub == "02 Clusters" or o["type"].endswith("GH_Cluster"):
        return "cluster"
    if o["category"] != "Mandelhopper":
        return None
    if sub in ("00 Tools", "02 Sequence"):
        return "preview" if name == "Viewport Progress" else "field"
    if sub == "03 Surface & Light":
        return "material"
    if sub == "04 Scene & Settings":
        return "capture" if "Capture" in name else "scene"
    if sub == "05 Render":
        if "Preview" in name:
            return "preview"
        if "Nebula" in name:
            return "nebula"
        if name.startswith("Fract"):
            return "fract"
        if "Render Data" in name or "Volume" in name or "Voxel" in name or "Render Region" in name or "Render Surface" in name:
            return "renderdata"
        return "capture"
    return None


# ---- 接線 ----
rec = defaultdict(set)
src = defaultdict(set)
for o in items:
    for i in o["inputs"]:
        for s in i["sources"]:
            if s["obj"] != o["id"] and s["obj"] in by:
                rec[s["obj"]].add(o["id"])
                src[o["id"]].add(s["obj"])

# 只框住單一物件的小群組（醒目標示用，外框比物件大很多）：排版時把物件當成群組外框那麼大，避免外框蓋到別的物件
pad = {}
for g in groups.values():
    ms = [m for m in g["group"]["members"] if m in by and not by[m]["group"]]
    if len(g["group"]["members"]) == 1 and len(ms) == 1:
        o = by[ms[0]]
        dx, dy = o["x"] - g["x"] + 4, o["y"] - g["y"] + 4
        if dx > 0 and dy > 0:
            pad[o["id"]] = (dx, dy)
            o["w"], o["h"] = g["w"] + 8, g["h"] + 8

# 每個物件所屬的群組（取成員最多的功能群組）
group_of = {}
for o in items:
    gs = [g for g in o["groups"] if g in groups]
    if gs:
        group_of[o["id"]] = max(gs, key=lambda g: len(groups[g]["group"]["members"]))


def is_control(o):
    return not src[o["id"]] and rec[o["id"]] and o["type"] != "Grasshopper.Kernel.Special.GH_Scribble" and own_zone(o) is None


def is_orphan(o):
    return not src[o["id"]] and not rec[o["id"]]


# ---- 單元 ----
unit_of = {}
units = {}  # main id -> {"main":, "controls": [...]}
for o in items:
    if not is_control(o) and not is_orphan(o):
        units[o["id"]] = {"main": o["id"], "controls": []}
        unit_of[o["id"]] = o["id"]
# 控制項：只接給一個主要元件、且群組相同（或控制項沒有群組）才併入
for o in items:
    if not is_control(o):
        continue
    targets = {t for t in rec[o["id"]]}
    if len(targets) == 1:
        t = next(iter(targets))
        if t in units and (group_of.get(o["id"]) in (None, group_of.get(t))):
            units[t]["controls"].append(o["id"])
            unit_of[o["id"]] = t
            continue
    units[o["id"]] = {"main": o["id"], "controls": []}
    unit_of[o["id"]] = o["id"]


def center(o):
    return (o["x"] + o["w"] / 2, o["y"] + o["h"] / 2)


# 沒有接線的物件：Scribble 與群組內只有它自己的另成單元；其他併到原本最近的單元（同群組、400 內）
for o in items:
    if not is_orphan(o):
        continue
    g = group_of.get(o["id"])
    best, bd = None, 400.0
    note = o["name"] == "Panel" and g is not None
    if o["type"] != "Grasshopper.Kernel.Special.GH_Scribble" and not note and own_zone(o) is None and (o["category"] == "Params" or o["sub"] == "Input"):
        cx, cy = center(o)
        for uid, u in units.items():
            m = by[u["main"]]
            if group_of.get(m["id"]) != g:
                continue
            mx, my = center(m)
            dd = math.hypot(mx - cx, my - cy)
            if dd < bd:
                best, bd = uid, dd
    if best:
        units[best]["controls"].append(o["id"])
        unit_of[o["id"]] = best
    else:
        units[o["id"]] = {"main": o["id"], "controls": [], "label": o["type"].endswith("GH_Scribble") or o["name"] == "Panel"}
        unit_of[o["id"]] = o["id"]

# 控制項排序：依接到的輸入序號，沒有接線的放最後
for u in units.values():
    m = by[u["main"]]
    order = {}
    for idx, i in enumerate(m["inputs"]):
        for k, s in enumerate(i["sources"]):
            order.setdefault(s["obj"], idx * 100 + k)
    u["controls"].sort(key=lambda c: (order.get(c, 10 ** 6), by[c]["y"]))

# ---- 分區 ----
zone = {}
for uid, u in units.items():
    z = own_zone(by[u["main"]])
    if z:
        zone[uid] = z
# 群組分區：名稱規則，否則看成員中多數
group_zone = {}
for gid, g in groups.items():
    nick = (g["nick"] or "").lower()
    z = next((zz for key, zz in GROUP_RULES if key in nick), None)
    if z is None:
        votes = defaultdict(int)
        for m in g["group"]["members"]:
            if m in unit_of and unit_of[m] in zone:
                votes[zone[unit_of[m]]] += 1
        z = max(votes, key=votes.get) if votes else None
    group_zone[gid] = z
for uid, u in units.items():
    g = group_of.get(u["main"])
    if g and group_zone.get(g):
        zone[uid] = group_zone[g]
# 通用元件：依下游推，再依上游推
unit_rec = defaultdict(set)
unit_src = defaultdict(set)
for o in items:
    for r in rec[o["id"]]:
        a, b = unit_of[o["id"]], unit_of[r]
        if a != b:
            unit_rec[a].add(b)
            unit_src[b].add(a)
for _ in range(30):
    changed = False
    for uid in units:
        if uid in zone:
            continue
        votes = defaultdict(int)
        for n in unit_rec[uid]:
            if n in zone:
                votes[zone[n]] += 2
        if not votes:
            for n in unit_src[uid]:
                if n in zone:
                    votes[zone[n]] += 1
        if votes:
            zone[uid] = max(votes, key=votes.get)
            changed = True
    if not changed:
        break
for gid, z in group_zone.items():
    if z is None:
        votes = defaultdict(int)
        for m in groups[gid]["group"]["members"]:
            if m in unit_of and unit_of[m] in zone:
                votes[zone[unit_of[m]]] += 1
        group_zone[gid] = max(votes, key=votes.get) if votes else "field"
for uid, u in units.items():
    g = group_of.get(u["main"])
    if g:
        zone[uid] = group_zone[g]
    zone.setdefault(uid, "field")

# ---- 區塊 ----
blocks = {}  # key -> {"zone", "units": [...], "group": gid or None, "title": str}
for uid, u in units.items():
    g = group_of.get(u["main"])
    if g:
        blocks.setdefault(("g", g), {"zone": group_zone[g], "units": [], "group": g})["units"].append(uid)
ungrouped = [uid for uid in units if not group_of.get(units[uid]["main"])]
# 碎形公式依分類各成一個區塊（之後各建一個群組）
for uid in ungrouped:
    m = by[units[uid]["main"]]
    if zone[uid] == "fractal":
        blocks.setdefault(("f", m["sub"]), {"zone": "fractal", "units": [], "group": None, "title": m["sub"]})["units"].append(uid)
    elif zone[uid] == "cluster":
        blocks.setdefault(("c", 0), {"zone": "cluster", "units": [], "group": None, "title": "02 Clusters"})["units"].append(uid)
rest = [uid for uid in ungrouped if zone[uid] not in ("fractal", "cluster")]
parent = {u: u for u in rest}


def find(a):
    while parent[a] != a:
        parent[a] = parent[parent[a]]
        a = parent[a]
    return a


for a in rest:
    for b in unit_rec[a]:
        if b in parent and zone[a] == zone[b]:
            parent[find(a)] = find(b)
for uid in rest:
    blocks.setdefault(("u", find(uid)), {"zone": zone[uid], "units": [], "group": None, "title": None})["units"].append(uid)

# ---- 單元內排版（相對座標） ----
pos = {}  # id -> (x, y) 外框左上角


def layout_unit(uid):
    u = units[uid]
    m = by[u["main"]]
    cs = [by[c] for c in u["controls"]]
    cw = max([c["w"] for c in cs], default=0)
    ch = sum(c["h"] for c in cs) + CTRL_GAP_Y * max(len(cs) - 1, 0)
    mx = cw + CTRL_GAP_X if cs else 0
    height = max(ch, m["h"])
    rel = {}
    y = (height - ch) / 2
    for c in cs:
        rel[c["id"]] = (cw - c["w"], y)
        y += c["h"] + CTRL_GAP_Y
    rel[m["id"]] = (mx, (height - m["h"]) / 2)
    u["rel"], u["w"], u["h"] = rel, mx + m["w"], height


for uid in units:
    layout_unit(uid)


def layout_block(b):
    us = b["units"]
    s = set(us)
    labels = [u for u in us if units[u].get("label")]
    flow = [u for u in us if not units[u].get("label")]
    # 分層：最長路徑
    layer = {}

    def depth(u, seen=()):
        if u in layer:
            return layer[u]
        if u in seen:
            return 0
        preds = [p for p in unit_src[u] if p in s and p not in labels]
        layer[u] = 0 if not preds else 1 + max(depth(p, seen + (u,)) for p in preds)
        return layer[u]

    for u in flow:
        depth(u)
    # 讓只有下游的單元（控制項、來源）貼近下游：往右推到下游前一欄
    for _ in range(3):
        for u in flow:
            succ = [n for n in unit_rec[u] if n in s and n in layer]
            if succ:
                layer[u] = max(layer[u], min(layer[n] for n in succ) - 1)
    cols = defaultdict(list)
    for u in flow:
        cols[layer[u]].append(u)
    keys = sorted(cols)
    for k in keys:
        cols[k].sort(key=lambda u: (by[units[u]["main"]]["y"], by[units[u]["main"]]["x"]))
    # 重心排序：依上游、下游的順序交替兩輪
    rank = {}
    for _ in range(4):
        for k in keys:
            for i, u in enumerate(cols[k]):
                rank[u] = i / max(len(cols[k]), 1)
        for k in keys:
            def bary(u):
                ns = [rank[n] for n in (unit_src[u] | unit_rec[u]) if n in rank and n in s and layer.get(n) != k]
                return sum(ns) / len(ns) if ns else rank[u]
            cols[k].sort(key=bary)
    x = 0.0
    out = {}
    top = 0.0
    flow_w = 0.0
    if flow:
        fx = 0.0
        for k in keys:
            fx += max(units[u]["w"] for u in cols[k]) + COL_GAP
        flow_w = fx - COL_GAP
        flow_w *= 1.5  # 子欄會讓寬度變大，標籤列可以放寬
    if labels:
        label_limit = max(flow_w, max(units[u]["w"] for u in labels))
        lx, ly, rowh = 0.0, 0.0, 0.0
        for u in sorted(labels, key=lambda u: (by[units[u]["main"]]["y"], by[units[u]["main"]]["x"])):
            if lx > 0 and lx + units[u]["w"] > label_limit:
                lx, ly, rowh = 0.0, ly + rowh + 15, 0.0
            out[u] = (lx, ly)
            lx += units[u]["w"] + 30
            rowh = max(rowh, units[u]["h"])
        top = ly + rowh + 25
    width = 0.0
    height = top
    for k in keys:
        # 一欄太高就依序分成幾個並排的子欄（避免一路往下疊）
        total = sum(units[u]["h"] + UNIT_GAP_Y for u in cols[k])
        limit = max(MAX_COL_H, max(units[u]["h"] for u in cols[k]))
        n = max(1, math.ceil(total / limit))
        per = total / n
        subs, cur, acc = [], [], 0.0
        for u in cols[k]:
            if cur and acc + units[u]["h"] / 2 > per and len(subs) < n - 1:
                subs.append(cur)
                cur, acc = [], 0.0
            cur.append(u)
            acc += units[u]["h"] + UNIT_GAP_Y
        subs.append(cur)
        for sub in subs:
            y = top
            cw = max(units[u]["w"] for u in sub)
            for u in sub:
                out[u] = (x + (cw - units[u]["w"]), y)  # 靠右對齊，讓接線端點對齊
                y += units[u]["h"] + UNIT_GAP_Y
            height = max(height, y - UNIT_GAP_Y)
            x += cw + (COL_GAP if sub is subs[-1] else COL_GAP / 2)
        width = x - COL_GAP
    if labels:
        width = max(width, label_limit)
    if b.get("title"):
        width = max(width, 8 * len(b["title"]) + 40)
    b["upos"], b["w"], b["h"] = out, width, height
    # 群組或分類標題需要上方空間
    b["pad_top"] = 40 if (b["group"] or b.get("title")) else 0


for b in blocks.values():
    layout_block(b)


# ---- 分區內擺放（skyline） ----
def skyline_pack(rects, width):
    """rects: list of (key, w, h)；回傳 key -> (x, y)。依序放在目前最低的位置。"""
    sky = [(0.0, width, 0.0)]  # (x0, x1, y)
    out = {}
    for key, w, h in rects:
        best = None
        xs = sorted({s[0] for s in sky})
        for x0 in xs:
            if x0 + w > width + 1e-6 and x0 > 0:
                continue
            x1 = x0 + w
            y = max([s[2] for s in sky if s[0] < x1 and s[1] > x0] + [0.0])
            cand = (y, x0)
            if best is None or cand < best:
                best = cand
        y, x0 = best
        out[key] = (x0, y)
        x1 = x0 + w
        ny = y + h
        new = []
        for s in sky:
            if s[1] <= x0 or s[0] >= x1:
                new.append(s)
            else:
                if s[0] < x0:
                    new.append((s[0], x0, s[2]))
                if s[1] > x1:
                    new.append((x1, s[1], s[2]))
        new.append((x0, max(x1, width), ny) if x1 > width else (x0, x1, ny))
        sky = sorted(new)
    return out


zone_layout = {}
for zkey, title, colour in ZONES:
    zb = [(k, b) for k, b in blocks.items() if b["zone"] == zkey]
    if not zb:
        continue
    if zkey == "fractal":
        order = {s: i for i, s in enumerate(FORMULA_SUBS)}
        zb.sort(key=lambda kb: order.get(kb[1].get("title"), 99))
    else:
        # 大的先放，之後依原本位置
        zb.sort(key=lambda kb: (-(kb[1]["w"] * kb[1]["h"]) // 400000, min(by[units[u]["main"]]["y"] for u in kb[1]["units"])))
    area = sum((b["w"] + BLOCK_GAP) * (b["h"] + b["pad_top"] + BLOCK_GAP) for _, b in zb)
    maxw = max(b["w"] + BLOCK_GAP for _, b in zb)
    width = max(maxw, math.sqrt(area * 1.6))
    if zkey == "fractal":
        width = max(maxw, math.sqrt(area * 3.0))
    rects = [(k, b["w"] + BLOCK_GAP, b["h"] + b["pad_top"] + BLOCK_GAP) for k, b in zb]
    placed = skyline_pack(rects, width)
    zw = max(placed[k][0] + b["w"] for k, b in zb)
    zh = max(placed[k][1] + b["h"] + b["pad_top"] for k, b in zb)
    title_w = sum(TITLE_SIZE * (1.35 if ord(ch) > 0x2E80 else 0.62) for ch in title) + 40
    zone_layout[zkey] = {"blocks": zb, "placed": placed, "w": max(zw, title_w), "h": zh, "title": title, "colour": colour}

# ---- 分區擺放：依 ZONE_ROWS 一列一列 ----
zone_origin = {}
y = 0.0
for row in ZONE_ROWS:
    x = 0.0
    rh = 0.0
    for z in row:
        if z not in zone_layout:
            continue
        zl = zone_layout[z]
        zone_origin[z] = (x + ZONE_PAD, y + ZONE_PAD + TITLE_H)
        x += zl["w"] + 2 * ZONE_PAD + ZONE_GAP
        rh = max(rh, zl["h"] + 2 * ZONE_PAD + TITLE_H)
    y += rh + ZONE_GAP

moves = []
for z, zl in zone_layout.items():
    ox, oy = zone_origin[z]
    for k, b in zl["blocks"]:
        bx, by_ = zl["placed"][k]
        bx += ox
        by_ += oy + b["pad_top"]
        for uid, (ux, uy) in b["upos"].items():
            u = units[uid]
            for oid, (rx, ry) in u["rel"].items():
                px, py = pad.get(oid, (0.0, 0.0))
                pos[oid] = (bx + ux + rx + px, by_ + uy + ry + py)
# Grasshopper 讀不到外掛的佔位元件（GH_PlaceholderComponent）存檔時會寫回原本的資料，位置無法改變。
# 整張版面平移，讓它剛好落在排版給它的位置。
fixed = [o for o in items if o["type"].endswith("GH_PlaceholderComponent")]
shift = (0.0, 0.0)
if fixed:
    f = fixed[0]
    shift = (f["x"] - pos[f["id"]][0], f["y"] - pos[f["id"]][1])
    print(f"版面平移 {shift[0]:.0f}, {shift[1]:.0f}（對齊無法移動的佔位元件「{f['name']}」）")
    for o in fixed[1:]:
        print(f"注意：另一個佔位元件「{o['name']}」無法移動")
pos = {k: (x + shift[0], y + shift[1]) for k, (x, y) in pos.items()}
for oid, (x, y) in pos.items():
    moves.append({"id": oid, "x": round(x, 1), "y": round(y, 1)})

missing = [o["id"] for o in items if o["id"] not in pos]
assert not missing, f"沒有位置的物件 {len(missing)} 個"

# ---- 群組 ----
add = defaultdict(list)
for uid, u in units.items():
    g = group_of.get(u["main"])
    if not g:
        continue
    for c in u["controls"]:
        if c not in groups[g]["group"]["members"]:
            add[g].append(c)
new_groups = []


def argb(c):
    a, r, g, b = c
    v = (a << 24) | (r << 16) | (g << 8) | b
    return v - (1 << 32) if v >= 1 << 31 else v


for k, b in blocks.items():
    if b["zone"] in ("fractal", "cluster") and b.get("title"):
        members = [oid for uid in b["units"] for oid in units[uid]["rel"]]
        b["new_group"] = str(uuid.uuid5(uuid.NAMESPACE_URL, "mandelhopper-relayout-block-" + b["title"]))
        new_groups.append({"id": b["new_group"], "nick": b["title"], "colour": argb((150, 255, 200, 230)), "members": members})
import uuid
labels = []
for z, zl in zone_layout.items():
    ox, oy = zone_origin[z]
    lid = str(uuid.uuid5(uuid.NAMESPACE_URL, "mandelhopper-relayout-zone-" + z))
    labels.append({"id": lid, "text": zl["title"], "x": ox + shift[0], "y": oy - TITLE_H + shift[1], "size": TITLE_SIZE})
    zl["label"] = lid
for z, zl in zone_layout.items():
    members = [zl["label"]]
    for k, b in zl["blocks"]:
        if b["group"]:
            members.append(b["group"])
        elif b.get("new_group"):
            members.append(b["new_group"])
        else:
            members += [oid for uid in b["units"] for oid in units[uid]["rel"]]
    a, r, g, bb = zl["colour"]
    new_groups.append({"id": str(uuid.uuid5(uuid.NAMESPACE_URL, "mandelhopper-relayout-zone-group-" + z)), "nick": "", "colour": argb((60, r, g, bb)), "members": members})

plan = {"moves": moves, "groups": new_groups, "labels": labels, "add": [{"group": g, "members": m} for g, m in add.items()]}
json.dump(plan, open(plan_file, "w", encoding="utf-8"), ensure_ascii=False)

# 報告
print(f"物件 {len(items)}、單元 {len(units)}、區塊 {len(blocks)}、分區 {len(zone_layout)}")
for z, zl in zone_layout.items():
    nb = len(zl["blocks"])
    nu = sum(len(b["units"]) for _, b in zl["blocks"])
    print(f"  {zl['title']}：區塊 {nb}、單元 {nu}、{zl['w']:.0f}×{zl['h']:.0f} @ {zone_origin[z][0]:.0f},{zone_origin[z][1]:.0f}")
for k, b in sorted(blocks.items(), key=lambda kb: -kb[1]["w"])[:8]:
    print(f"  寬區塊 {b['zone']} {groups[b['group']]['nick'][:40] if b['group'] else b.get('title')}：{b['w']:.0f}×{b['h']:.0f}，單元 {len(b['units'])}")
print(f"併入群組的控制項 {sum(len(v) for v in add.values())} 個；新增群組 {len(new_groups)} 個")
