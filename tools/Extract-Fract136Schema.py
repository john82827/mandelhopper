# SPDX-License-Identifier: GPL-3.0-or-later
# Extract parameter declarations from pinned Mandelbulber2.34; never execute C++.
from pathlib import Path
import re,json,hashlib,ast,operator
r=Path(__file__).resolve().parents[1];u=r/'vendor/mandelbulber2/mandelbulber2';p=u/'src/initparameters.cpp';raw=p.read_text(encoding='utf-8');source=re.sub(r'/\*.*?\*/|//[^\n]*','',raw,flags=re.S)
def split(s):
 out=[];start=0;depth=0;quoted=False;escape=False
 for i,c in enumerate(s):
  if quoted:
   if escape:escape=False
   elif c=='\\':escape=True
   elif c=='"':quoted=False
  elif c=='"':quoted=True
  elif c in '({[':depth+=1
  elif c in ')}]':depth-=1
  elif c==',' and depth==0:out.append(s[start:i].strip());start=i+1
 out.append(s[start:].strip());return out
def end(s,at):
 depth=0;quoted=False;escape=False
 for i in range(at,len(s)):
  c=s[i]
  if quoted:
   if escape:escape=False
   elif c=='\\':escape=True
   elif c=='"':quoted=False
  elif c=='"':quoted=True
  elif c=='(':depth+=1
  elif c==')':
   depth-=1
   if depth==0:return i
 raise ValueError('unclosed declaration')
mathops={ast.Add:operator.add,ast.Sub:operator.sub,ast.Mult:operator.mul,ast.Div:operator.truediv,ast.USub:operator.neg,ast.UAdd:operator.pos}
def numeric(s):
 s=s.strip();s=re.sub(r'(?<=\d)[fF]\b','',s)
 def ev(n):
  if isinstance(n,ast.Constant) and isinstance(n.value,(int,float)):return n.value
  if isinstance(n,ast.UnaryOp) and type(n.op) in mathops:return mathops[type(n.op)](ev(n.operand))
  if isinstance(n,ast.BinOp) and type(n.op) in mathops:return mathops[type(n.op)](ev(n.left),ev(n.right))
  raise ValueError()
 try:return ev(ast.parse(s,mode='eval').body)
 except (ValueError,SyntaxError,ZeroDivisionError):return None
# C++ enum values are only resolved where explicit arithmetic/literals are known.
enums={};enum_groups=[]
for f in list((u/'formula/definition').glob('all_fractal_list_enums.hpp'))+sorted((u/'src').glob('*.h'))+sorted((u/'src').glob('*.hpp')):
 if not f.exists():continue
 text=re.sub(r'/\*.*?\*/|//[^\n]*','',f.read_text(encoding='utf-8'),flags=re.S)
 for block in re.finditer(r'enum\s+(?:class\s+)?\w*\s*\{([^}]*)\}',text,re.S):
  value=-1;members=[]
  for part in split(block.group(1)):
   m=re.match(r'^(\w+)(?:\s*=\s*(.*))?$',part,re.S)
   if not m:continue
   if m[2] is not None:
    v=numeric(m[2]);v=enums.get(m[2].strip()) if v is None else v
    if v is None:continue
    value=int(v)
   else:value+=1
   enums.setdefault(m[1],value);members.append((m[1],value))
  if members:enum_groups.append(members)
def resolve(s):
 s=s.strip()
 # C++ concatenates adjacent string literals, including multiline QString defaults.
 if re.fullmatch(r'QString\(\s*(?:"(?:[^"\\]|\\.)*"\s*)+\)',s,re.S):
  return ''.join(json.loads(x) for x in re.findall(r'"(?:[^"\\]|\\.)*"',s))
 if s in ('true','false'):return s
 if s.startswith('CVector') or s.startswith('sRGB('):
  a=s.index('(');b=end(s,a);vals=[numeric(x) for x in split(s[a+1:b])]
  if any(v is None for v in vals):return None
  return ' '.join(format(int(v),'x') if s.startswith('sRGB') else format(v,'.17g') for v in vals)
 if s.startswith('QString()'):return ''
 m=re.fullmatch(r'(?:QString\()?"((?:[^"\\]|\\.)*)"\)?',s,re.S)
 if m:
  try:return json.loads('"'+m[1]+'"')
  except json.JSONDecodeError:return None
 if 'systemDirectories.sharedDir' in s:
  pieces=re.findall(r'"([^"\n]*)"',s);return '$SHARED_DIR/'+'/'.join(pieces)
 m=re.fullmatch(r'int\((?:(?:\w+)::)?(\w+)\)',s)
 if m and m[1] in enums:return str(enums[m[1]])
 n=numeric(s)
 return None if n is None else format(n,'.17g')
loop_pattern=re.compile(r'for\s*\(\s*int\s+(\w+)\s*=\s*(\d+)\s*;\s*\1\s*(<=|<)\s*(NUMBER_OF_FRACTALS|IFS_VECTOR_COUNT|\d+)\s*;[^)]*\)')
loops=list(loop_pattern.finditer(source));scope_stack=[];scan_position=0;scan_quoted=False;scan_escape=False
def loop_at_end(pos):
 for m in reversed(loops):
  if m.end()>pos:continue
  if source[m.end():pos].strip():return None
  maximum=9 if m[4] in ('NUMBER_OF_FRACTALS','IFS_VECTOR_COUNT') else int(m[4]);maximum-=0 if m[3]=='<=' else 1
  return (m[1],range(int(m[2]),maximum+1))
 return None
def loop_values(pos):
 global scan_position,scan_quoted,scan_escape
 while scan_position<pos:
  c=source[scan_position]
  if scan_quoted:
   if scan_escape:scan_escape=False
   elif c=='\\':scan_escape=True
   elif c=='"':scan_quoted=False
  elif c=='"':scan_quoted=True
  elif c=='{':scope_stack.append(loop_at_end(scan_position))
  elif c=='}' and scope_stack:scope_stack.pop()
  scan_position+=1
 result={v[0]:v[1] for v in scope_stack if v is not None};single=loop_at_end(pos)
 if single is not None:result[single[0]]=single[1]
 return result
functions=[]
for group,name in [('main','InitParams'),('fractal','InitFractalParams'),('primitive','InitPrimitiveParams'),('material','InitMaterialParams'),('light','InitLightParams')]:
 m=re.search(r'void\s+'+name+r'\s*\(',source);functions.append((m.start(),group))
functions.sort();groups={k:{} for _,k in functions};unresolved=[];primitive_groups={}
# Named literal QStringLists are official enum declarations too. Resolve only
# preceding declarations inside the same Init* function; never evaluate C++.
named_lists=[]
for declaration in re.finditer(r'QStringList\s+(\w+)\s*(?:\(\s*\{([^{}]*)\}\s*\)|=\s*\{([^{}]*)\})\s*;',source,re.S):
 entries=split(declaration[2] if declaration[2] is not None else declaration[3])
 if not entries or not all(re.fullmatch(r'"(?:[^"\\]|\\.)*"',entry) for entry in entries):continue
 named_lists.append((declaration.start(),declaration[1],[json.loads(entry) for entry in entries]))

for m in re.finditer(r'par->addParam\s*\(',source):
 group=next((g for (at,g),(to,_) in zip(functions,functions[1:]+[(len(source),'')]) if at<=m.start()<to),None)
 if group is None:continue
 a=source.index('(',m.start());b=end(source,a);args=split(source[a+1:b]);morph=next((i for i,v in enumerate(args) if v.startswith('morph')),None)
 if morph is None or morph<2:continue
 keyarg=args[0];keymatch=re.search(r'"([^"\n]+)"',keyarg)
 if not keymatch:continue
 key=keymatch[1].lstrip("_") if group=="primitive" else keymatch[1];indexed=morph in (3,5);default=args[2] if indexed else args[1];value=resolve(default);options=[]
 for arg in args[morph+2:]:
  if arg.startswith('QStringList'):
   options=re.findall(r'"([^"\n]*)"',arg)
  elif re.fullmatch(r'\w+',arg):
   scope=max(at for at,g in functions if at<=m.start())
   candidates=[values for pos,name,values in named_lists if scope<=pos<m.start() and name==arg]
   if candidates:options=candidates[-1]
  if options and value is not None:
   index=numeric(value)
   if index is None or index!=int(index) or not 0<=int(index)<len(options):raise ValueError('Invalid official enum default: '+key)
   value=options[int(index)]
 kind="enum" if options else "color" if default.startswith("sRGB(") else "vector" if default.startswith("CVector") else "boolean" if default in ("true","false") or "? true : false" in default else "number" if numeric(default) is not None or re.fullmatch(r"int\([A-Za-z0-9_:]+\)",default) else "string" if value is not None else "unresolved"
 value_type=kind
 if kind=='number':value_type='integer' if re.fullmatch(r'int\([A-Za-z0-9_:]+\)',default) or isinstance(numeric(default),int) else 'float'
 if kind=='vector':value_type='vector4' if default.startswith('CVector4') else 'vector3'
 entry=dict(default=value,cpp=default,options=options,kind=kind,storageClass=args[morph+1],valueType=value_type)
 if morph in (4,5):
  offset=2 if indexed else 1
  entry.update(minimum=resolve(args[offset+1]),maximum=resolve(args[offset+2]),minimumCpp=args[offset+1],maximumCpp=args[offset+2])
 if options:entry['choices']=[dict(name=o,value=o) for o in options]
 else:
  enum_symbol=re.fullmatch(r'int\((?:(?:\w+)::)?(\w+)\)',default)
  matches=[g for g in enum_groups if enum_symbol and any(n==enum_symbol[1] for n,v in g)]
  if len(matches)==1:
   choices=[];seen_values=set()
   for n,v in matches[0]:
    if n.startswith('numberOf') or n.lower() in ('count','last','invalid') or v in seen_values:continue
    choices.append(dict(name=n,value=str(v)));seen_values.add(v)
   if choices:entry['choices']=choices
 if indexed:
  # Explicit1 or runtime formula index; getters only query declared slot ranges.
  index=numeric(args[1]);active=loop_values(m.start());keys=[]
  if index is not None:keys=[key+'_'+str(int(index))]
  else:
   for variable,values in active.items():
    if re.search(r'\b'+re.escape(variable)+r'\b',args[1]):
     for v in values:
      number=numeric(re.sub(r'\b'+re.escape(variable)+r'\b',str(v),args[1]))
      if number is not None:keys.append(key+'_'+str(int(number)))
   if not keys:unresolved.append(dict(group=group,key=key,cpp='Unresolved parameter index: '+args[1]))
 else:keys=[key]
 for k in keys:
  groups[group][k]=entry
  if group=='primitive':
   function_start=next(at for at,g in functions if g=='primitive')
   cases=re.findall(r'case\s+fractal::obj(\w+)\s*:',source[function_start:m.start()])
   primitive_groups.setdefault(cases[-1].lower() if cases else 'common',{})[k]=entry
 if value is None:unresolved.append(dict(group=group,key=key,cpp=default))
# Runtime-dependent light defaults in InitLightParams' switch(lightId).
light_defaults={1:('0 0 0','1','ffff ffff ffff'),2:('3 -3 3','.325','b2c1 d181 e86a'),3:('-3 -3 0','.25','f59b da0a c3a3'),4:('-3 3 -1','.75','fd74 fda0 bed0'),5:('0 -1 -3','.5','cde0 f41c b256')}
# Source integer colors are converted below to avoid hand-copied hexadecimal drift.
colors={1:[65535,65535,65535],2:[45761,53633,59498],3:[62875,55818,50083],4:[64884,64928,48848],5:[52704,62492,45654]}
overrides={}
for i,(position,intensity,_) in light_defaults.items():overrides[str(i)]=dict(position=position,target=position,intensity=intensity,color=' '.join(format(c,'x') for c in colors[i]),enabled='true' if i==1 else 'false',relative_position='true' if i==1 else 'false',rotation='-45 45 0' if i==1 else '0 0 0',type='directional' if i==1 else 'point',name='Light #'+str(i))
overrides["0"]=dict(position="0 0 0",target="0 0 0",intensity="1",color="ffff ffff ffff",enabled="false",relative_position="false",rotation="0 0 0",type="point")
# Compatibility-only alpha/beta have a separate lightId==1 branch; the flat
# declaration scan sees its else branch last, so preserve the per-light values.
for key,light in overrides.items():
 light.update(alpha='-45' if key=='1' else '0',beta='45' if key=='1' else '0')
formulas={}
for definition in (u/'formula/definition').glob('fractal_*.cpp'):
 code=definition.read_text(encoding='utf-8');idmatch=re.search(r'internalID\s*=\s*fractal::(\w+)\s*;',code);name=re.search(r'internalName\s*=\s*"([^"]+)"',code);bail=re.search(r'defaultBailout\s*=\s*([^;]+)',code);cpixel=re.search(r'cpixelAddition\s*=\s*(\w+)',code)
 if not(idmatch and name) or idmatch[1] not in enums:continue
 label=re.search(r'nameInComboBox\s*=\s*"([^"]+)"',code)
 formulas[str(enums[idmatch[1]])]=dict(name=label[1] if label else name[1],sourceKey=name[1],defaultBailout=numeric(bail[1]) if bail else None,addConstant=cpixel[1]=='cpixelEnabledByDefault' if cpixel else None,constantPolicy=cpixel[1] if cpixel else None,source='formula/definition/'+definition.name,sha256=hashlib.sha256(definition.read_bytes()).hexdigest().upper())
result=dict(upstreamCommit='109fd69ae62f81ef199575d201a7f381fa5a5744',source='src/initparameters.cpp',sha256=hashlib.sha256(p.read_bytes()).hexdigest().upper(),groups=groups,lightOverrides=overrides,formulas=formulas,unresolved=unresolved,primitiveGroups=primitive_groups)
out=r/'src/Mandelhopper.Core/Resources/Mandelbulber234Parameters.json';out.parent.mkdir(exist_ok=True);out.write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8');print({g:len(v) for g,v in groups.items()},'unresolved',len(unresolved))
