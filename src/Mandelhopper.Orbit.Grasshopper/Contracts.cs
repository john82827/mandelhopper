// SPDX-License-Identifier: GPL-3.0-or-later
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using Grasshopper.Kernel.Special;
using GH_IO.Serialization;
using Mandelhopper.Orbit;
using System.Text.Json;
using Rhino.Geometry;
namespace Mandelhopper.Orbit.Grasshopper;
public sealed class OrbitProgramGoo : GH_Goo<OrbitProgram>
{
    public OrbitProgramGoo(){Value=new();} public OrbitProgramGoo(OrbitProgram value){Value=value;}
    public override bool IsValid {get{if(Value is null)return false;try{OpenClEmitter.Body(Value,false);return true;}catch(ArgumentException){return false;}}}
    public override string TypeName=>"Orbit Program";
    public override string TypeDescription=>"Ordered orbit steps. Connect to Orbit Sequence to construct a Field.";
    public override IGH_Goo Duplicate()=>new OrbitProgramGoo(new(Value.Steps));
    public override string ToString()=>$"Orbit Program: {Value.Steps.Count} steps";
    public override bool Write(GH_IWriter w){if(!IsValid)return false;w.SetInt32("schema",1);w.SetString("steps",JsonSerializer.Serialize(Value.Steps.ToArray()));return true;}
    public override bool Read(GH_IReader r){if(!r.ItemExists("schema")||r.GetInt32("schema")!=1||!r.ItemExists("steps"))return false;try{var steps=JsonSerializer.Deserialize<OrbitStep[]>(r.GetString("steps"));if(steps is null)return false;Value=new(steps);OpenClEmitter.Body(Value,false);return true;}catch(Exception e)when(e is JsonException or ArgumentException){return false;}}
}
public sealed class OrbitProgramParameter:GH_PersistentParam<OrbitProgramGoo>
{
    protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.ForParam(this)!;
    public OrbitProgramParameter():base(new GH_InstanceDescription("Orbit Program","P","Ordered GPU operations.","Mandelhopper",RibbonCategories.Control)){}
    public override Guid ComponentGuid=>new("58b112f3-3110-5ab9-bcbd-75f03eb57609");
    public override GH_Exposure Exposure=>GH_Exposure.hidden;
    protected override GH_GetterResult Prompt_Singular(ref OrbitProgramGoo v)=>GH_GetterResult.cancel;
    protected override GH_GetterResult Prompt_Plural(ref List<OrbitProgramGoo> v)=>GH_GetterResult.cancel;
}
public sealed class OrbitProgramInfoComponent:GH_Component
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

    public override GH_Exposure Exposure=>GH_Exposure.secondary;
    public OrbitProgramInfoComponent():base("Orbit Program Info","Program Info","Inspect ordered steps and emitted OpenCL body. Does not render a field.","Mandelhopper",RibbonCategories.Inspect){}
    public override Guid ComponentGuid=>new("5667c40e-f641-5b65-91af-f1a6e0190c32");
    protected override void RegisterInputParams(GH_InputParamManager p)=>p.AddParameter(new OrbitProgramParameter(),"Program","P","Ordered operations.",GH_ParamAccess.item);
    protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddTextParameter("Steps","S","Step type and source.",GH_ParamAccess.list);p.AddTextParameter("OpenCL Body","CL","Diagnostic body; not a full renderer.",GH_ParamAccess.item);}
    protected override void SolveInstance(IGH_DataAccess da){var p=new OrbitProgramGoo();if(!da.GetData(0,ref p))return;da.SetDataList(0,p.Value.Steps.Select((s,i)=>$"{i}: {s.GetType().Name} — {s.SourceKey}"));da.SetData(1,OpenClEmitter.Body(p.Value));}
}
public sealed class FoundationAssemblyInfo:GH_AssemblyInfo
{
    static readonly System.Lazy<System.Drawing.Bitmap?> icon=new(()=>{using var s=typeof(FoundationAssemblyInfo).Assembly.GetManifestResourceStream("Mandelhopper.PluginIcon24.png");return s is null?null:new System.Drawing.Bitmap(s);});
    public override System.Drawing.Bitmap Icon=>icon.Value!;
    public override string Name=>"Mandelhopper Orbit Foundation";
    public override string Description=>"Mandelhopper orbit steps and Cluster components (part of Mandelhopper). GPL-3.0-or-later.";
    public override string Version=>"1.0.0";
    public override GH_LibraryLicense License=>GH_LibraryLicense.opensource;
    public override Guid Id=>new("75bab5a4-2440-59a7-9f99-0c4c39f3b579");public override string AuthorName=>"Mandelhopper contributors";public override string AuthorContact=>"";
}
