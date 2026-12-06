# SPDX-License-Identifier: GPL-3.0-or-later
# Generates <out>/generated/extracted.inc and <out>/generated/contract.inc.
#  extracted.inc: the host-side preparation methods of the pinned upstream
#  cOpenClEngineRenderFractal (opencl_engine_render_fractal.cpp), copied verbatim into
#  MhOfficialHost. Only the class scope and the Qt signal emission are rewritten.
#  contract.inc: SHA256 over the upstream commit, every compiled upstream file, the
#  kernel sources under opencl/ and formula/opencl/, and this adapter's own files.
# usage: python generate.py <vendor root> <out dir>
import hashlib, json, pathlib, re, sys
here = pathlib.Path(__file__).resolve().parent
vendor = pathlib.Path(sys.argv[1]).resolve(); out = pathlib.Path(sys.argv[2]).resolve() / 'generated'
out.mkdir(parents=True, exist_ok=True)

src = (vendor / 'src/opencl_engine_render_fractal.cpp').read_text(encoding='utf-8')
names = ['toCamelCase', 'CreateListOfHeaderFiles', 'CreateListOfIncludes', 'LoadSourceWithMainEngine',
         'SetParametersForDistanceEstimationMethod', 'CreateListOfUsedFormulas', 'SetParametersForPerspectiveProjection',
         'SetParametersForShaders', 'SetParametersForStereoscopic', 'SetParametersAndDataForTextures',
         'SetParametersAndDataForMaterials', 'DynamicDataForAOVectors', 'SetParametersForIterationWeight', 'SetParameters',
         # Monte Carlo / tile host processing of RenderMulti (driven per tile from managed code)
         'MCMixColor', 'PutMultiPixel', 'PutMultiPixelOptional', 'MixChannels', 'ConcurentProcessTile',
         'calculateOptimalTileSequence', 'sortByCenterDistanceAsc']
# The only behavioural edit: Mandelhopper has no network rendering (gNetRender is null).
patches = [('if (gNetRender->IsServer())', 'if (false) // Mandelhopper: no network rendering (generate.py)')]
lines = src.split('\n'); parts = []
for name in names:
    start = next(i for i, l in enumerate(lines) if re.match(r'^[A-Za-z].*\bcOpenClEngineRenderFractal::' + name + r'\(', l))
    end = next(i for i in range(start + 1, len(lines)) if lines[i] == '}')
    body = '\n'.join(lines[start:end + 1]).replace('cOpenClEngineRenderFractal::', 'MhOfficialHost::')
    body = re.sub(r'\bemit\s+showErrorMessage\(', 'mh_show_error(', body)
    for old, new in patches:
        body = body.replace(old, new)
    parts.append(f'// ---- {name} (verbatim, opencl_engine_render_fractal.cpp lines {start + 1}-{end + 1})\n' + body)
(out / 'extracted.inc').write_text('\n\n'.join(parts) + '\n', encoding='utf-8')

# 原版 nebula 引擎（opencl_engine_render_nebula.cpp）的主機端準備：同樣逐字抽出，類別改成 MhNebulaHost
nsrc = (vendor / 'src/opencl_engine_render_nebula.cpp').read_text(encoding='utf-8')
nlines = nsrc.split('\n'); nparts = []
nnames = ['SetParameters', 'CreateListOfHeaderFiles', 'CreateListOfIncludes', 'toCamelCase']
for name in nnames:
    start = next(i for i, l in enumerate(nlines) if re.match(r'^[A-Za-z].*\bcOpenClEngineRenderNebula::' + name + r'\(', l))
    end = next(i for i in range(start + 1, len(nlines)) if nlines[i] == '}')
    body = '\n'.join(nlines[start:end + 1]).replace('cOpenClEngineRenderNebula::', 'MhNebulaHost::')
    body = re.sub(r'\bemit\s+showErrorMessage\(', 'mh_show_error(', body)
    nparts.append(f'// ---- {name} (verbatim, opencl_engine_render_nebula.cpp lines {start + 1}-{end + 1})\n' + body)
(out / 'extracted_nebula.inc').write_text('\n\n'.join(nparts) + '\n', encoding='utf-8')
names = names + ['nebula:' + n for n in nnames]

lock = json.loads((here.parents[1] / 'UPSTREAM.lock.json').read_text(encoding='utf-8'))
h = hashlib.sha256(); h.update(('upstream ' + lock['commit'] + '\n').encode())
files = [vendor / u for u in (here / 'units.txt').read_text().split() if not u.startswith('#')]
files += [vendor / 'src/opencl_engine_render_nebula.cpp']
files += sorted((vendor / 'opencl').rglob('*.*')) + sorted((vendor / 'formula/opencl').glob('*.cl'))
files += [here / n for n in ('host.cpp', 'stubs.cpp', 'units.txt', 'moc.txt', 'Makefile', 'generate.py')]
for f in files:
    h.update((f.relative_to(vendor).as_posix() if f.is_relative_to(vendor) else f.name).encode())
    h.update(hashlib.sha256(f.read_bytes()).digest())
contract = 'mandelhopper-official-kernel/1 upstream ' + lock['tag'] + ' ' + lock['commit'][:12] + ' sha256 ' + h.hexdigest()
(out / 'contract.inc').write_text('"' + contract + '"\n', encoding='utf-8')
print('已抽出原版方法', len(names), '個；合約：', contract)
