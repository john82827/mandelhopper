"""Generate source-backed core compilation units; never translate a formula by hand."""
from pathlib import Path
import hashlib,json,re
root=Path(__file__).resolve().parents[1]
vendor=root/'upstream/mandelbulber2'
if not vendor.is_dir():vendor=root/'vendor/mandelbulber2/mandelbulber2'
target=root/'artifacts/official-core/generated'
target.mkdir(parents=True,exist_ok=True)
schema=json.loads((root/'src/Mandelhopper.Core/Resources/Mandelbulber234Parameters.json').read_text(encoding='utf-8'))
sources={}
def pin(path):
    data=(vendor/path).read_bytes();sources[path]=hashlib.sha256(data).hexdigest().upper();return data.decode('utf-8')
# Only platform include files are supplied locally. They do not contain mathematics.
(target/'gsl').mkdir(exist_ok=True)
(target/'gsl/gsl_sys.h').write_text('#pragma once\n#include <cmath>\ninline int gsl_finite(double x){return std::isfinite(x);}\n',encoding='utf-8')
for name in ['QString','QDir','QDebug']:(target/name).write_text('#pragma once\n',encoding='utf-8')
enum_values={}
for body in re.findall(r'enum\s+\w+\s*\{([^{}]*)\}',re.sub(r'//[^\n]*','',pin('src/fractal_enums.h'))):
    n=-1
    for item in re.sub(r'//[^\n]*','',body).split(','):
        item=item.strip()
        if not item:continue
        if '=' in item:
            key,value=map(str.strip,item.split('=',1));n=int(value)
        else:key=item;n+=1
        enum_values[key]=n
units=['src/algebra.cpp','src/common_math.cpp','src/fractal.cpp','formula/definition/abstract_fractal.cpp']
factory=[];registry=[]
def uncomment(text):return re.sub(r'/\*.*?\*/|//[^\r\n]*','',text,flags=re.S)
def member(text):return re.sub(r'\[[^\]]*\]','[]',text.replace(' ',''))
# Read-only dependency metadata for UI/migration audits. Execution always uses
# the original constructor; unresolved dataflow is reported, never guessed.
preprocess=uncomment(pin('src/fractal.cpp'))
field_keys={};edges={}
assignments=re.findall(r'(?m)^\s*([A-Za-z_]\w*(?:\[[^\]\n]+\])*(?:\.[A-Za-z_]\w*(?:\[[^\]\n]+\])*)*)\s*=\s*([^;]+);',preprocess)
for lhs,rhs in assignments:
    lhs=member(lhs);field_keys.setdefault(lhs,set());edges.setdefault(lhs,set())
    for key,index in re.findall(r'container->Get<[^>]+>\("([^"]+)"(?:,\s*([^\)]+))?\)',rhs):
        if index:field_keys[lhs].update(k for k in schema['groups']['fractal'] if re.fullmatch(re.escape(key)+r'_\d+',k))
        elif key in schema['groups']['fractal']:field_keys[lhs].add(key)
for lhs,rhs in assignments:
    edges[member(lhs)].update(member(x) for x in re.findall(r'\b\w+(?:\[[^\]\n]+\])*(?:\.\w+(?:\[[^\]\n]+\])*)+',rhs))
for lhs,rhs in re.findall(r'(?m)^\s*([\w.\[\] -]+)\.SetRotation\w*\(([^;]+)\);',preprocess):
    lhs=member(lhs.strip());field_keys.setdefault(lhs,set());edges.setdefault(lhs,set()).update(member(x) for x in re.findall(r'\b\w+(?:\[[^\]\n]+\])*(?:\.\w+(?:\[[^\]\n]+\])*)+',rhs))
for _ in range(len(edges)+1):
    changed=False
    for lhs,refs in edges.items():
        before=len(field_keys[lhs])
        for ref in refs:
            for path,keys in field_keys.items():
                if ref==path or ref.startswith(path+'.') or path.startswith(ref+'.'):field_keys[lhs].update(keys)
        changed|=len(field_keys[lhs])!=before
    if not changed:break
for key,formula in sorted(schema['formulas'].items(),key=lambda x:int(x[0])):
    code=pin(formula['source']);assert sources[formula['source']]==formula['sha256']
    cls=re.search(r'(cFractal\w+)::\1\s*\(',code)
    if not cls:raise ValueError('Missing official constructor '+formula['source'])
    factory.append(f'case {key}: return std::make_unique<{cls[1]}>();')
    units.append(formula['source'])
    info={}
    metadata_code=re.sub(r"/\*.*?\*/|//[^\r\n]*","",code,flags=re.S)
    for field,label in [('DEType','deType'),('DEFunctionType','deFunction'),('DEAnalyticFunction','analyticFunction'),('coloringFunction','coloring'),('cpixelAddition','constantPolicyValue')]:
        found=re.search(r'\b'+field+r'\s*=\s*(\w+)\s*;',metadata_code)
        if not found:raise ValueError('Missing official metadata '+formula['source']+'/'+field)
        info[label]=enum_values[found[1]]
    refs={member(x) for x in re.findall(r'fractal->(\w+(?:\[[^\]\n]+\])*(?:\.\w+(?:\[[^\]\n]+\])*)*)',metadata_code)}
    used=set();unresolved=[]
    for ref in refs:
        matches=[path for path in field_keys if ref==path or ref.startswith(path+'.') or path.startswith(ref+'.')]
        if not matches:unresolved.append(ref)
        for path in matches:used.update(field_keys[path])
    registry.append(dict(id=int(key),**formula,coreMetadata=info,parameterDependencies=sorted(used),unresolvedDependencies=sorted(unresolved)))
for path in units:pin(path)
for path in ['src/algebra.hpp','src/fractal.h','src/fractal_enums.h','src/common_math.h','formula/definition/abstract_fractal.h','formula/definition/all_fractal_definitions.h','formula/definition/all_fractal_list_enums.hpp','opencl/fractal_cl.h','opencl/opencl_algebra.h']:pin(path)
(target/'factory.inc').write_text('\n'.join(factory),encoding='utf-8')
# Keep all upstream generated field-copy code. Remove host UI header imports only.
cl=pin('opencl/fractal_cl.h')
(target/'fractal_host_cl.h').write_text(re.sub(r'\b(\w+Cl) target;',r'\1 target{};',re.sub(r'^#include[^\n]*','',cl,flags=re.M)),encoding='utf-8')
(target/'unsupported.inc').write_text('\n'.join(f'case {f["id"]}: throw std::invalid_argument("Custom formula code requires a separately validated compiler; never executed implicitly");' for f in registry if f['sourceKey']=='custom'),encoding='utf-8')
# The GPU route uses the official generated OpenCL bodies verbatim as well.
gpu=target/'Gpu';gpu.mkdir(exist_ok=True)
support='#define OPENCL_KERNEL_CODE\n#define ITERATION_WEIGHT\n#define Q_UNUSED(x) (void)(x)\n'
for path in ['opencl/defines_cl.h','opencl/opencl_typedefs.h','opencl/opencl_algebra.h','opencl/fractal_cl.h']:
    support+=pin(path)+'\n'
(gpu/'Support.cl').write_text(support,encoding='utf-8')
for f in registry:
    if f['sourceKey'] in ('none','custom'):
        f['gpuUnsupported']='Empty slot' if f['sourceKey']=='none' else 'External custom code requires explicit compilation'
        continue
    path='formula/opencl/'+f['sourceKey']+'.cl'
    code=pin(path);function=re.search(r'REAL4\s+(\w+Iteration)\(',code)
    if not function:raise ValueError('Missing official GPU entry '+path)
    f['gpuFunction']=function[1];f['gpuSource']=path;f['gpuSha256']=sources[path]
    (gpu/(str(f['id'])+'.cl')).write_bytes(code.encode('utf-8'))
# Reuse the official final-DE dispatcher as shared core code, not per-formula rules.
compute=pin('opencl/engines/compute_fractal.cl')
start=compute.index('switch (consts->sequence.DEAnalyticFunction[sequence])')
begin=compute.index('{',start);depth=1;end=begin
while depth:
    end+=1;depth+=(compute[end]=='{')-(compute[end]=='}')
sequence=pin('opencl/fractal_sequence_cl.h')
enum=re.search(r'typedef enum\s*\{[^{}]*\}\s*enumDEAnalyticFunctionCl;',sequence)[0]
distance=enum+'\nfloat mhoc_final_distance(float4 z,__constant sFractalCl*fractal,sExtendedAuxCl aux,int mode){float dist=0;aux.r=length(z);switch(mode)'+compute[begin:end+1]+'return dist;}\n'
(gpu/'Distance.cl').write_bytes(distance.encode('utf-8'))
(target/'unity.cpp').write_text('#include "platform.hpp"\n'+''.join(f'#include "{path}"\n' for path in units)+'\n#include "api.cpp"\n',encoding='utf-8')
# Bind managed registry, defaults and host transport to the native build.
adapter_paths=['src/Mandelhopper.OfficialCore/Native/platform.hpp','src/Mandelhopper.OfficialCore/Native/api.cpp','src/Mandelhopper.OfficialCore/Native/opencl_abi.hpp','src/Mandelhopper.Core/Resources/Mandelbulber234Parameters.json','tools/Generate-OfficialCore.py']
adapters={p:hashlib.sha256((root/p).read_bytes()).hexdigest().upper() for p in adapter_paths}
contract=hashlib.sha256(json.dumps(dict(abi=1,sources=sources,adapters=adapters),sort_keys=True,separators=(',',':')).encode('utf-8')).hexdigest().upper()
(target/'contract.inc').write_text('"'+contract+'"',encoding='utf-8')
(target/'registry.json').write_text(json.dumps(dict(upstream=schema['upstreamCommit'],contract=contract,adapters=adapters,sources=sources,formulas=registry),ensure_ascii=False,indent=2),encoding='utf-8')
print(f'Generated {len(registry)} official constructors/formulas from pinned source; no custom formula bodies')
