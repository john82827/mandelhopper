// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Collections.Generic;using System.Globalization;using System.Linq;
using Grasshopper.Kernel;using Grasshopper.Kernel.Parameters;
using Mandelhopper.Core;using Mandelhopper.Orbit;using Mandelhopper.Orbit.Grasshopper;using Mandelhopper.OfficialCore;
namespace Mandelhopper.Grasshopper;

internal sealed partial class FractGraphBuilder
{
 readonly FractGraphCanvas canvas;
 readonly FractSceneMapping scene;
 readonly FractDocument effective;
 internal FractGraphBuilder(FractGraphCanvas canvas,FractSceneMapping scene)
 {
  this.canvas=canvas;this.scene=scene;
  // Reconstitute the already-normalized public model. Never alter the preserved source.
  var d=new FractDocument(FractScenes.Header,scene.Document.SourcePath);
  foreach(var p in scene.Model!.Parameters)d=d.Set(p.Section,p.Key,p.Value);
  effective=d;
 }
 int MaterialId(MaterialControls material){var root=scene.Preset!.Material!;if(ReferenceEquals(root,material))return root.SceneMaterials?.BaseId??(effective.Find("main_parameters","boolean_operators") is{} b&&FractDocument.Boolean(b.Value)?scene.Slots[0].MaterialId:(int)FractDocument.Number(effective.Find("main_parameters","formula_material_id")?.Value??FractSchema.Default("main_parameters","formula_material_id")!));return root.SceneMaterials?.Entries.FirstOrDefault(e=>ReferenceEquals(e.Material,material))?.Id??1;}
 ColoringControls MaterialColoring(MaterialControls material)=>scene.Preset!.Material!.SceneMaterials?.Entries.FirstOrDefault(e=>ReferenceEquals(e.Material,material))?.Coloring??scene.Preset.Coloring??new();
 TextureLayerControls? MissingTexture(MaterialControls material,TextureLayerType type){
  var channel=type switch{TextureLayerType.Color=>"color",TextureLayerType.Luminosity=>"luminosity",TextureLayerType.Diffusion=>"diffusion",TextureLayerType.Roughness=>"roughness",TextureLayerType.NormalMap=>"normal_map",TextureLayerType.Reflectance=>"reflectance",TextureLayerType.Displacement=>"displacement",TextureLayerType.Transparency=>"transparency",_=>"transparency_alpha"};string prefix="mat"+MaterialId(material)+"_",key=prefix+"file_"+channel+"_texture";
  if(!scene.Issues.Any(i=>i.Section=="missing-image"&&i.Key==key))return null;
  string Raw(string k)=>effective.Find("main_parameters",prefix+k)?.Value??FractSchema.Default("main_parameters",prefix+k)!;
  double D(string k)=>FractDocument.Number(Raw(k));bool B(string k)=>FractDocument.Boolean(Raw(k));Vector4d V(string k)=>FractDocument.Vector(Raw(k));string amount=type switch{TextureLayerType.NormalMap=>"normal_map_texture_height",TextureLayerType.Displacement=>"displacement_texture_height",_=>channel+"_texture_intensity"};var options=FractSchema.Spec("main_parameters",prefix+"texture_mapping_type")!.Options;string mapping=Raw("texture_mapping_type");int at=Array.IndexOf(options,mapping);if(at<0)at=(int)FractDocument.Number(mapping);
  canvas.Notes.Add("Missing image remains editable on a disabled "+channel+" layer: "+Raw("file_"+channel+"_texture"));
  return new(type,false,D(amount),Raw("file_"+channel+"_texture"),(MaterialTextureMapping)at,V("texture_center"),V("texture_scale"),V("texture_rotation"),type==TextureLayerType.NormalMap&&B("normal_map_texture_from_bumpmap"),type==TextureLayerType.NormalMap&&B("normal_map_texture_invert_green")){VolumeAmount=type is TextureLayerType.Transparency or TextureLayerType.TransparencyAlpha?D(channel+"_texture_intensity_vol"):1};
 }
 GH_Component Node<T>(string label)where T:GH_Component,new()=>canvas.Component(typeof(T),label);
 void Put(GH_Component c,int index,object value,string? path=null)=>BindValue(c,index,value,path??c.Name+" / "+c.Params.Input[index].Name);
 IGH_Param Profile(DistanceProfile distance,OrbitColorProfile color,double bailout,double radius=0)
 {
  var c=Node<OrbitProfileSettings>("Shared DE / Color / Bailout");Put(c,0,0);Put(c,1,distance);Put(c,2,color);Put(c,3,bailout);Put(c,4,radius);return c.Params.Output[0];
 }
 internal IGH_Param Field(FieldNode n)
 {
  switch(n){
   case OrbitProgramFieldNode orbit:return Orbit(orbit);
   case BooleanFieldNode b:{var c=Node<BooleanFieldSettings>("Boolean / "+b.Operation);canvas.Wire(c,0,Field(b.A),"Boolean.A");canvas.Wire(c,1,Field(b.B),"Boolean.B");Put(c,2,b.Operation);Put(c,3,b.Smooth);Put(c,4,b.SmoothDistance);if(MainBool("boolean_operators"))Put(c,5,MainEnum("N"));return c.Params.Output[0];}
   case FieldLimitNode l:{var c=Node<FieldLimitsComponent>("Scene Limits");canvas.Wire(c,0,Field(l.Input),"Limits.Input");Put(c,1,true);Put(c,2,l.Minimum);Put(c,3,l.Maximum);return c.Params.Output[0];}
   case FieldRepeatNode r:{var c=Node<FieldRepeatSettings>("Complete Field Repeat");canvas.Wire(c,0,Field(r.Input),"Repeat.Input");Put(c,1,true);Put(c,2,r.Periods);return c.Params.Output[0];}
   case FieldTransformNode t:{var c=Node<FieldTransformComponent>("Scene Placement");canvas.Wire(c,0,Field(t.Input),"Placement.Input");var p=canvas.Add(new Param_Transform(),"Editable affine transform");var a=t.Transform;var x=Rhino.Geometry.Transform.Identity;x.M00=a.M00;x.M01=a.M01;x.M02=a.M02;x.M03=a.M03;x.M10=a.M10;x.M11=a.M11;x.M12=a.M12;x.M13=a.M13;x.M20=a.M20;x.M21=a.M21;x.M22=a.M22;x.M23=a.M23;p.SetPersistentData(x);canvas.Wire(c,1,p,"Placement.Transform");return c.Params.Output[0];}
   case PrimitiveFieldNode p:return Primitive(p);
   default:throw new NotSupportedException("No existing field component binding: "+n.GetType().Name);
  }
 }
 IGH_Param Program(OrbitProgram program)
 {
  var kernels=program.Steps.OfType<OfficialKernelStep>().ToArray();if(kernels.Length!=1||program.Steps.Any(s=>s is not OfficialKernelStep and not CPixelStep))throw new NotSupportedException("Program needs an explicit existing Step mapping: "+string.Join(",",program.Steps.Select(s=>s.GetType().Name)));
  var target=kernels[0];bool add=program.Steps.OfType<CPixelStep>().Any();
  if(program.Steps.OfType<CPixelStep>().Any(s=>s.Multiplier!=new Vec4(1,1,1,1)))throw new NotSupportedException("Non-unit CPixel requires the existing Add C Pixel authoring binding.");
  int id=target.CustomCode is null?target.FormulaId:10000;Dictionary<string,string>? found=null;int sourceSlot=0;
  for(int i=1;i<=9;i++){
   var values=effective.Entries.Where(e=>e.Section=="fractal_"+i&&e.Key!="formula_code"&&!FractSchema.IsDefault(e)).GroupBy(e=>e.Key).ToDictionary(g=>g.Key,g=>g.Last().Value);
   try{var recipe=id==10000?OfficialFormulaSource.CreateCustom(target.CustomCode!,values,add):OfficialFormulaSource.Create(id,values,add);var k=recipe.Program.Steps.OfType<OfficialKernelStep>().Single();if(k.ParameterBlock.SequenceEqual(target.ParameterBlock)){found=values;sourceSlot=i;break;}}
   catch(ArgumentException){} // Another slot's parameter container is not this formula.
  }
  if(found is null)throw new NotSupportedException("No lossless official parameter-container binding for "+id);
  // 原版公式元件（docs/FORMULA_COMPONENTS_PLAN.md）：檔案中改過的參數都在原版 UI 上時使用；否則退回 Official Formula Source
  if(UseFormulaComponents&&id!=10000&&OfficialFormulaCatalog.Find(id) is{} descriptor){
   var missing=found.Keys.Where(k=>descriptor.Inputs.All(i=>i.Key!=k)).OrderBy(k=>k,StringComparer.Ordinal).ToArray();
   if(missing.Length==0)return FormulaComponent(descriptor,found,add,sourceSlot);   canvas.Notes.Add(descriptor.Name+": parameters outside the official formula UI ("+string.Join(", ",missing)+"); kept as Official Formula Source.");
  }
  var c=Node<OfficialFormulaSourceComponent>("Slot "+sourceSlot+" / "+OfficialGpuSources.FormulaName(id));
  var ids=OfficialGpuSources.FormulaIds.Where(i=>i==10000||OfficialGpuSources.SupportsGpu(i)).Select(i=>(OfficialGpuSources.FormulaName(i),i.ToString(CultureInfo.InvariantCulture)));
  canvas.Wire(c,0,canvas.Choices("Official formula / Transform",ids,id.ToString(CultureInfo.InvariantCulture)),"formula_"+sourceSlot);Put(c,3,add?1:0);
  if(id==10000)Put(c,5,target.CustomCode!);
  foreach(var pair in found.OrderBy(p=>p.Key,StringComparer.Ordinal)){
   canvas.Wire(c,1,canvas.Text("Parameter key",pair.Key),"fractal_"+sourceSlot+"/"+pair.Key+".key");var info=FractPatchMetadata.Describe(effective,"fractal_"+sourceSlot,pair.Key);
   IGH_Param value;
   if(info.Choices.Length>0)value=canvas.Choices(pair.Key,info.Choices.Select(x=>(x.Name,System.Text.Json.JsonSerializer.Serialize(x.Value))),System.Text.Json.JsonSerializer.Serialize(info.PreferredValue));
   else {object atom=info.Type switch{"boolean"=>FractDocument.Boolean(pair.Value),"integer"=>(object)(int)FractDocument.Number(pair.Value),"number" or "float" or "double"=>FractDocument.Number(pair.Value),"vector" or "vector3"=>FractDocument.Vector(pair.Value),_=>pair.Value};value=canvas.Atom(pair.Key,atom);}
   canvas.Wire(c,2,value,"fractal_"+sourceSlot+"/"+pair.Key);
  }
  FractValueListBinder.Populate(c.Params.Input[0],OfficialGpuSources.FormulaIds.Where(i=>i==10000||OfficialGpuSources.SupportsGpu(i)).Select(i=>new FractParameterChoice(OfficialGpuSources.FormulaName(i),i.ToString(CultureInfo.InvariantCulture))).ToArray(),id.ToString(CultureInfo.InvariantCulture),"official-formulas");
  if(found.Count==1){var key=found.Keys.Single();var info=FractPatchMetadata.Describe(effective,"fractal_"+sourceSlot,key);if(info.Choices.Length>0)FractValueListBinder.Populate(c.Params.Input[2],info.Choices,info.PreferredValue,"value/fractal_1/"+key);}
  return c.Params.Output[0];
 }
 /// <summary>false 時維持 0.3.77 以前的 Official Formula Source 圖（供比對）。</summary>
 internal static bool UseFormulaComponents=true;
 /// <summary>匯出前把公式 UI 以外的參數改回預設（使用者決定 2026-11-26；false＝保留並退回 Official Formula Source）。</summary>
 internal static bool DropExtraFormulaParameters=true;
 IGH_Param FormulaComponent(OfficialFormulaDescriptor d,IReadOnlyDictionary<string,string> values,bool add,int sourceSlot)
 {
  var type=typeof(OfficialFormulaComponent).Assembly.GetType("Mandelhopper.Grasshopper.OfficialFormula_"+d.InternalName)??throw new InvalidOperationException("Missing formula component class: "+d.InternalName);
  var c=(OfficialFormulaComponent)canvas.Component(type,"Slot "+sourceSlot+" / "+d.Name);
  // 改過的參數所在的區塊先展開（其餘維持預設顯示）
  c.ExpandFor(values.Keys);
  object Value(string key)=>values.TryGetValue(key,out var raw)?d.Input(key).Parse(raw):d.Input(key).DefaultValue;
  foreach(var s in d.Slots){
   if(!s.Keys.Any(values.ContainsKey))continue;
   var p=c.InputFor(s.Keys[0])!;int k=c.Params.Input.IndexOf(p);string path="fractal_"+sourceSlot+"/"+string.Join("+",s.Keys);
   switch(s.Kind){
    case "enum":{var input=d.Input(s.Keys[0]);canvas.Wire(c,k,canvas.Choices(s.Name,input.Options.Select((o,i)=>(o,i.ToString(CultureInfo.InvariantCulture))),((int)Value(s.Keys[0])).ToString(CultureInfo.InvariantCulture)),path);break;}
    case "vector4":{var v=(Vector4d)Value(s.Keys[0]);canvas.Wire(c,k,canvas.Atom(s.Name,v with{W=0},p),path);canvas.Wire(c,k+1,canvas.Atom(s.Name+" W",v.W,c.Params.Input[k+1]),path+".w");break;}
    case "bool3":{var b=s.Keys.Select(x=>(bool)Value(x)).ToArray();canvas.Wire(c,k,canvas.Vector(s.Name,new Vector4d(b[0]?1:0,b[1]?1:0,b[2]?1:0)),path);break;}
    case "domain":{var q=canvas.Add(new Param_Interval(),s.Name,0);q.SetPersistentData(new Rhino.Geometry.Interval((int)Value(s.Keys[0]),(int)Value(s.Keys[1])));canvas.Wire(c,k,q,path);break;}
    default:canvas.Wire(c,k,canvas.Atom(s.Name,Value(s.Keys[0]),p),path);break;
   }
  }
  canvas.Wire(c,c.Params.Input.Count-1,canvas.Choices("Outer C",new[]{("Official default","-1"),("Off","0"),("Add C","1")},add?"1":"0"),"dont_add_c_constant_"+sourceSlot);
  return c.Params.Output[1];
 }
 int MainEnum(string key){string raw=effective.Find("main_parameters",key)?.Value??FractSchema.Default("main_parameters",key)!;var options=FractSchema.Spec("main_parameters",key)?.Options??Array.Empty<string>();int at=Array.IndexOf(options,raw);return at>=0?at:(int)FractDocument.Number(raw);}
 double MainNumber(string key)=>FractDocument.Number(effective.Find("main_parameters",key)?.Value??FractSchema.Default("main_parameters",key)!);
 bool MainBool(string key)=>FractDocument.Boolean(effective.Find("main_parameters",key)?.Value??FractSchema.Default("main_parameters",key)!);
 IGH_Param Orbit(OrbitProgramFieldNode n)
 {
  IGH_Param field;
  if(n.Program.Steps.FirstOrDefault() is NineHybridHeaderStep header){
   var c=Node<NineSlotHybridComponent>("Nine Slot / Shared Orbit");
   var descriptors=n.Program.Steps.Skip(1).Take(9).Cast<NineHybridDescriptorStep>().ToArray();
   for(int i=0;i<9;i++){
    var d=descriptors[i];var slot=Node<HybridSlotComponent>("Slot "+(i+1));var steps=n.Program.Steps.SkipWhile(s=>s is not NineHybridBeginStep begin||begin.Slot!=i).Skip(1).TakeWhile(s=>s is not NineHybridEndStep).ToArray();
    if(d.Enabled)canvas.Wire(slot,1,Program(new OrbitProgram(steps)),"slot"+i+".Program");
    Put(slot,2,d.Enabled);Put(slot,3,d.Repeats);Put(slot,4,d.Start);Put(slot,5,d.Stop);Put(slot,6,d.Weight);Put(slot,7,d.CheckForBailout);
    Put(slot,8,d.Julia);var jc=d.Constant??new Vec4();Put(slot,9,new Vector4d(jc.X,jc.Y,jc.Z));var cm=d.Multiplier??new Vec4(1,1,1,1);Put(slot,10,new Vector4d(cm.X,cm.Y,cm.Z));Put(slot,11,n.Iteration.InitialW);Put(slot,12,n.Iteration.Bailout);
    canvas.Wire(c,0,slot.Params.Output[0],"Slots["+i+"]");
   }
   Put(c,1,n.Iteration.MaximumIterations);Put(c,2,header.RepeatFrom+1);Put(c,3,header.Delta);canvas.Wire(c,4,Profile(n.Distance,n.Color,n.Iteration.Bailout,n.RadiusColorFactor),"Shared Profile");Put(c,5,MainEnum("delta_DE_method"));Put(c,6,MainEnum("delta_DE_function"));Put(c,7,MainBool("hybrid_fractal_enable")?1:0);Put(c,8,MainBool("use_default_bailout")?1:0);
   field=c.Params.Output[0];
   if(header.GlobalFolds is{} folds){var f=Node<GlobalFoldsSettings>("Global Orbit Folds");canvas.Wire(f,0,field,"Global Folds.Input");Put(f,1,true);Put(f,2,folds.Box);Put(f,3,folds.Limit);Put(f,4,folds.Value);Put(f,5,folds.Sphere);Put(f,6,folds.Inner);Put(f,7,folds.Outer);field=f.Params.Output[0];}else if(new[]{("box_folding_limit",1d),("box_folding_value",2d),("spherical_folding_inner",.5),("spherical_folding_outer",1d)}.Any(x=>MainNumber(x.Item1)!=x.Item2)){var f=Node<GlobalFoldsSettings>("Global Orbit Folds (off; upstream still reads the values)");canvas.Wire(f,0,field,"Global Folds.Input");Put(f,1,false);Put(f,2,false);Put(f,3,MainNumber("box_folding_limit"));Put(f,4,MainNumber("box_folding_value"));Put(f,5,false);Put(f,6,MainNumber("spherical_folding_inner"));Put(f,7,MainNumber("spherical_folding_outer"));field=f.Params.Output[0];}
   if(header.DistanceModes is{} modes){var f=Node<DistanceModesSettings>("Orbit Distance Modes");canvas.Wire(f,0,field,"Distance Modes.Input");Put(f,1,true);Put(f,2,modes.IterationThreshold);Put(f,3,modes.Interior);Put(f,4,modes.SlowShading);field=f.Params.Output[0];}
  }else{
   var c=Node<OrbitSequence>("Single Official Orbit");canvas.Wire(c,0,Program(n.Program),"Orbit.Program");canvas.Wire(c,1,Profile(n.Distance,n.Color,n.Iteration.Bailout,n.RadiusColorFactor),"Orbit.Profile");Put(c,2,n.Iteration.MaximumIterations);Put(c,3,n.Iteration.Julia);Put(c,4,n.Iteration.JuliaConstant with{W=0});Put(c,5,n.Iteration.JuliaConstant.W);Put(c,6,n.Iteration.InitialW);Put(c,7,false);Put(c,8,n.Iteration.ConstantMultiplier with{W=0});Put(c,9,n.Iteration.ConstantMultiplier.W);field=c.Params.Output[0];
  }
  if(n.DeltaRelativeStep is{} delta){var c=Node<DeltaPrecisionSettings>("Final Delta Precision");canvas.Wire(c,0,field,"Delta.Input");Put(c,1,true);Put(c,2,delta);field=c.Params.Output[0];}
  if(n.LinearDeOffset!=0){var c=Node<LinearDeOffsetSettings>("Final Linear DE Offset");canvas.Wire(c,0,field,"DE Offset.Input");Put(c,1,true);Put(c,2,n.LinearDeOffset);field=c.Params.Output[0];}
  if(n.SeedRepeat is{} repeat){var c=Node<SeedRepeatSettings>("Seed Repeat");canvas.Wire(c,0,field,"Seed Repeat.Input");Put(c,1,true);Put(c,2,repeat);field=c.Params.Output[0];}
  if(n.SceneMaterialId!=0){var c=Node<OrbitMaterialSettings>("Orbit Material ID");canvas.Wire(c,0,field,"Material ID.Input");Put(c,1,true);Put(c,2,n.SceneMaterialId);field=c.Params.Output[0];}
  return field;
 }
 IGH_Param Primitive(PrimitiveFieldNode node)
 {
  var c=Node<ScenePrimitiveSettings>("Scene Primitive");BindProperties(c,node.Primitive,"Primitive");if(node.Primitive.Kind==PrimitiveKind.Water){var w=node.Primitive.Water??new();var waves=Node<WaterWavesSettings>("Water Waves");canvas.Wire(waves,0,c.Params.Output[0],"Water.Field");Put(waves,1,w.Length);Put(waves,2,w.RelativeAmplitude);Put(waves,3,w.Iterations);Put(waves,4,w.AnimationSpeed);Put(waves,5,w.ProgressionSpeed);Put(waves,6,w.Frame);return waves.Params.Output[0];}return c.Params.Output[0];
 }
}
