// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using Mandelhopper.Core;
using Mandelhopper.Orbit;
using Mandelhopper.Orbit.Grasshopper;
using Mandelhopper.OfficialCore;
using Rhino.Geometry;
namespace Mandelhopper.Grasshopper;
/// <summary>One data-driven GH source for the official registry; not453 component classes.</summary>
public sealed class OfficialFormulaSourceComponent:MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public OfficialFormulaSourceComponent():base("Official Formula Source","Official Source","Select a pinned official formula/Transform and named parameters. Uses the same core as .fract import; connect Program/Profile to Orbit Sequence or use its Field in Nine Slots.","Mandelhopper",RibbonCategories.Control){}
 public override Guid ComponentGuid=>new("b4007a01-871d-4f5c-a177-4e2ba4000001");
 public override GH_Exposure Exposure=>GH_Exposure.quarternary;
 protected override void RegisterInputParams(GH_InputParamManager p){
  p.AddIntegerParameter("Formula ID","F","Official registry ID. A connected Value List is populated automatically.",GH_ParamAccess.item,2);
  p.AddTextParameter("Parameter Keys","K","Official fractal-section keys. A Value List suggests source-dependent keys; explicit named keys remain accepted.",GH_ParamAccess.list);p[1].Optional=true;
  p.AddGenericParameter("Parameter Values","V","One value per key; omitted values retain official defaults. Supports numbers, booleans, XYZ vectors or .fract-formatted text.",GH_ParamAccess.list);p[2].Optional=true;
  p.AddIntegerParameter("Outer C","AC","-1 official default;0 off;1 add. This is explicit outer C, separate from formulas with internal C.",GH_ParamAccess.item,-1);
  p.AddParameter(new OrbitProgramParameter(),"Previous Program","P","Optional preceding basic operations.",GH_ParamAccess.item);p[4].Optional=true;
  p.AddTextParameter("Custom OpenCL","CL","Formula ID10000: original REAL4 CustomIteration(z,fractal,aux) source. Uses official native parameters and aux state; GPU compiler validates on first use. Other IDs ignore this input.",GH_ParamAccess.item,"");p[5].Optional=true;
 }
 public override bool Read(GH_IO.Serialization.GH_IReader r){bool ok=base.Read(r);if(ok&&Params.Input.Count==5){var p=new global::Grasshopper.Kernel.Parameters.Param_String{Name="Custom OpenCL",NickName="CL",Access=GH_ParamAccess.item,Optional=true};p.SetPersistentData("");Params.RegisterInputParam(p);Params.OnParametersChanged();}return ok;}
 protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddParameter(new OrbitProgramParameter(),"Program","P","Shared official source, usable with existing Steps/Transform and Orbit Sequence.",GH_ParamAccess.item);p.AddParameter(new OrbitProfileParameter(),"Profile","DE","Official intrinsic DE/color/bailout; Nine Slots resolves its shared policy.",GH_ParamAccess.item);p.AddTextParameter("Info","I","Source, defaults and key-format information.",GH_ParamAccess.list);}
 static string Text(object value){if(value is IGH_Goo goo)value=goo.ScriptVariable();return value switch{bool b=>b?"true":"false",Vector3d v=>FractDocument.FormatVector(new(v.X,v.Y,v.Z)),Point3d v=>FractDocument.FormatVector(new(v.X,v.Y,v.Z)),double d=>FractDocument.FormatNumber(d),float f=>FractDocument.FormatNumber(f),int n=>n.ToString(System.Globalization.CultureInfo.InvariantCulture),_=>Convert.ToString(value,System.Globalization.CultureInfo.InvariantCulture)??""};}
 protected override void SolveInstance(IGH_DataAccess da){
  int id=2,outer=-1;if(!da.GetData(0,ref id))return;
  var choices=OfficialGpuSources.FormulaIds.Where(i=>i==10000||OfficialGpuSources.SupportsGpu(i)).Select(i=>new FractParameterChoice(OfficialGpuSources.FormulaName(i),i.ToString(System.Globalization.CultureInfo.InvariantCulture))).ToArray();
  if(FractValueListBinder.Populate(Params.Input[0],choices,id.ToString(System.Globalization.CultureInfo.InvariantCulture),"official-formulas"))return;
  if(id!=10000&&!OfficialGpuSources.SupportsGpu(id)){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,"Select a precompiled official source.");return;}
  var keys=new List<string>();var values=new List<object>();da.GetDataList(1,keys);da.GetDataList(2,values);
  var suggested=OfficialGpuSources.ParameterDependencies(id);string preferred=keys.FirstOrDefault()??suggested.FirstOrDefault()??"";
  if(FractValueListBinder.Populate(Params.Input[1],suggested.Select(k=>new FractParameterChoice(k,k)).ToArray(),preferred,"keys/fractal_1"))return;
  if(keys.Count==1){var info=FractPatchMetadata.Describe(new FractDocument(FractScenes.Header),"fractal_1",keys[0]);if(info.Choices.Length>0&&FractValueListBinder.Populate(Params.Input[2],info.Choices,info.PreferredValue,"value/fractal_1/"+keys[0]))return;}
  if(!da.GetData(3,ref outer))return;
  if(values.Count!=0&&values.Count!=keys.Count){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,"Provide one value per parameter key, or omit values to retain defaults.");return;}
  if(outer is < -1 or >1){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,"Outer C must be -1,0 or1.");return;}
  try{var overrides=new Dictionary<string,string>(StringComparer.Ordinal);for(int i=0;i<values.Count;i++)overrides.Add(keys[i],Text(values[i]));string code="";if(id==10000&&!da.GetData(5,ref code))throw new ArgumentException("Custom OpenCL source is required.");var recipe=id==10000?OfficialFormulaSource.CreateCustom(code,overrides,outer<0?null:outer==1):OfficialFormulaSource.Create(id,overrides,outer<0?null:outer==1);var previous=new OrbitProgramGoo();var program=recipe.Program;if(Params.Input[4].SourceCount>0&&da.GetData(4,ref previous))program=new OrbitProgram(previous.Value.Steps.Concat(program.Steps));OpenClEmitter.Body(program,false);
   da.SetData(0,new OrbitProgramGoo(program));da.SetData(1,new OrbitProfileGoo(new(recipe.Distance,recipe.Color,recipe.Bailout)));
   da.SetDataList(2,new[]{id+" / "+OfficialGpuSources.SourceKey(id),"Shared official core; no recipe-specific algorithm.","Omitted parameters use pinned official defaults."}.Concat(keys.Select(k=>{var info=FractPatchMetadata.Describe(new FractDocument(FractScenes.Header),"fractal_1",k);return k+": "+info.Type+"; "+info.Format+"; "+info.Range+"; default="+info.Default;})));
  }catch(Exception e){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,e.Message);}
 }
}
