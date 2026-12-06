// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Linq;
namespace Mandelhopper.Core;
/// <summary>compute_fractal.cpp: local=Rz*Ry*Rx*(world-position).
/// Reuses the existing complete-field affine node, outside the shared orbit.</summary>
internal static class FractPlacementAdapter{
 internal static FieldGraph Read(FractAccess a,FieldGraph field){
  var p=a.V("fractal_position");var r=a.V("fractal_rotation");var repeat=a.V("repeat");
  if(repeat.Length!=0){if(a.B("boolean_operators"))field=FieldRepeatNode.Apply(field,repeat);else field=FieldSeedRepeat.Apply(field,repeat);}
  if(p.Length==0&&r.Length==0)return field;
  var coordinates=Rotation(r).Compose(new FieldAffine(M03:-p.X,M13:-p.Y,M23:-p.Z));
  a.Issues.Add(new("mapping","placement","Official global position/SetRotation2 reuses the existing Field Transform around the complete nine-slot orbit; no per-iteration rotation or orbit-state substitution.",false));
  return FieldTransformNode.Apply(field,coordinates.Inverse());
 }
 internal static FieldAffine Rotation(Vector4d r){
  double x=r.X/180*Math.PI,y=r.Y/180*Math.PI,z=r.Z/180*Math.PI;
  double cx=Math.Cos(x),sx=Math.Sin(x),cy=Math.Cos(y),sy=Math.Sin(y),cz=Math.Cos(z),sz=Math.Sin(z);
  var rx=new FieldAffine(M11:cx,M12:-sx,M21:sx,M22:cx);
  var ry=new FieldAffine(M00:cy,M02:sy,M20:-sy,M22:cy);
  var rz=new FieldAffine(M00:cz,M01:-sz,M10:sz,M11:cz);
  return rz.Compose(ry).Compose(rx);
 }
 internal static bool TryUnwrap(FieldGraph field,out FieldGraph source,out Vector4d position,out Vector4d rotation){
  source=field;position=new();rotation=new();if(field.Root is not FieldTransformNode)return false;
  var total=FieldAffine.Identity;var node=field.Root;
  while(node is FieldTransformNode t){total=total.Compose(t.Transform);node=t.Input;}
  var v=total.Values;for(int i=0;i<3;i++)for(int j=0;j<3;j++){double dot=0;for(int k=0;k<3;k++)dot+=v[k*4+i]*v[k*4+j];if(Math.Abs(dot-(i==j?1:0))>1e-10)return false;}
  double det=total.M00*(total.M11*total.M22-total.M12*total.M21)-total.M01*(total.M10*total.M22-total.M12*total.M20)+total.M02*(total.M10*total.M21-total.M11*total.M20);if(Math.Abs(det-1)>1e-10)return false;
  position=new(total.M03,total.M13,total.M23);var r=total.Inverse();double y=Math.Asin(Math.Clamp(-r.M20,-1,1));double x,z;
  if(Math.Abs(Math.Cos(y))>1e-8){x=Math.Atan2(r.M21,r.M22);z=Math.Atan2(r.M10,r.M00);}else{x=0;z=Math.Atan2(-r.M01,r.M11);}
  rotation=new(x*180/Math.PI,y*180/Math.PI,z*180/Math.PI);source=field with{Root=node};return true;
 }
 /// <summary>Inverse of the import's placement: a local-to-world affine made of a rotation (upstream
 /// coordinate rotation <see cref="Rotation"/>), a uniform positive scale and a translation.</summary>
 internal static bool TryDecompose(FieldAffine localToWorld,out Vector4d position,out Vector4d rotation,out double scale){
  position=new();rotation=new();scale=1;var t=localToWorld;
  double det=t.M00*(t.M11*t.M22-t.M12*t.M21)-t.M01*(t.M10*t.M22-t.M12*t.M20)+t.M02*(t.M10*t.M21-t.M11*t.M20);if(!(det>0))return false;
  scale=Math.Cbrt(det);var v=t.Values;for(int i=0;i<3;i++)for(int j=0;j<3;j++){double dot=0;for(int k=0;k<3;k++)dot+=v[k*4+i]*v[k*4+j];if(Math.Abs(dot/(scale*scale)-(i==j?1:0))>1e-9)return false;}
  position=new(t.M03,t.M13,t.M23);
  // coordinate rotation R = (linear part / scale)^-1 = transpose
  double r00=t.M00/scale,r01=t.M10/scale,r10=t.M01/scale,r11=t.M11/scale,r20=t.M02/scale,r21=t.M12/scale,r22=t.M22/scale;
  double y=Math.Asin(Math.Clamp(-r20,-1,1));double x,z;
  if(Math.Abs(Math.Cos(y))>1e-8){x=Math.Atan2(r21,r22);z=Math.Atan2(r10,r00);}else{x=0;z=Math.Atan2(-r01,r11);}
  rotation=Clean(new Vector4d(x*180/Math.PI,y*180/Math.PI,z*180/Math.PI));position=Clean(position);scale=Clean(scale);return true;
 }
 internal static bool HasCoordinateTextures(CapturePreset preset)=>preset.Material is{} m&&(m.EffectiveTextureLayers.Any(t=>t.Enabled)||m.EffectivePerlinNoise.EffectiveColor.Enabled||m.EffectivePerlinNoise.EffectiveLuminosity.Enabled||m.EffectivePerlinNoise.EffectiveDisplacement.Enabled||m.EffectivePerlinNoise.EffectiveReflectance.Enabled||m.EffectivePerlinLayers.Any(t=>t.Active)||m.EffectiveGradientLayers.Any(t=>t.Enabled))||preset.Texture is{} t&&(t.ColorEnabled||t.LuminosityEnabled||t.DiffusionEnabled||t.RoughnessEnabled||t.NormalMapEnabled||t.ReflectanceEnabled||t.DisplacementEnabled);
 /// <summary>Removes the decomposition's rounding noise: |x| &lt; 1e-12 is 0, and a value within 1e-10 of 9 decimals is that value.</summary>
 static double Clean(double v){if(Math.Abs(v)<1e-12)return 0;double r=Math.Round(v,9);return Math.Abs(v-r)<1e-10?r:v;}
 static Vector4d Clean(Vector4d v)=>new(Clean(v.X),Clean(v.Y),Clean(v.Z),Clean(v.W));
}
