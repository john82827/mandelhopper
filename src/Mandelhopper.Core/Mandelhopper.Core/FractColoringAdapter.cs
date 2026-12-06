// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Linq;
namespace Mandelhopper.Core;
/// <summary>material.cpp -> existing Extra Coloring controls. Shared read/write table;
/// no per-example remapping or new orbit math.</summary>
internal static class FractColoringAdapter {
 const string Root="fractal_coloring_";
 static readonly string[] Initial={"initial_color_value:InitialValue","init_cond_enabled_false:InitialCondition","ic_rad_enabled_false:Radius","ic_rad_weight:RadiusWeight","ic_xyz_enabled_false:Xyz","ic_fabs_enabled_false:SignedXyz","xyzC_111:XyzWeights"};
 static readonly string[] Orbit={"orbit_trap_true:OrbitTrap","orbit_trap_weight:OrbitTrapWeight","aux_color_false:AuxiliaryColor","aux_color_weight:AuxiliaryColorWeight","aux_color_hybrid_weight:HybridAuxiliaryColorWeight","rad_enabled_false:Radius","rad_weight:RadiusWeight","rad_squared_enabled_false:RadiusSquared","rad_div_1e13_false:RadiusDivide1e13","rad_div_de_enabled_false:RadiusDivDe","rad_div_de_weight:RadiusDivDeWeight","rad_div_de_squared_false:RadiusDivDeSquared","rad_div_de_1e13_false:RadiusDivDeDivide1e13"};
 static readonly string[] Xyz={"xyz_bias_enabled_false:Enabled","xyz_000:AxisWeights","xyz_fabs_enabled_false:Signed","xyz_div_1e13_false:Divide1e13","xyz_x_sqrd_enabled_false:SquareX","xyz_y_sqrd_enabled_false:SquareY","xyz_z_sqrd_enabled_false:SquareZ","xyz_iter_scale:IterationScale"};
 static readonly string[] Iter={"iter_group_enabled_false:Enabled","i_start_value:StartIteration","iter_add_scale_enabled_true:AddEnabled","iter_add_scale:AddScale","iter_scale_enabled_false:MultiplyEnabled","iter_scale:MultiplyScale"};
 static readonly string[] Curves={"global_palette_false:Enabled","add_enabled_false:AddCurve","add_max:AddMaximum","add_spread:AddSpread","add_start_value:AddStart","parab_enabled_false:Parabola","parab_scale:ParabolaScale","parab_start_value:ParabolaStart","cos_enabled_false:Cosine","cos_period:CosinePeriod","cos_add:CosineAdd","cos_start_value:CosineStart","round_enabled_false:Round","round_scale:RoundScale","min_color_value:Minimum","max_color_value:Maximum"};
 internal static ExtraColoringControls Read(FractAccess a,string prefix){
  T Bind<T>(T value,string[] pairs){foreach(var pair in pairs){var p=pair.Split(':');var prop=typeof(T).GetProperty(p[1])!;string key=prefix+Root+p[0];Type type=Nullable.GetUnderlyingType(prop.PropertyType)??prop.PropertyType;object v=type==typeof(bool)?a.B(key):type==typeof(int)?a.I(key):type==typeof(Vector4d)?a.V(key):a.D(key);prop.SetValue(value,v);}return value;}
  bool enabled=a.B(prefix+Root+"extra_color_enabled_false");
  var result=new ExtraColoringControls(enabled,Bind(new ExtraColorInitialControls(Enabled:true),Initial),Bind(new ExtraColorOrbitControls(),Orbit),Bind(new ExtraColorXyzControls(),Xyz),Bind(new ExtraColorIterationControls(),Iter),Bind(new ExtraColorCurveControls(),Curves));
  // The legacy Hybrid scale branch is separate from Extra Coloring (official fractal_coloring.cl).
  bool options=a.B(prefix+Root+"extra_color_options_false");
  var weights=new HybridColorWeights(options,a.D(prefix+Root+"orbit_trap_scale1"),a.D(prefix+Root+"aux_color_scale1"),a.D(prefix+Root+"rad_div_de_scale1"));
  if(a.B("hybrid_fractal_enable"))result=result with{HybridWeights=weights};
  if(enabled&&result.EffectiveOrbit.AuxiliaryColor&&result.EffectiveOrbit.HybridAuxiliaryColorWeight!=0)a.Unsupported(prefix+Root+"aux_color_hybrid_weight","Official shared colorHybrid state is not yet exposed to the surface-color evaluator; not replaced with aux.color.");
  result.Validate();return result;
 }
 internal static void Write(ExtraColoringControls value,Action<string,object> set,Action<string,string> reject){
  const string prefix="mat1_"+Root;set(prefix+"extra_color_enabled_false",value.Enabled);
  if(value.HybridWeights is{} h){h.Validate();set(prefix+"extra_color_options_false",h.Enabled);set(prefix+"orbit_trap_scale1",h.OrbitTrap);set(prefix+"aux_color_scale1",h.Auxiliary);set(prefix+"rad_div_de_scale1",h.RadiusDivDe);}
  if(!value.Enabled)return;
  void Bind(object data,string[] pairs){foreach(var pair in pairs){var p=pair.Split(':');var prop=data.GetType().GetProperty(p[1])!;object? v=prop.GetValue(data);v??=data.GetType().GetProperty("Effective"+p[1])?.GetValue(data);if(v is null)throw new ArgumentException("Missing extra coloring value "+pair);set(prefix+p[0],v);}}
  var initial=value.EffectiveInitial;if(!initial.Enabled)initial=new();
  Bind(initial,Initial);Bind(value.EffectiveOrbit,Orbit);Bind(value.EffectiveXyz,Xyz);Bind(value.EffectiveIteration,Iter);Bind(value.EffectiveCurves,Curves);
 }
}
