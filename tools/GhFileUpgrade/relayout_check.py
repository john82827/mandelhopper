# SPDX-License-Identifier: GPL-3.0-or-later
# 排版檢查：物件互相重疊、群組外框互相交疊（巢狀的分區群組除外）、群組外框蓋到非成員物件。
import json, sys
d = json.load(open(sys.argv[1], encoding="utf-8"))
by = {o["id"]: o for o in d}
gs = [o for o in d if o["group"]]
objs = [o for o in d if not o["group"]]
def inter(a, b, m=1):
    return min(a["x"] + a["w"], b["x"] + b["w"]) - max(a["x"], b["x"]) > m and min(a["y"] + a["h"], b["y"] + b["h"]) - max(a["y"], b["y"]) > m
def members(g, seen=None):
    out = set()
    for m in g["group"]["members"]:
        out.add(m)
        if m in by and by[m]["group"]:
            out |= members(by[m])
    return out
mem = {g["id"]: members(g) for g in gs}
oo = sum(1 for i, a in enumerate(objs) for b in objs[i + 1:] if inter(a, b))
gg = []
for i, a in enumerate(gs):
    for b in gs[i + 1:]:
        if b["id"] in mem[a["id"]] or a["id"] in mem[b["id"]]:
            continue
        if inter(a, b):
            gg.append(f"{a['nick'][:30]}／{b['nick'][:30]}")
go = []
for g in gs:
    for o in objs:
        if o["id"] not in mem[g["id"]] and inter(g, o):
            go.append(f"{g['nick'][:30]} 蓋到 {o['name']}@{o['x']:.0f},{o['y']:.0f}")
print(f"物件重疊 {oo}；群組外框交疊 {len(gg)}；群組蓋到非成員 {len(go)}")
for s in (gg + go)[:15]:
    print("  " + s)
xs = [o["x"] for o in d]; ys = [o["y"] for o in d]
print(f"畫布範圍 {min(xs):.0f},{min(ys):.0f} ～ {max(o['x']+o['w'] for o in d):.0f},{max(o['y']+o['h'] for o in d):.0f}")
