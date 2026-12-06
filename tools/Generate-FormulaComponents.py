# SPDX-License-Identifier: GPL-3.0-or-later
"""由原版 Mandelbulber 2.34 的 formula/ui/*.ui 與 all_fractal_list.cpp 產生公式元件描述 JSON。

用法：python tools/Generate-FormulaComponents.py [--check]
輸出：src/Mandelhopper.Core/Resources/OfficialFormulaComponents.json（進版控、內嵌為資源）
--check：只比對產生結果與現有檔案是否相同（不寫檔），不同時回傳 1。
"""
import hashlib
import json
import re
import sys
import uuid
import xml.etree.ElementTree as ET
from collections import Counter, OrderedDict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
UPSTREAM = ROOT.parent / "mandelhopper" / "vendor" / "mandelbulber2" / "mandelbulber2"
FORMULA = UPSTREAM / "formula"
SCHEMA = ROOT / "src" / "Mandelhopper.Core" / "Resources" / "Mandelbulber234Parameters.json"
REGISTRY = ROOT / "artifacts" / "official-core" / "generated" / "registry.json"
OUT = ROOT / "src" / "Mandelhopper.Core" / "Resources" / "OfficialFormulaComponents.json"
OUT_CS = ROOT / "src" / "Mandelhopper.Grasshopper" / "Mandelhopper.Grasshopper" / "OfficialFormulaComponents.g.cs"
GUID_NAMESPACE = uuid.UUID("6d2f1c3a-5b7e-4f0a-9c11-4d616e64666f")  # 固定命名空間：GUID 只由公式內部名稱決定
PANEL_LIMIT = 36
# 「experimental do not use」分組中補成元件的公式 → 家族（Scator Spikey Imaginary Pow2 範例用到 Scator Power 2）
EXPERIMENTAL_INCLUDE = {"scator_power2": "Logarithmic Other"}

# 控制項前綴 → 型別（值型別再以 schema 為準）
PREFIXES = [
    ("spinboxInt_", "int"), ("spinboxd3_", "vec"), ("spinbox3_", "vec"), ("spinboxd4_", "vec"), ("spinbox4_", "vec"),
    ("spinboxd_", "number"), ("spinbox_", "number"), ("logedit_", "number"), ("logvect3_", "vec"), ("vect3_", "vec"),
    ("vect4_", "vec"), ("checkBox_", "bool"), ("groupCheck_", "bool"), ("comboBox_", "enum"),
]
UI_ONLY = {"info"}  # 只控制原版介面說明框的展開，不影響渲染
AXES = {"x", "y", "z", "w", "z.x", "z.y", "z.z", "z.w"}


def text_of(widget, prop):
    for p in widget.findall("property"):
        if p.get("name") == prop:
            s = p.find("string")
            if s is not None:
                return s.text or ""
            n = p.find("number")
            if n is not None:
                return n.text
            d = p.find("double")
            if d is not None:
                return d.text
    return None


def clean_label(s):
    s = (s or "").strip()
    s = re.sub(r"<[^>]+>", "", s)  # 少數標籤是 rich text
    s = s.replace("&amp;", "&").strip()
    s = re.sub(r"&&|&", lambda m: "&" if m.group(0) == "&&" else "", s)  # Qt 助記鍵：單獨的 & 去掉，&& 是字面的 &
    s = re.sub(r"\s+", " ", s)  # 標籤內的換行（兩行顯示）改成空格
    s = s.strip().rstrip(":=").strip()
    return s


def key_word(key):
    """表格裡沒有欄標題時，由參數名稱推出欄位的意義。"""
    if key is None:
        return ""
    if "start_iterations" in key: return "Start Iteration"
    if "stop_iterations" in key: return "Stop Iteration"
    return key


def classify_widget(name):
    for prefix, kind in PREFIXES:
        if name.startswith(prefix):
            key = name[len(prefix):]
            comp = None
            if kind == "vec":
                m = re.match(r"^(.*)_([xyzw])$", key)
                if not m:
                    return None
                key, comp = m.group(1), m.group(2)
            return prefix, kind, key, comp
    return None


class UiParser:
    def __init__(self, path):
        self.root = ET.parse(path).getroot()
        self.inputs = OrderedDict()  # key -> dict
        self.order = []

    def parse(self):
        form = self.root.find("widget")
        self.walk_widget(form, [], None)
        return [self.inputs[k] for k in self.order]

    # 群組：QGroupBox 的標題；MyGroupBox(groupCheck_) 本身也是布林參數
    def walk_widget(self, w, groups, enabler):
        cls, name = w.get("class"), w.get("name") or ""
        if cls in ("QGroupBox", "MyGroupBox"):
            title = clean_label(text_of(w, "title"))
            if name.startswith("groupCheck_"):
                key = name[len("groupCheck_"):]
                self.add(key, "bool", None, title or key, groups, enabler, w, is_group=True)
                enabler = key
            groups = groups + ([title] if title else [])
        lay = w.find("layout")
        if lay is not None:
            self.walk_layout(lay, groups, enabler)
        for child in w.findall("widget"):
            self.walk_widget(child, groups, enabler)

    def walk_layout(self, lay, groups, enabler):
        items = lay.findall("item")
        grid = lay.get("class") == "QGridLayout"
        cells = []
        for it in items:
            r = int(it.get("row", "-1")); c = int(it.get("column", "-1"))
            cells.append((r, c, it))
        if grid:
            labels = {}   # 列 -> [(欄, 文字)]：QLabel
            checks = {}   # 列 -> [(欄, 文字)]：同列左側的勾選框文字（表格的列標題）
            for r, c, it in cells:
                w = it.find("widget")
                if w is None:
                    continue
                t = clean_label(text_of(w, "text"))
                if not t:
                    continue
                if w.get("class") == "QLabel":
                    labels.setdefault(r, []).append((c, t))
                elif (w.get("name") or "").startswith("checkBox_"):
                    checks.setdefault(r, []).append((c, t))
            for r, c, it in sorted(cells, key=lambda x: (x[0], x[1])):
                self.handle_item(it, groups, enabler, lambda key, kind, rr=r, cc=c: self.grid_label(labels, checks, rr, cc, key, kind))
        else:
            pending = [None]
            for r, c, it in cells:
                w = it.find("widget")
                if w is not None and w.get("class") == "QLabel":
                    t = clean_label(text_of(w, "text"))
                    if t and t.lower() not in AXES:
                        pending[0] = t
                    continue

                def take(key=None, kind=None, p=pending):
                    t = p[0]; p[0] = None; return t
                self.handle_item(it, groups, enabler, take)

    def grid_label(self, labels, checks, r, c, key, kind):
        left = [(cc, t) for cc, t in labels.get(r, []) if cc < c and t.lower() not in AXES]
        if left:
            return max(left)[1]
        # 表格：欄標題在上方某列的同一欄，列標題是同列左側的勾選框或軸標籤
        header = None
        for rr in range(r - 1, -1, -1):
            hit = [t for cc, t in labels.get(rr, []) if cc == c and t.lower() not in AXES]
            if hit:
                header = hit[0]; break
        row_names = [t for cc, t in checks.get(r, []) if cc < c] + [t for cc, t in labels.get(r, []) if cc < c]
        if header and row_names:
            return f"{row_names[-1]} {header}".strip()
        if row_names and kind != "vec":
            return f"{row_names[-1]} {key_word(key)}".strip()
        # 向量：名稱標籤通常在第 0 欄的相鄰列
        for dr in ((0, -1, 1, -2, 2, -3, 3) if kind == "vec" else (0,)):
            for cc, t in labels.get(r + dr, []):
                if cc == 0 and t.lower() not in AXES:
                    return t
        if header:
            return header
        return None

    def handle_item(self, it, groups, enabler, label_fn):
        w = it.find("widget")
        if w is not None:
            info = classify_widget(w.get("name") or "")
            if info and not (w.get("name") or "").startswith("groupCheck_"):
                prefix, kind, key, comp = info
                label = None
                if kind == "bool":
                    label = clean_label(text_of(w, "text"))
                if not label:
                    label = label_fn(key, kind)
                self.add(key, kind, comp, label, groups, enabler, w, prefix=prefix)
            else:
                self.walk_widget(w, groups, enabler)
            return
        lay = it.find("layout")
        if lay is not None:
            # 巢狀版面：先試著把外層的標籤交給第一個參數
            outer = label_fn(None, None)
            self.walk_layout_with_label(lay, groups, enabler, outer)

    def walk_layout_with_label(self, lay, groups, enabler, outer):
        before = set(self.order)
        self.walk_layout(lay, groups, enabler)
        if outer:
            for k in self.order:
                if k not in before and self.inputs[k]["label"] is None:
                    self.inputs[k]["label"] = outer
                    break

    def add(self, key, kind, comp, label, groups, enabler, w, is_group=False, prefix=None):
        if key not in self.inputs:
            entry = {"key": key, "kind": kind, "label": label, "group": " / ".join(groups),
                     "enabledBy": enabler, "isGroupToggle": is_group, "components": [], "widget": prefix or "groupCheck_"}
            mn, mx, dec = text_of(w, "minimum"), text_of(w, "maximum"), text_of(w, "decimals")
            if mn is not None: entry["uiMinimum"] = mn
            if mx is not None: entry["uiMaximum"] = mx
            if dec is not None: entry["uiDecimals"] = dec
            if kind == "enum":
                entry["uiOptions"] = [clean_label(text_of(i, "text")) for i in w.findall("item")]
            self.inputs[key] = entry
            self.order.append(key)
        e = self.inputs[key]
        if e["label"] is None and label:
            e["label"] = label
        if comp and comp not in e["components"]:
            e["components"].append(comp)


def parse_list():
    """回傳 (類別, 大段, 小段, 對數/線性) — 依原版清單的註解分段。"""
    text = (FORMULA / "definition" / "all_fractal_list.cpp").read_text(encoding="utf-8")
    body = text.split("FRACTAL LIST - START")[1].split("FRACTAL LIST - END")[0]
    entries = []
    major = sub = mode = None
    for line in body.splitlines():
        s = line.strip()
        if s.startswith("//"):
            t = re.sub(r"^[-=\s/]*|[-=\s]*$", "", s)
            if t in ("ANALYTIC DE FORMULAS", "DELTA DE FORMULAS", "Transforms", "hybrid color trial", "experimental do not use"):
                major, sub, mode = t, None, None
            elif t in ("Logarithmic", "Linear"):
                mode, sub = t, None
            else:
                sub = t
            continue
        for cls in re.findall(r"new (cFractal\w+)\(\)", s):
            entries.append((cls, major, sub, mode))
    return entries


def class_info():
    info = {}
    for cpp in (FORMULA / "definition").glob("fractal_*.cpp"):
        t = cpp.read_text(encoding="utf-8", errors="replace")
        m = re.search(r"(cFractal\w+)::\1\(\)", t)
        if not m:
            continue
        name = re.search(r'nameInComboBox\s*=\s*"([^"]*)"', t)
        internal = re.search(r'internalName\s*=\s*"([^"]*)"', t)
        info[m.group(1)] = (name.group(1) if name else None, internal.group(1) if internal else None, cpp.name)
    return info


def family_of(major, sub, mode, internal):
    n = internal
    if major in ("hybrid color trial", "experimental do not use"):
        return "experimental"
    if major == "Transforms":
        fam = (sub or "").replace(" Transforms", "").strip()
        return "Benesi T" if fam == "Benesi" else fam
    if sub and sub.startswith("custom DE"):
        if "dIFS transforms" in sub: return "dIFS Transform"
        if "dIFS formulas" in sub: return "dIFS"
        return "Custom DE"
    if sub == "JosLeys-Kleinian": return "JosLeys-Kleinian"
    if sub == "Pseudo Kleinian": return "Pseudo Kleinian"
    if sub == "Folds and IFS": return "Folds and IFS"
    for section, f in (("Mandelbox formulas", "Mandelbox"), ("Menger formulas", "Menger"), ("Abox formulas", "Abox"),
                       ("Amazing Surf formulas", "Amazing Surf"), ("Collatz formulas", "Collatz")):
        if sub == section: return f
    rules = [("hypercomplex", "Hypercomplex"), ("quaternion", "Quaternion"), ("quick_dudley", "Quick Dudley"),
             ("coastalbrot", "Coastalbrot"), ("benesi", "Benesi"), ("box_fold_bulb", "Box Bulb"), ("box_fold_quat", "Box Bulb"),
             ("box_fold4d", "Box Bulb"), ("box_fold_4d", "Box Bulb"), ("riemann", "Riemann"), ("msltoe", "Msltoe"),
             ("abox", "Abox"), ("amazing", "Amazing Surf"), ("collatz", "Collatz"), ("mandelbox", "Mandelbox"),
             ("menger", "Menger"), ("mandelb", "Mandelbulb"), ("mandelcup", "Mandelbulb"), ("mandelnest", "Mandelbulb"),
             ("mandeltorus", "Mandelbulb"), ("modulus_mandelbulb", "Mandelbulb")]
    for k, f in rules:
        if k in n:
            return f
    return "Linear Other" if mode == "Linear" else "Logarithmic Other"



# 分頁與面板：(分頁, 面板, 家族清單)；超過上限時自動拆成 A／B
PANELS = [
    ("Formulas", "Mandelbulb", ["Mandelbulb"]),
    ("Formulas", "Bulb Variants", ["Box Bulb", "Msltoe", "Riemann"]),
    ("Formulas", "Algebra", ["Logarithmic Other", "Benesi", "Hypercomplex", "Quaternion", "Quick Dudley", "Coastalbrot"]),
    ("Formulas", "Abox", ["Abox", "Collatz", "Linear Other"]),
    ("Formulas", "Mandelbox & Surf", ["Mandelbox", "Amazing Surf", "Folds and IFS"]),
    ("Formulas", "Menger", ["Menger"]),
    ("Formulas", "Kleinian & DE", ["JosLeys-Kleinian", "Pseudo Kleinian", "Custom DE"]),
    ("Formulas", "dIFS", ["dIFS"]),
    ("Transforms", "Abs & Add", ["Abs", "Add", "Add Cpixel"]),
    ("Transforms", "Box Fold", ["Box Fold"]),
    ("Transforms", "Spherical", ["Spherical", "R Power"]),
    ("Transforms", "Rotation & Scale", ["Rotation", "Scale", "Surf"]),
    ("Transforms", "Trig & Benesi", ["Trig", "Benesi T"]),
    ("Transforms", "dIFS Transform", ["dIFS Transform"]),
]


def stable_guid(internal):
    return str(uuid.uuid5(GUID_NAMESPACE, "mandelhopper.formula/" + internal))


def build():
    schema = json.loads(SCHEMA.read_text(encoding="utf-8"))
    fractal_schema = schema["groups"]["fractal"]
    registry = json.loads(REGISTRY.read_text(encoding="utf-8"))
    by_key = {f["sourceKey"]: f for f in registry["formulas"]}
    infos = class_info()
    entries = parse_list()
    formulas = []
    problems = []
    seen = set()
    for index, (cls, major, sub, mode) in enumerate(entries):
        if cls not in infos:
            problems.append(f"找不到類別定義：{cls}"); continue
        combo, internal, cpp = infos[cls]
        if internal in ("none", "custom") or internal in seen:
            continue
        seen.add(internal)
        fam = family_of(major, sub, mode, internal)
        if fam == "experimental":
            # 原版 2.34 的 UI 不過濾這一組，下拉選單選得到；範例有用到的補成元件（0.3.77-beta.23）
            if internal not in EXPERIMENTAL_INCLUDE:
                continue
            fam = EXPERIMENTAL_INCLUDE[internal]
        reg = by_key.get(internal)
        if reg is None or "gpuSource" not in reg:
            problems.append(f"registry 沒有 GPU 原始碼：{internal}"); continue
        ui = FORMULA / "ui" / (internal + ".ui")
        inputs = UiParser(ui).parse() if ui.exists() else []
        if not ui.exists():
            problems.append(f"沒有 ui 檔：{internal}")
        out_inputs = []
        names = Counter()
        for e in inputs:
            if e["key"] in UI_ONLY:
                continue
            spec = fractal_schema.get(e["key"])
            if spec is None:
                problems.append(f"{internal}: schema 沒有 fractal 參數 {e['key']}"); continue
            vt = spec["valueType"]
            kind = {"float": "number", "integer": "integer", "boolean": "boolean", "vector3": "vector3",
                    "vector4": "vector4", "enum": "enum"}.get(vt)
            if kind is None:
                problems.append(f"{internal}: 不支援的型別 {e['key']} {vt}"); continue
            label = e["label"] or e["key"]
            item = OrderedDict(key=e["key"], name=label, type=kind, default=spec["default"])
            if e["group"]: item["group"] = e["group"]
            if e["enabledBy"]: item["enabledBy"] = e["enabledBy"]
            if e["isGroupToggle"]: item["groupToggle"] = True
            if kind in ("vector3", "vector4") and e["components"]:
                item["components"] = "".join(c for c in "xyzw" if c in e["components"])
            if kind == "enum":
                item["options"] = [c["name"] for c in spec.get("choices", [])] or spec.get("options", [])
            for k in ("uiMinimum", "uiMaximum", "uiDecimals"):
                if k in e: item[k] = e[k]
            out_inputs.append(item)
            names[label] += 1
        # 同一元件內名稱重複時，以群組標題區分（GH 輸入名稱需可辨識）
        for item in out_inputs:
            if names[item["name"]] > 1 and item.get("group"):
                item["name"] = f"{item['name']} ({item['group'].split(' / ')[-1]})"
        again = Counter(i["name"] for i in out_inputs)
        seen_names = Counter()
        for item in out_inputs:
            if again[item["name"]] > 1:
                seen_names[item["name"]] += 1
                item["name"] = f"{item['name']} {seen_names[item['name']]}"
        nick = Counter()
        for item in out_inputs:
            item["nickName"] = nickname(item, nick)
        slots, expanded = make_slots(out_inputs)
        formulas.append(OrderedDict(
            id=reg["id"], internalName=internal, name=combo or reg["name"], family=fam, listIndex=index,
            guid=stable_guid(internal), source=cpp, ui=ui.name if ui.exists() else None,
            defaultBailout=reg["defaultBailout"], inputs=out_inputs, slots=slots, expanded=expanded))
    assign_panels(formulas, problems)
    return OrderedDict(
        schema=2, upstreamCommit=schema["upstreamCommit"],
        generator="tools/Generate-FormulaComponents.py",
        uiSha256=ui_hash(), panelLimit=PANEL_LIMIT, formulas=formulas), problems


SHOW_ALL_LIMIT = 16  # 輸入槽不超過這個數量的元件全部顯示
SHOW_BUDGET = 20     # 其他元件預設可見數的預算（主要層＋依序展開的核心區塊）
EXTRA_SECTION = re.compile(r"colou?r|analytic ?de|custom de|\bde\b|info", re.I)


def axis_template(keys):
    """三個 key 只在一個位置不同，且依序是 x、y、z（不分大小寫）→ 該位置。"""
    if len({len(k) for k in keys}) != 1:
        return None
    diff = [i for i in range(len(keys[0])) if len({k[i] for k in keys}) > 1]
    if len(diff) != 1:
        return None
    return diff[0] if [k[diff[0]].lower() for k in keys] == ["x", "y", "z"] else None


def base_label(name):
    return re.sub(r"\s+\d+$", "", re.sub(r"\s*\([^()]*\)$", "", name)).strip()


def make_slots(inputs):
    """GH 輸入槽（docs/FORMULA_COMPONENTS_0.3.77b3.md 第 9 節）：
    - 連續三個 x／y／z 布林 → 一個 0/1 向量（bool3）；成對的 start／stop iteration → 一個區間（domain）；其餘一個參數一個槽。
    - 區塊：頂層群組標題；未分組但受預設關閉的開關控制者，以該開關名稱為區塊。未分組的主要參數與頂層群組開關屬於主要層（""）。
    - 預設展開：總數不超過 SHOW_ALL_LIMIT 全部展開；否則只有主要層（主要層是空的時展開第一個區塊）。"""
    by = {x["key"]: x for x in inputs}
    slots = []
    i = 0
    while i < len(inputs):
        a = inputs[i]
        trio = inputs[i:i + 3]
        if len(trio) == 3 and all(x["type"] == "boolean" for x in trio) and axis_template([x["key"] for x in trio]) is not None \
                and len({x.get("group") for x in trio}) == 1:
            names = [base_label(x["name"]) for x in trio]
            pos = next((p for p in range(len(names[0])) if len(names[0]) == len(names[1]) == len(names[2])
                        and names[0][:p] == names[1][:p] == names[2][:p] and names[0][p + 1:] == names[1][p + 1:] == names[2][p + 1:]
                        and [n[p].lower() for n in names] == ["x", "y", "z"]), None)
            name = names[0][:pos] + ("xyz" if names[0][pos].islower() else "XYZ") + names[0][pos + 1:] if pos is not None \
                else ((a.get("group") or "").split(" / ")[-1] + " XYZ").strip()
            slots.append(OrderedDict(kind="bool3", keys=[x["key"] for x in trio], name=name, ref=trio[0]))
            i += 3
            continue
        b = inputs[i + 1] if i + 1 < len(inputs) else None
        if b and a["type"] == "integer" and b["type"] == "integer" and "start_iterations" in a["key"] and "stop_iterations" in b["key"] \
                and a.get("group") == b.get("group"):
            label = base_label(a["name"])
            name = re.sub(r"(?i)start( at)? iterations?", "iterations", label)
            if name == label:
                name = label + " iterations"
            if re.match(r"(?i)^iterations\b", name):
                # 只有「start at iteration」的列：取它控制的開關（前一個布林）或下一個參數的名稱
                # 群組開頭的區間是整個群組的作用範圍；其他取它前面的開關
                first_in_group = a.get("group") and (not slots or slots[-1]["ref"].get("group") != a.get("group"))
                owner = a["group"].split(" / ")[-1] if first_in_group \
                    else (base_label(slots[-1]["name"]) if slots and slots[-1]["kind"] == "boolean" and slots[-1]["ref"].get("group") == a.get("group") else None)
                if owner and not owner.lower().startswith(("start", "stop")):
                    name = owner + " iterations"
            slots.append(OrderedDict(kind="domain", keys=[a["key"], b["key"]], name=name, ref=a))
            i += 2
            continue
        kind = {"number": "number", "integer": "integer", "boolean": "boolean", "vector3": "vector3", "vector4": "vector4", "enum": "enum"}[a["type"]]
        slots.append(OrderedDict(kind=kind, keys=[a["key"]], name=a["name"], ref=a))
        i += 1
    # 區塊
    for s in slots:
        ref = s["ref"]
        top = (ref.get("group") or "").split(" / ")[0]
        if not top:
            gate = by.get(ref.get("enabledBy") or "")
            if gate is not None and gate["default"] in ("false", "0") and not ref.get("groupToggle"):
                top = gate["name"]
        if ref.get("groupToggle") and not ref.get("group"):
            top = ""  # 頂層群組的總開關留在主要層，讓人看得到有這個功能
        s["section"] = top
        s["tier"] = "main" if not top else ("extra" if EXTRA_SECTION.search(top) else "section")
    sections = []
    for s in slots:
        if s["section"] and s["section"] not in sections:
            sections.append(s["section"])
    # 核心區塊：不是額外設定，也不是整塊都受預設關閉的開關控制 → 在預算內依序展開
    def gated(x):
        seen, e = 0, x.get("enabledBy")
        while e and e in by and seen < 10:
            if by[e]["default"] in ("false", "0"):
                return True
            e = by[e].get("enabledBy"); seen += 1
        return False
    if len(slots) <= SHOW_ALL_LIMIT:
        expanded = list(sections)
    else:
        expanded = []
        visible = sum(1 for s in slots if s["section"] == "")
        for sec in sections:
            members = [s for s in slots if s["section"] == sec]
            refs = [by[k] for s in members for k in s["keys"]]
            off_toggle = lambda r: r.get("groupToggle") and r["default"] in ("false", "0")
            core = not EXTRA_SECTION.search(sec) and not all(gated(r) or off_toggle(r) for r in refs) \
                and not (members[0]["kind"] == "boolean" and by[members[0]["keys"][0]]["default"] in ("false", "0"))
            if core and visible + len(members) <= SHOW_BUDGET:
                expanded.append(sec); visible += len(members)
        if visible == 0 and sections:
            expanded = [sections[0]]
    # 名稱去重、暱稱
    count = Counter(s["name"] for s in slots)
    seen = Counter()
    for s in slots:
        if count[s["name"]] > 1:
            if s["section"] and not s["name"].endswith(")"):
                s["name"] = f"{s['name']} ({s['section']})"
    count = Counter(s["name"] for s in slots)
    for s in slots:
        if count[s["name"]] > 1:
            seen[s["name"]] += 1
            s["name"] = f"{s['name']} {seen[s['name']]}"
    nick = Counter()
    for s in slots:
        s["nickName"] = nickname({"name": s["name"], "key": s["keys"][0]}, nick)
        del s["ref"]
    return slots, expanded


def nickname(item, used):
    words = re.findall(r"[A-Za-z0-9]+", item["name"].split(" (")[0].split(" [")[0])
    base = "".join(w[0].upper() if not w.isdigit() else w for w in words)[:4] or item["key"][:3]
    used[base] += 1
    return base if used[base] == 1 else f"{base}{used[base]}"


def assign_panels(formulas, problems):
    for f in formulas:
        hits = [(t, p) for t, p, fams in PANELS if f["family"] in fams]
        if not hits:
            problems.append(f"家族沒有面板：{f['family']} ({f['internalName']})"); f["tab"] = f["panel"] = None; continue
        f["tab"], f["panel"] = hits[0]
    for tab, panel, fams in PANELS:
        members = [f for f in formulas if f["tab"] == tab and f["panel"] == panel]
        members.sort(key=lambda f: (fams.index(f["family"]), f["listIndex"]))
        n = len(members)
        if n > PANEL_LIMIT:
            parts = -(-n // PANEL_LIMIT)
            size = -(-n // parts)
            for i, f in enumerate(members):
                f["panel"] = f"{panel} {'ABCDEFG'[i // size]}"
        for i, f in enumerate(members):
            f["panelIndex"] = i
        # 面板內以家族分段（GH exposure：primary、secondary…），拆開的 A／B 各自從頭算
        for name in sorted({f["panel"] for f in members}):
            fams_here = []
            for f in members:
                if f["panel"] == name and f["family"] not in fams_here:
                    fams_here.append(f["family"])
            for f in members:
                if f["panel"] == name:
                    f["section"] = min(fams_here.index(f["family"]), 6)


def ui_hash():
    h = hashlib.sha256()
    for p in sorted((FORMULA / "ui").glob("*.ui")):
        h.update(p.name.encode()); h.update(p.read_bytes())
    return h.hexdigest().upper()


def csharp(data):
    """每個公式一個 GH 元件類別（GH 以類別建立元件），內容只有內部名稱與固定 GUID。"""
    lines = ["// SPDX-License-Identifier: GPL-3.0-or-later",
             "// <auto-generated> 由 tools/Generate-FormulaComponents.py 產生，不要手動修改。</auto-generated>",
             "using System;", "namespace Mandelhopper.Grasshopper;", ""]
    for f in data["formulas"]:
        cls = "OfficialFormula_" + f["internalName"]
        lines.append(f'public sealed class {cls}:OfficialFormulaComponent{{public {cls}():base("{f["internalName"]}"){{}}'
                     f'public override Guid ComponentGuid=>new("{f["guid"]}");}}')
    return "\n".join(lines) + "\n"


def main():
    data, problems = build()
    text = json.dumps(data, ensure_ascii=False, indent=1) + "\n"
    code = csharp(data)
    fams = Counter(f["family"] for f in data["formulas"])
    panels = Counter((f["tab"], f["panel"]) for f in data["formulas"])
    print(f"公式元件：{len(data['formulas'])} 個")
    for (t, p), n in sorted(panels.items(), key=lambda x: (x[0][0] or "", x[0][1] or "")):
        print(f"  {t} / {p}: {n}")
    print("家族：", dict(fams))
    unlabeled = sum(1 for f in data["formulas"] for i in f["inputs"] if i["key"] in i["name"])
    print(f"輸入總數：{sum(len(f['inputs']) for f in data['formulas'])}，沒有原版標籤：{unlabeled}")
    for p in problems:
        print("問題：", p)
    if "--check" in sys.argv:
        same = all(o.exists() and o.read_bytes().decode("utf-8").replace("\r\n", "\n") == t for o, t in ((OUT, text), (OUT_CS, code)))
        print("與現有檔案相同" if same else "與現有檔案不同")
        return 0 if same else 1
    OUT.write_text(text, encoding="utf-8", newline="\n")
    OUT_CS.write_text(code, encoding="utf-8", newline="\n")
    print("已寫入", OUT.relative_to(ROOT), "與", OUT_CS.relative_to(ROOT))
    return 0


if __name__ == "__main__":
    sys.exit(main())
