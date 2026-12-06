// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Linq;
namespace Mandelhopper.Core;
/// <summary>Pinned ray_recursion.cl stepwise interior color/opacity; distinct
/// from homogeneous Beer-Lambert attenuation.</summary>
public sealed record InteriorMediumControls(bool Enabled=false,double Transparency=1,Vector4d? Color=null,int MaximumSamples=0){
 public bool InsideColoring {get;init;}
 public bool SubsurfaceScattering {get;init;}
 public Vector4d EffectiveColor=>Color??new(1,1,1,1);public bool Active=>Enabled&&(Transparency<1||InsideColoring||SubsurfaceScattering);
 public void Validate(){var c=EffectiveColor;if(!double.IsFinite(Transparency)||Transparency<0||Transparency>1||!c.IsFinite||new[]{c.X,c.Y,c.Z}.Any(v=>v<0||v>1)||MaximumSamples<0||MaximumSamples>100000)throw new ArgumentException("Interior Medium requires transparency0..1, RGB0..1 and sample limit0..100000;0 follows March Settings steps.");}
 public static TransmissionMaterialControls ForMotion(TransmissionMaterialControls t)=>t.EffectiveInteriorMedium.Active?t with{InteriorMedium=t.EffectiveInteriorMedium with{Enabled=false}}:t;
 public static bool IsActive(MaterialControls? material)=>material?.Transmission?.EffectiveInteriorMedium.Active==true||material?.SceneMaterials?.Entries.Any(e=>e.Material.Transmission?.EffectiveInteriorMedium.Active==true)==true;
}
