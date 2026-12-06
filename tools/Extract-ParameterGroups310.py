"""UI browsing groups from pinned official Qt widgets; underscores are not a semantic taxonomy."""
from pathlib import Path
import hashlib,html,json,re,xml.etree.ElementTree as E
root=Path(__file__).resolve().parents[1]
upstream=root/'vendor/mandelbulber2/mandelbulber2'
schema=json.loads((root/'src/Mandelhopper.Core/Resources/Mandelbulber234Parameters.json').read_text(encoding='utf-8'))
sources=[
 ('main','dock_navigation','Camera and navigation'),('main','dock_rendering_engine','Rendering engine'),
 ('main','dock_effects','Effects'),('main','dock_image_adjustments','Image adjustments'),
 ('main','dock_fractal','Fractal and hybrid'),('main','tab_fractal','Fractal and hybrid'),
 ('main','dock_animation','Animation'),('main','preferences_dialog','Application preferences'),
 ('main','dock_gamepad','Gamepad'),('main','randomizer_dialog','Randomizer'),
 ('main','mesh_export_dialog','Mesh export'),('main','voxel_export_dialog','Voxel export'),
 ('main','image_save_dialog','Image export'),('material','material_editor','Materials'),('light','light_editor','Lights')]
files=[(group,upstream/'qt'/f'{name}.ui',[label]) for group,name,label in sources]
formula_names={value['sourceKey']:value['name'] for value in schema['formulas'].values()}
files += [('fractal',p,['Formula parameters',formula_names.get(p.stem,p.stem)]) for p in sorted((upstream/'formula/ui').glob('*.ui'))]
groups={g:{} for g in ('main','material','light','fractal')};hashes={}
def text(element):
 if element is None:return ''
 value=html.unescape(''.join(element.itertext()))
 return re.sub(r'\s+',' ',re.sub(r'<[^>]*>','',value)).replace('&','').strip()
for group,path,base in files:
 if not path.is_file():continue
 relative=path.relative_to(upstream).as_posix();hashes[relative]=hashlib.sha256(path.read_bytes()).hexdigest().upper()
 known=schema['groups'][group]
 def visit(node,parents):
  here=list(parents)
  if node.tag=='widget':
   title=text(node.find('./attribute[@name="title"]/string')) or text(node.find('./property[@name="title"]/string'))
   if title and title not in ('Form','GroupBox','Tab 1','Tab 2') and title not in here:here.append(title)
   name=node.get('name','');kind=node.get('class','')
   if kind.startswith('My') and '_' in name:
    candidate=name.split('_',1)[1];matches=[]
    if candidate in known:matches=[candidate]
    elif candidate[-2:] in ('_x','_y','_z','_w') and candidate[:-2] in known and known[candidate[:-2]]['kind']=='vector':matches=[candidate[:-2]]
    else:matches=[candidate+'_'+str(i) for i in range(1,10) if candidate+'_'+str(i) in known]
    for key in matches:
     group_paths=groups[group].setdefault(key,[])
     if here not in group_paths:group_paths.append(here)
  for child in node:visit(child,here)
 visit(E.parse(path).getroot(),base)
result={'upstreamCommit':schema['upstreamCommit'],'sources':hashes,'groups':groups}
target=root/'src/Mandelhopper.Grasshopper/Resources/Mandelbulber234ParameterGroups.json'
target.parent.mkdir(parents=True,exist_ok=True);target.write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
print({group:len(items) for group,items in groups.items()})
