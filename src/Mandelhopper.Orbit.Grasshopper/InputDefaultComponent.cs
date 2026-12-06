// SPDX-License-Identifier: GPL-3.0-or-later
using GH_IO.Serialization;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Parameters;
using Grasshopper.Kernel.Special;
using Grasshopper.Kernel.Types;
using System.Globalization;
namespace Mandelhopper.Orbit.Grasshopper;

// A GH dataflow utility, not a fractal wrapper. False and zero are actual overrides.
public sealed class InputDefaultComponent:GH_Component
{
    protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;
 public override GH_Exposure Exposure=>GH_Exposure.secondary;// 0.3.77-beta.20：02 Clusters 內部使用的通用工具，重新顯示
 public InputDefaultComponent():base("Input Default","Default","Uses external data when available, otherwise the connected internal default. Does not merge both values.","Mandelhopper",RibbonCategories.Control){}
 public override Guid ComponentGuid=>new("bd4867ab-103c-4a3b-a454-c4d4f180fb23");
 protected override void RegisterInputParams(GH_InputParamManager p){p.AddGenericParameter("External Value","V","Optional external override. Empty uses Default.",GH_ParamAccess.item);p[0].Optional=true;p.AddGenericParameter("Default Value","D","Internal slider, toggle or other default.",GH_ParamAccess.item);}
 protected override void RegisterOutputParams(GH_OutputParamManager p)=>p.AddGenericParameter("Value","V","Selected value only.",GH_ParamAccess.item);
 protected override void SolveInstance(IGH_DataAccess da){IGH_Goo? value=null;if(!da.GetData(0,ref value)||value is null){if(!da.GetData(1,ref value)||value is null)return;}da.SetData(0,value.Duplicate());}
}

// Typed integer port; serialized choices survive GH's native Cluster port duplication.
public sealed class NamedModeParameter:Param_Integer
{
 private IReadOnlyList<(string Name,int Value)> choices=[];private int defaultChoice;
 public NamedModeParameter(){ObjectChanged+=(_,e)=>{if(e.Type==GH_ObjectEventType.Sources)PopulateSources();};}
 public override Guid ComponentGuid=>new("9bf41788-847f-4ac1-9687-9b862b393289");
 public override GH_Exposure Exposure=>GH_Exposure.hidden;
 public IReadOnlyList<(string Name,int Value)> Choices=>choices;
 public void Configure(IReadOnlyList<(string Name,int Value)> values,int selected){if(values.Count==0||!values.Any(x=>x.Value==selected)||values.Select(x=>x.Value).Distinct().Count()!=values.Count)throw new ArgumentException("Invalid named choices.");choices=values.ToArray();defaultChoice=selected;PopulateSources();}
 public void PopulateSources(){if(choices.Count>0)ValueListChoices.Populate(this,choices,defaultChoice);}
 protected override void OnVolatileDataCollected(){PopulateSources();base.OnVolatileDataCollected();}
 public override bool Write(GH_IWriter w){if(!base.Write(w))return false;w.SetInt32("ModeCount",choices.Count);w.SetInt32("ModeDefault",defaultChoice);for(int i=0;i<choices.Count;i++){w.SetString("ModeName",i,choices[i].Name);w.SetInt32("ModeValue",i,choices[i].Value);}return true;}
 public override bool Read(GH_IReader r){if(!base.Read(r))return false;if(!r.ItemExists("ModeCount"))return true;var values=new List<(string,int)>();int count=r.GetInt32("ModeCount");if(count<0||count>256)return false;for(int i=0;i<count;i++)values.Add((r.GetString("ModeName",i),r.GetInt32("ModeValue",i)));if(count>0)Configure(values,r.GetInt32("ModeDefault"));return true;}
}

