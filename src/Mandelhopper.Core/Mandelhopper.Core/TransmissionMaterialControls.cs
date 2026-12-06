// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Core;
/// <summary>Surface transmission, Snell refraction and Beer-Lambert interior absorption.</summary>
public sealed record TransmissionMaterialControls(double Transparency = 0, double IndexOfRefraction = 1.5,
 Vector4d? TransmissionColor = null, Vector4d? AbsorptionColor = null, double AbsorptionDensity = 0,
 int MaximumInterfaces = 8, int InteriorSteps = 8192, double InteriorDetail = 1, int Quality = 2, int MaximumRays = 256, TransmissionSamplingControls? Sampling = null)
{
 // Enables the existing official optical ray tree for opaque materials as well.
 public bool SceneReflections {get;init;}
 public GradientLayerControls? ColorGradient {get;init;}
 public TextureLayerControls? ColorTexture {get;init;}
 public TextureLayerControls? AlphaTexture {get;init;}
 public PerlinLayerControls? ColorPerlin {get;init;}
 public PerlinLayerControls? AlphaPerlin {get;init;}
 public bool HasPerlin => ColorPerlin?.Active == true || AlphaPerlin?.Active == true;
 public InteriorMediumControls? InteriorMedium {get;init;}
 public InteriorMediumControls EffectiveInteriorMedium=>InteriorMedium??new();
 public Vector4d EffectiveTransmissionColor => TransmissionColor ?? new(1,1,1,1);
 public Vector4d EffectiveAbsorptionColor => AbsorptionColor ?? new(1,1,1,1);
 public TransmissionSamplingControls EffectiveSampling => Sampling ?? new(Enabled:false);
 public void Validate() {
  MaterialLayerValidation.Texture(ColorTexture,TextureLayerType.Transparency,"Transmission Color Texture");MaterialLayerValidation.Texture(AlphaTexture,TextureLayerType.TransparencyAlpha,"Transmission Alpha Texture");
  MaterialLayerValidation.Gradient(ColorGradient,MaterialGradientChannel.Transparency,"Transparency Gradient");
  MaterialLayerValidation.Perlin(ColorPerlin,PerlinLayerType.Transparency,"Transparency Color Perlin");
  MaterialLayerValidation.Perlin(AlphaPerlin,PerlinLayerType.TransparencyAlpha,"Transparency Alpha Perlin");
  if(HasPerlin && Quality != 2)throw new NotSupportedException("Transparency Perlin requires official Q2 optical rays.");
  EffectiveSampling.Validate();EffectiveInteriorMedium.Validate();if(EffectiveInteriorMedium.Active&&(Quality!=2||AbsorptionDensity!=0))throw new NotSupportedException("Official Interior Medium uses Q2 and cannot combine with the separate Beer-Lambert absorption model.");
  static bool Color(Vector4d c) => c.IsFinite && c.X>=0 && c.X<=1 && c.Y>=0 && c.Y<=1 && c.Z>=0 && c.Z<=1;
  if(!double.IsFinite(Transparency)||Transparency<0||Transparency>1||!double.IsFinite(IndexOfRefraction)||IndexOfRefraction<1||IndexOfRefraction>10||
   !double.IsFinite(AbsorptionDensity)||AbsorptionDensity<0||AbsorptionDensity>1e6||!Color(EffectiveTransmissionColor)||!Color(EffectiveAbsorptionColor)||
   (Quality<0||Quality>2)||MaximumRays<2||MaximumRays>65536||MaximumInterfaces<1||MaximumInterfaces>32||InteriorSteps<32||InteriorSteps>100000||!double.IsFinite(InteriorDetail)||InteriorDetail<=0||InteriorDetail>100)
   throw new ArgumentException("Invalid transmission material: T 0..1, IOR 1..10, nonnegative density, RGB 0..1, interfaces 1..32, interior steps 32..100000, detail (0,100].");
 }
 public float[] Pack(bool interactive=false,int sampleIndex=0) { Validate(); var a=EffectiveAbsorptionColor;var t=EffectiveTransmissionColor;
  return [(float)Transparency,(float)IndexOfRefraction,(float)AbsorptionDensity,(float)a.X,(float)a.Y,(float)a.Z,MaximumInterfaces,InteriorSteps,(float)t.X,(float)t.Y,(float)t.Z,(float)InteriorDetail,Quality,interactive?1:0,MaximumRays,EffectiveSampling.Enabled&&!interactive&&Quality==2?1:0,EffectiveSampling.TraceDepth,sampleIndex,(float)EffectiveSampling.DispersionGain,EffectiveSampling.SpectralMode,EffectiveSampling.Seed]; }
}
