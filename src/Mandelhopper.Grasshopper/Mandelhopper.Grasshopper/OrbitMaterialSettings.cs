// SPDX-License-Identifier: GPL-3.0-or-later
using System;using Grasshopper.Kernel;using Mandelhopper.Core;
namespace Mandelhopper.Grasshopper;
public sealed class OrbitMaterialSettings:MandelhopperComponent{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public OrbitMaterialSettings():base("Orbit Material ID","Orbit Material","Assign an Orbit Field to a material in Scene Materials before Boolean composition. Changes material identity only; iterations and DE remain unchanged. Primitive material IDs are configured on Primitive Field.","Mandelhopper",global::Mandelhopper.Orbit.Grasshopper.RibbonCategories.Field){}
 public override Guid ComponentGuid=>new("a0690000-a306-4f02-b22b-a06900000005");
 protected override void RegisterInputParams(GH_InputParamManager p){p.AddParameter(new FieldParameter(),"Field","F","Complete Orbit Field from Steps, UserObjects or Fract Scene.",GH_ParamAccess.item);p.AddBooleanParameter("Enabled","E","False passes the existing identity unchanged.",GH_ParamAccess.item,false);p.AddIntegerParameter("Material ID","ID","0 inherits the base material;1..65535 selects an existing ID in Scene Materials. Default1.",GH_ParamAccess.item,1);}
 protected override void RegisterOutputParams(GH_OutputParamManager p)=>p.AddParameter(new FieldParameter(),"Field","F","Connect to Boolean composition before the Field selector. Configure Scene Materials through Material Settings.",GH_ParamAccess.item);
 protected override void SolveInstance(IGH_DataAccess d){var f=new FieldGoo();bool e=false;int id=1;if(!d.GetData(0,ref f)||!d.GetData(1,ref e)||!d.GetData(2,ref id))return;try{d.SetData(0,new FieldGoo(e?OfficialFieldPatches.Wrap(f.Value,FieldOrbitMaterial.Apply(f.Value,id),OfficialParameterOwnership.OrbitMaterial,q=>q.Main(OfficialParameterOwnership.OrbitMaterial,"formula_material_id",id)):f.Value));Message=e?"Material "+id:"Pass through";}catch(Exception ex){d.SetDataTree(0,new global::Grasshopper.Kernel.Data.GH_Structure<FieldGoo>());AddRuntimeMessage(GH_RuntimeMessageLevel.Error,ex.Message);}}
}
