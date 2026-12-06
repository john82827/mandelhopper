// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Drawing;
using Grasshopper.Kernel;
using Mandelhopper.Core;
namespace Mandelhopper.Grasshopper;
public sealed class TransmissionMaterialSettings : MandelhopperComponent {
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override Guid ComponentGuid => new("852da620-f1ed-4bf8-b13c-2b55dc4d1712");// 0.3.77-beta.12 新版面（沒有吸收輸入）
 public override GH_Exposure Exposure => GH_Exposure.primary;
 public TransmissionMaterialSettings():base("Transmission Material Settings","Transmission","Official Mandelbulber 2.34 transparency: transparency of surface, index of refraction, transparency color, ray depth (reflections_max), optional official interior (Interior Medium) and the official transparency gradient / texture / Perlin channels. Mandelhopper-only quality, sampling and ray budgets were removed in 0.3.77-beta.12.","Mandelhopper","03 Surface & Light"){}
 protected override void RegisterInputParams(GH_InputParamManager p){
  p.AddNumberParameter("Transparency","T","Official transparency_of_surface 0..1. Zero keeps the surface opaque.",GH_ParamAccess.item,0);
  p.AddNumberParameter("Index of Refraction","IOR","Official transparency_index_of_refraction.",GH_ParamAccess.item,1.5);
  p.AddColourParameter("Transmission Color","TC","Official transparency_color.",GH_ParamAccess.item,Color.White);
  p.AddIntegerParameter("Ray Depth","D","Official reflections_max (reflection/refraction ray depth) 1..31, shared with scene reflections and Monte Carlo GI depth as in the official program.",GH_ParamAccess.item,5);
  p.AddParameter(new InteriorMediumParameter(),"Interior Medium","IM","Optional official interior (transparency_of_interior, interior color, inside coloring, subsurface scattering) from Interior Medium Settings.",GH_ParamAccess.item);p[4].Optional=true;
  p.AddParameter(new GradientLayerParameter(),"Transparency Gradient","TG","Optional official transparency gradient.",GH_ParamAccess.item);p[5].Optional=true;
  p.AddParameter(new TextureLayerParameter(),"Transparency Color Texture","TT","Optional official transparency texture.",GH_ParamAccess.item);p[6].Optional=true;
  p.AddParameter(new TextureLayerParameter(),"Transparency Alpha Texture","TA","Optional official transparency alpha texture.",GH_ParamAccess.item);p[7].Optional=true;
  p.AddParameter(new PerlinLayerParameter(),"Transparency Color Perlin","PC","Optional official transparency color Perlin noise.",GH_ParamAccess.item);p[8].Optional=true;
  p.AddParameter(new PerlinLayerParameter(),"Transparency Alpha Perlin","PA","Optional official transparency alpha Perlin noise.",GH_ParamAccess.item);p[9].Optional=true;
 }
 protected override void RegisterOutputParams(GH_OutputParamManager p){p.AddParameter(new TransmissionMaterialParameter(),"Transmission","T","Connect to Material Settings Transmission input.",GH_ParamAccess.item);}
 protected override void SolveInstance(IGH_DataAccess da){
  double t=0,ior=1.5;int depth=5;Color tint=Color.White;
  if(!da.GetData(0,ref t)||!da.GetData(1,ref ior)||!da.GetData(2,ref tint)||!da.GetData(3,ref depth))return;
  var medium=new InteriorMediumGoo();bool hasMedium=da.GetData(4,ref medium);
  var gradient=new GradientLayerGoo();bool hasGradient=da.GetData(5,ref gradient);
  var texture=new TextureLayerGoo();bool hasTexture=da.GetData(6,ref texture);var alpha=new TextureLayerGoo();bool hasAlpha=da.GetData(7,ref alpha);
  var colorPerlin=new PerlinLayerGoo();bool hasColorPerlin=da.GetData(8,ref colorPerlin);
  var alphaPerlin=new PerlinLayerGoo();bool hasAlphaPerlin=da.GetData(9,ref alphaPerlin);
  try{
   if(depth<1||depth>31)throw new ArgumentException("Ray Depth must be 1..31.");
   // 原版只有 Q2 光學路徑；光線節點預算依深度給足（與 .fract 匯入相同），內部步數與精度用預設
   var v=new TransmissionMaterialControls(t,ior,new(tint.R/255.0,tint.G/255.0,tint.B/255.0,1),null,0,depth+1,Quality:2,MaximumRays:Math.Max(256,(1<<(depth+1))-1)){ColorGradient=hasGradient?gradient.Value:null,InteriorMedium=hasMedium?medium.Value:null,ColorTexture=hasTexture?texture.Value:null,AlphaTexture=hasAlpha?alpha.Value:null,ColorPerlin=hasColorPerlin?colorPerlin.Value:null,AlphaPerlin=hasAlphaPerlin?alphaPerlin.Value:null};v.Validate();da.SetData(0,new TransmissionMaterialGoo(v));}
  catch(Exception e){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,e.Message);}
 }
}
