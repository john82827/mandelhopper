# SPDX-License-Identifier: GPL-3.0-or-later
# Mandelhopper 1.0.0（第一個公開版本，Food4Rhino）打包。
# 打包資料夾放在 C:\mandelhopper（可用環境變數 MANDELHOPPER_RELEASE_ROOT 改位置），結構：
#   package\    Yak 的內容（manifest.yml、icon.png、執行檔、OfficialKernel、UserObjects、Licenses、Examples）
#   dist\       Yak 套件
#   source\     GPL 對應原始碼
#   icon\       各尺寸圖示
# 範例 GH／3dm 由 GhFileUpgrade 另外產生（--set-strings、--3dm-minimal，見 docs/RELEASE_1.0.0.md），本腳本只檢查。
#   python -X utf8 tools/Build-Release100Delivery.py stage     執行檔、原版 OpenCL 與貼圖、Cluster、授權、範例 .fract 與目錄
#   python -X utf8 tools/Build-Release100Delivery.py yak       在 package 內執行 Yak build，套件移到 dist
#   python -X utf8 tools/Build-Release100Delivery.py verify    比對套件內容的雜湊並掃描個人路徑 -> artifacts/release100/package-verified.json
#   python -X utf8 tools/Build-Release100Delivery.py source    GPL 原始碼包（git HEAD 的公開部分 + 鎖定的 Mandelbulber 2.34）-> source\
import hashlib, json, os, re, shutil, subprocess, sys, zipfile
from pathlib import Path

VERSION = '1.0.0'
r = Path(__file__).resolve().parents[1]
release_root = Path(os.environ.get('MANDELHOPPER_RELEASE_ROOT', r'C:\mandelhopper'))
package = release_root / 'package'
dist = release_root / 'dist'
a = r / 'artifacts/release100'
release = r / 'src/Mandelhopper.Grasshopper/bin/Release/net8.0-windows'
orbit_release = r / 'src/Mandelhopper.Orbit.Grasshopper/bin/Release/net8.0-windows'
clusters = r / 'artifacts/formula-components/clusters-100'
vendor = r / 'vendor/mandelbulber2/mandelbulber2'
examples_src = vendor / 'deploy/share/mandelbulber2/examples'
old_licenses = r / 'dist/0.3.77/stage/Licenses/OfficialCore'
msys_licenses = Path(r'C:\msys64\ucrt64\share\licenses')
qt_licenses = Path(r'C:\msys64\ucrt64\qt6-static\share\licenses\qt6')
gh_upgrade = r / 'tools/GhFileUpgrade/bin/Release/net8.0-windows/GhFileUpgrade.exe'
yak_exe = Path(r'C:\Program Files\Rhino 8\System\Yak.exe')
sha = lambda b: hashlib.sha256(b).hexdigest().upper()

RUNTIME = {
    'Mandelhopper.Backends.OpenCl.dll': release, 'Mandelhopper.Backends.OpenCl.pdb': release,
    'Mandelhopper.Core.dll': release, 'Mandelhopper.Core.pdb': release,
    'Mandelhopper.Grasshopper.gha': release, 'Mandelhopper.Grasshopper.pdb': release, 'Mandelhopper.Grasshopper.deps.json': release,
    'Mandelhopper.OfficialCore.dll': release, 'Mandelhopper.OfficialCore.pdb': release, 'Mandelhopper.OfficialCore.Native.dll': release,
    'Mandelhopper.OfficialKernel.Native.dll': release,
    'Mandelhopper.Orbit.dll': release, 'Mandelhopper.Orbit.pdb': release,
    'Mandelhopper.Orbit.Grasshopper.gha': orbit_release, 'Mandelhopper.Orbit.Grasshopper.pdb': orbit_release, 'Mandelhopper.Orbit.Grasshopper.deps.json': orbit_release,
}
# 原生 DLL 靜態連結的函式庫（MSYS2 套件的授權資料夾名稱）
THIRD_PARTY = ['gsl', 'libpng', 'harfbuzz', 'freetype', 'bzip2', 'brotli', 'glib2', 'gettext-runtime', 'graphite2',
               'pcre2', 'libb2', 'zlib', 'openssl', 'libiconv', 'libgomp', 'libstdc++']
# 個人資料夾的跡象：使用者資料夾、OneDrive、桌面，加上目前的 Windows 使用者名稱與這個工作區的資料夾名稱（執行時取得，不寫死在檔案裡）
MACHINE_WORDS = [w for w in {os.environ.get('USERNAME', ''), r.parent.name, r.parent.parent.name} if len(w) >= 3]
PRIVATE_WORDS = MACHINE_WORDS + ['OneDrive']
PERSONAL = re.compile(b'|'.join([re.escape(w.encode('utf-8')) for w in PRIVATE_WORDS] + [rb'[\x5c/]Users[\x5c/]', rb'[\x5c/]Desktop[\x5c/]']), re.I)
PERSONAL16 = [w.encode('utf-16-le') for w in PRIVATE_WORDS]

def shared_files():
    for sub in ('opencl', 'formula/opencl'):
        for p in sorted((vendor / sub).rglob('*')):
            if p.is_file():
                yield p, 'OfficialKernel/' + p.relative_to(vendor).as_posix()
    for p in sorted((vendor / 'deploy/share/mandelbulber2/textures').rglob('*')):
        if p.is_file():
            yield p, 'OfficialKernel/textures/' + p.relative_to(vendor / 'deploy/share/mandelbulber2/textures').as_posix()

ABS = re.compile(rb'^([a-z0-9_]+) ((?:[A-Za-z]:[\x5c/]|/home/|/Users/)[^;\r\n]*);', re.M)
KEYFRAMES = re.compile(rb'^anim_keyframe_dir [^\r\n]*\r?\n', re.M)

def portable_fract(b):
    """上游範例裡作者電腦上的絕對路徑改成 $SHARED_DIR 相對路徑；關鍵影格資料夾（只用於動畫輸出）整行移除。"""
    b = KEYFRAMES.sub(b'', b)
    b = b.replace(b' /usr/share/mandelbulber2/', b' $SHARED_DIR/')
    def fix(m):
        name = re.split(rb'[\x5c/]', m.group(2))[-1]
        folder = b'sounds' if m.group(1).startswith(b'animsound_') else b'textures'
        return m.group(1) + b' $SHARED_DIR/' + folder + b'/' + name + b';'
    return ABS.sub(fix, b)

def stage():
    assert not list(dist.glob(f'mandelhopper-{VERSION}-*.yak')), '已有同版本的 Yak，不覆寫'
    assert not (package / 'manifest.yml').exists(), 'package 已暫存過；要重來請先把 package 內除了 Examples 以外的內容移走'
    for name in ('Mandelhopper Example.gh', 'Mandelhopper Example.3dm'):
        assert (package / 'Examples' / name).exists(), f'缺少範例：{name}（先用 GhFileUpgrade 產生）'
    users = sorted(clusters.glob('*.ghuser'))
    assert len(users) == 14, f'02 Clusters 應有 14 個，找到 {len(users)}'
    a.mkdir(parents=True, exist_ok=True)
    hashes = {}
    def put(src, rel):
        dst = package / rel; dst.parent.mkdir(parents=True, exist_ok=True); shutil.copyfile(src, dst); hashes[rel] = sha(dst.read_bytes())
    for name, src in RUNTIME.items(): put(src / name, name)
    put(orbit_release / 'Mandelhopper.Orbit.Grasshopper.gha', 'Mandelhopper.Orbit.Grasshopper.dll')
    for src, rel in shared_files(): put(src, rel)
    assert (package / 'OfficialKernel/opencl/engines/full_engine.cl').exists()
    for p in users: put(p, 'UserObjects/' + p.name)
    # 授權
    put(r / 'LICENSE', 'LICENSE')
    put(r / 'UPSTREAM.lock.json', 'UPSTREAM.lock.json')
    put(r / 'docs/THIRD_PARTY_NOTICES_1.0.0.md', 'Licenses/THIRD_PARTY_NOTICES.md')
    for p in sorted(old_licenses.rglob('*')):
        if p.is_file() and p.name != 'THIRD_PARTY_OFFICIAL_CORE.md':
            put(p, 'Licenses/OfficialCore/' + p.relative_to(old_licenses).as_posix())
    for name in THIRD_PARTY:
        for p in sorted((msys_licenses / name).rglob('*')):
            if p.is_file(): put(p, f'Licenses/ThirdParty/{name}/' + p.relative_to(msys_licenses / name).as_posix())
    for p in sorted(qt_licenses.glob('*.txt')): put(p, 'Licenses/ThirdParty/qt6/' + p.name)
    # 說明與圖示
    put(r / 'docs/PACKAGE_README_1.0.0.md', 'README.md')
    put(r / 'tools/Icons/plugin/mandelhopper-icon-256.png', 'icon.png')
    (package / 'manifest.yml').write_text('\n'.join([
        '---', 'name: mandelhopper', f'version: {VERSION}', 'authors:', '- Mandelhopper contributors',
        'description: >-',
        '  Mandelbulber 2.34 fractals in Grasshopper. Original formula components (438), nine-slot hybrids',
        '  and the official Mandelbulber OpenCL kernel for viewport preview and image capture. Includes the',
        '  742 Mandelbulber example scenes. Requires an OpenCL GPU. GPL-3.0-or-later.',
        'icon: icon.png',
        'keywords:', '- fractal', '- mandelbulber', '- mandelbulb', '- opencl', '- raymarching', '- grasshopper',
        '- guid:c7b28e0d-c6b3-44f5-aacf-880a20f13c96', '- guid:75bab5a4-2440-59a7-9f99-0c4c39f3b579',
        'platform: win', '']), encoding='utf-8')
    # 範例：742 個上游 .fract（路徑可攜化）、目錄、輸出資料夾佔位
    fract = package / 'Examples/fract'
    assert not fract.exists() or not any(fract.iterdir()), 'Examples/fract 已有內容'
    changed = 0
    for p in sorted(examples_src.rglob('*.fract')):
        b = p.read_bytes(); n = portable_fract(b); changed += n != b
        dst = fract / p.relative_to(examples_src); dst.parent.mkdir(parents=True, exist_ok=True); dst.write_bytes(n)
        hashes['Examples/fract/' + p.relative_to(examples_src).as_posix()] = sha(n)
    put(r / 'docs/EXAMPLES_README_1.0.0.md', 'Examples/README.md')
    # 1.0.0：不再放 Examples/output（相對輸出路徑改為 .gh 旁或「文件\Mandelhopper」，不寫進套件資料夾）
    assert not (package / 'Examples/output').exists(), 'package 不應有 Examples/output'
    (a / 'stage-hashes.json').write_text(json.dumps(hashes, indent=2, ensure_ascii=False), encoding='utf-8')
    print(f'已暫存 {len(hashes)} 個檔案（範例 .fract 修改路徑 {changed} 個）：{package}')
    print('下一步：python -X utf8 tools/Build-Release100Delivery.py catalog')

def catalog():
    """以 0.3.76 的 742 項目錄為底，路徑改成相對、雜湊重算，再用 GhFileUpgrade 以最終的 Core 重新驗證。"""
    base = r / 'dist/0.3.77/stage/Examples/FractCoverage376/catalog.json'
    prefix = str(examples_src).replace('/', '\\') + '\\'
    d = json.loads(base.read_text(encoding='utf-8-sig'))
    entries = []
    for e in d['entries']:
        rel = 'fract/' + e['path'][len(prefix):].replace('\\', '/')
        assert e['path'].startswith(prefix) and (package / 'Examples' / rel).exists(), e['path']
        entries.append(dict(e, path=rel, sourceSha256=sha((package / 'Examples' / rel).read_bytes()), missingImageWarnings=[]))
    seed = a / 'catalog.seed.json'
    seed.write_text(json.dumps(dict(coreSha256='', sharedDirectory='../OfficialKernel', entries=entries), indent=2, ensure_ascii=False), encoding='utf-8')
    target = package / 'Examples/catalog.json'
    if target.exists(): target.unlink()
    # 目錄檔放在 Examples，種子檔的相對路徑要以 Examples 為基準
    tmp_seed = package / 'Examples/catalog.seed.json'; shutil.copyfile(seed, tmp_seed)
    try:
        subprocess.run([str(gh_upgrade), '--refresh-catalog', str(tmp_seed), '--out', str(target)], check=True)
    finally:
        tmp_seed.unlink()
    core = sha((package / 'Mandelhopper.Core.dll').read_bytes())
    cat = json.loads(target.read_text(encoding='utf-8'))
    assert cat['coreSha256'].upper() == core, '目錄的 Core 雜湊與套件內的 Core.dll 不同（GhFileUpgrade 要用同一份原始碼重建）'
    print(f"目錄：{len(cat['entries'])} 項、可用 {sum(e['ready'] for e in cat['entries'])}")

def yak():
    assert yak_exe.exists() and (package / 'manifest.yml').exists() and (package / 'Examples/catalog.json').exists()
    assert not list(dist.glob(f'mandelhopper-{VERSION}-*.yak')), '已有同版本的 Yak，不覆寫'
    subprocess.run([str(yak_exe), 'build', '--platform', 'win'], cwd=package, check=True)
    built = sorted(package.glob(f'mandelhopper-{VERSION}-*.yak'))
    assert len(built) == 1, built
    dist.mkdir(parents=True, exist_ok=True)
    shutil.move(str(built[0]), dist / built[0].name)
    print('Yak：', dist / built[0].name)

def verify():
    hashes = json.loads((a / 'stage-hashes.json').read_text(encoding='utf-8'))
    found = sorted(dist.glob(f'mandelhopper-{VERSION}-*.yak'))
    assert len(found) == 1, found
    yak_path = found[0]
    personal = []
    with zipfile.ZipFile(yak_path) as z:
        assert z.testzip() is None
        names = set(z.namelist())
        for n, h in hashes.items():
            assert n in names, '套件缺少：' + n
            assert sha(z.read(n)) == h, '雜湊不符：' + n
        for n in names:
            b = z.read(n)
            if n.endswith(('.gh', '.ghuser')): continue  # 壓縮過的 GH 檔另外用 GhFileUpgrade --strings 檢查
            if PERSONAL.search(b) or any(w in b for w in PERSONAL16): personal.append(n)
        examples = sorted(n for n in names if n.startswith('Examples/') and not n.startswith('Examples/fract/'))
        fracts = sum(1 for n in names if n.startswith('Examples/fract/') and n.endswith('.fract'))
        assert fracts == 742, fracts
        manifest = z.read('manifest.yml').decode('utf-8')  # Yak 會重新排版 manifest，只檢查內容
        assert f'version: {VERSION}' in manifest and 'icon: icon.png' in manifest and 'guid:c7b28e0d' in manifest, manifest
    allowed = {'Licenses/OfficialCore/source-registry.json'}
    personal = [n for n in personal if n not in allowed]
    receipt = dict(version=VERSION, yak=yak_path.name, sha256=sha(yak_path.read_bytes()), files=len(names), checkedHashes=len(hashes),
                   fractExamples=fracts, examples=examples, personalPathHits=personal)
    (a / 'package-verified.json').write_text(json.dumps(receipt, indent=2, ensure_ascii=False), encoding='utf-8')
    print(json.dumps(receipt, indent=2, ensure_ascii=False))
    assert not personal, '套件內仍有個人路徑'

# 公開原始碼包只放建置需要的部分；內部文件（docs、交接）與含本機資料的測試（tests/GhChecks）不放
SOURCE_PATHS = ['LICENSE', 'UPSTREAM.lock.json', '.gitignore', 'src', 'tests', 'tools/Icons', 'tools/GhFileUpgrade',
                'tools/Build-OfficialCore.ps1', 'tools/Build-OfficialKernel.ps1', 'tools/Generate-OfficialCore.py',
                'tools/Generate-FormulaComponents.py', 'tools/Extract-Fract136Schema.py', 'tools/Extract-ParameterGroups310.py',
                'tools/Build-Release100Delivery.py']
SOURCE_EXCLUDE = ['tests/GhChecks']

def source():
    out = release_root / 'source'; out.mkdir(parents=True, exist_ok=True)
    own = out / f'mandelhopper-{VERSION}-source.zip'
    upstream = out / 'mandelbulber2-2.34-109fd69-source.zip'
    assert not own.exists() and not upstream.exists(), '原始碼包已存在，不覆寫'
    assert not subprocess.run(['git', 'status', '--porcelain', '--', *SOURCE_PATHS], cwd=r, capture_output=True, text=True, check=True).stdout.strip(), '原始碼有未提交的變更，先 commit'
    prefix = f'mandelhopper-{VERSION}/'
    spec = SOURCE_PATHS + [f':(exclude){p}' for p in SOURCE_EXCLUDE]
    subprocess.run(['git', 'archive', '--format=zip', f'--prefix={prefix}', '-o', str(own), 'HEAD', '--', *spec], cwd=r, check=True)
    with zipfile.ZipFile(own, 'a', zipfile.ZIP_DEFLATED) as z:
        z.write(r / 'docs/SOURCE_README_1.0.0.md', prefix + 'README.md')
        z.write(r / 'docs/THIRD_PARTY_NOTICES_1.0.0.md', prefix + 'THIRD_PARTY_NOTICES.md')
    commit = json.loads((r / 'UPSTREAM.lock.json').read_text(encoding='utf-8'))['commit']
    up = r / 'vendor/mandelbulber2'
    assert subprocess.run(['git', 'rev-parse', 'HEAD'], cwd=up, capture_output=True, text=True, check=True).stdout.strip() == commit
    subprocess.run(['git', 'archive', '--format=zip', f'--prefix={prefix}vendor/mandelbulber2/', '-o', str(upstream), commit], cwd=up, check=True)
    hits = []
    with zipfile.ZipFile(own) as z:
        for n in z.namelist():
            b = z.read(n)
            # 原始碼只查這台電腦的名稱與使用者資料夾路徑（偵測規則本身會寫到 OneDrive 這類通用字）
            if any(w.encode('utf-8') in b or w.encode('utf-16-le') in b for w in MACHINE_WORDS) or re.search(rb'[A-Za-z]:[\x5c/]Users[\x5c/]', b): hits.append(n)
    receipt = dict(version=VERSION, source=own.name, sourceSha256=sha(own.read_bytes()), upstream=upstream.name,
                   upstreamSha256=sha(upstream.read_bytes()), upstreamCommit=commit, personalPathHits=hits)
    (a / 'source-verified.json').write_text(json.dumps(receipt, indent=2, ensure_ascii=False), encoding='utf-8')
    print(json.dumps(receipt, indent=2, ensure_ascii=False))
    assert not hits, '原始碼包內仍有個人路徑'

{'stage': stage, 'catalog': catalog, 'yak': yak, 'verify': verify, 'source': source}[sys.argv[1]]()
