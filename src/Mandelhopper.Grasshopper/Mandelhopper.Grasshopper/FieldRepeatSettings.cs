// SPDX-License-Identifier: GPL-3.0-or-later
using System;using Grasshopper.Kernel;using Mandelhopper.Core;using Rhino.Geometry;
namespace Mandelhopper.Grasshopper;
public sealed class FieldRepeatSettings:MandelhopperComponent{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public FieldRepeatSettings():base("Field Repeat","Field Repeat","Periodic mapping of a complete Field at this point in its placement chain. Unlike Seed Repeat, it can lie between independent transforms or repeat a complete Boolean scene. Coordinate texture/displacement sampling remains guarded.","Mandelhopper",global::Mandelhopper.Orbit.Grasshopper.RibbonCategories.Field){}
 public override Guid ComponentGuid=>new("a0690000-a306-4f02-b22b-a06900000006");
 protected override void RegisterInputParams(GH_InputParamManager p){p.AddParameter(new FieldParameter(),"Field","F","Complete Field. A transform after this component places the repeating frame; a transform before it places the repeated geometry inside each cell.",GH_ParamAccess.item);p.AddBooleanParameter("Enabled","E","False preserves the original field.",GH_ParamAccess.item,false);p.AddVectorParameter("Periods","P","XYZ periods, default5,5,5. Zero/negative axes remain unchanged.",GH_ParamAccess.item,new Vector3d(5,5,5));}
 protected override void RegisterOutputParams(GH_OutputParamManager p)=>p.AddParameter(new FieldParameter(),"Field","F","Repeat-aware field; connect before the shared Field selector.",GH_ParamAccess.item);
 protected override void SolveInstance(IGH_DataAccess d){var f=new FieldGoo();bool e=false;var p=new Vector3d(5,5,5);if(!d.GetData(0,ref f)||!d.GetData(1,ref e)||!d.GetData(2,ref p))return;try{d.SetData(0,new FieldGoo(e?OfficialFieldPatches.Wrap(f.Value,FieldRepeatNode.Apply(f.Value,new(p.X,p.Y,p.Z)),OfficialParameterOwnership.CompleteRepeat,q=>q.Block(OfficialParameterOwnership.CompleteRepeat,"⟦Whole-Field repeat corresponds only to official Boolean operands (formula_repeat_N or global repeat)‖完整 Field 重複只在原版 Boolean 運算元中有對應（formula_repeat_N 或全域 repeat）⟧")):f.Value));Message=e?"Field repeat":"Pass through";}catch(Exception ex){d.SetDataTree(0,new global::Grasshopper.Kernel.Data.GH_Structure<FieldGoo>());AddRuntimeMessage(GH_RuntimeMessageLevel.Error,ex.Message);}}
}
