using System;
using System.Linq;

namespace Mandelhopper.Core;

public sealed record MaterialControls(Vector4d? SurfaceColor = null, double Shading = 1.0, bool PlasticSpecular = true, double Specular = 5.0, double SpecularWidth = 0.05, Vector4d? SpecularColor = null, bool Metallic = true, double MetallicSpecular = 2.0, double MetallicWidth = 1.0, double Luminosity = 0.0, Vector4d? LuminosityColor = null, bool RoughSurface = false, double SurfaceRoughness = 0.01, double MetallicRoughness = 0.1, double Reflectance = 0.0, bool FresnelReflectance = false, double IndexOfRefraction = 1.5, PerlinNoiseControls? PerlinNoise = null, TextureLayerControls[]? TextureLayers = null, PerlinLayerControls[]? PerlinLayers = null, GradientLayerControls[]? GradientLayers = null, TransmissionMaterialControls? Transmission = null)
{
 public TextureFractalizationControls? TextureFractalization {get;init;}
 public TextureFractalizationControls EffectiveTextureFractalization=>TextureFractalization??new();
 public IridescenceControls? Iridescence {get;init;}
 public IridescenceControls EffectiveIridescence=>Iridescence??new();
 public SceneMaterialControls? SceneMaterials {get;init;}
 public Vector4d? ReflectionColor {get;init;}
 public Vector4d EffectiveReflectionColor=>ReflectionColor??new(1,1,1,1);
 public bool HasReflectancePerlin=>EffectivePerlinLayers.FirstOrDefault(p=>p.Type==PerlinLayerType.Reflectance)?.Active??(EffectivePerlinNoise.EffectiveField.Enabled&&EffectivePerlinNoise.EffectiveReflectance.Enabled);
 public bool HasSignedReflectancePerlin=>NeedsOwnOptics(this)&&HasReflectancePerlin&&
  (EffectivePerlinLayers.FirstOrDefault(p=>p.Type==PerlinLayerType.Reflectance)?.Intensity??EffectivePerlinNoise.EffectiveReflectance.Intensity)>1;
 public bool HasReflectionTint=>EffectiveReflectionColor.X!=1||EffectiveReflectionColor.Y!=1||EffectiveReflectionColor.Z!=1;
 public static bool HasIridescence(MaterialControls? m)=>m?.EffectiveIridescence.Enabled==true||m?.SceneMaterials?.Entries.Any(e=>e.Material.EffectiveIridescence.Enabled)==true;
 public static bool NeedsOwnOptics(MaterialControls? m)=>m?.Transmission is {} t && (t.Transparency>0 || t.SceneReflections && m.Reflectance>0);
 public static bool NeedsOptics(MaterialControls? m)=>NeedsOwnOptics(m)||m?.SceneMaterials?.Entries.Any(e=>NeedsOwnOptics(e.Material))==true;
	public Vector4d EffectiveSurfaceColor => SurfaceColor ?? new Vector4d(0.762951094834821, 0.762951094834821, 0.762951094834821, 1.0);

	public Vector4d EffectiveSpecularColor => SpecularColor ?? new Vector4d(1.0, 1.0, 1.0, 1.0);

	public Vector4d EffectiveLuminosityColor => LuminosityColor ?? new Vector4d(1.0, 1.0, 1.0, 1.0);

	public PerlinNoiseControls EffectivePerlinNoise => PerlinNoise ?? new PerlinNoiseControls();

    public bool HasSignedTransmission => NeedsOwnOptics(this) &&
        (Transmission?.ColorPerlin is {Active:true} noise && (noise.Intensity>1 || noise.VolumeIntensity>1) ||
         EffectiveTextureLayers.Any(t=>t.Enabled&&(t.Type is TextureLayerType.Transparency or TextureLayerType.TransparencyAlpha)&&(t.Amount>1||t.VolumeAmount>1)));

	// 0.3.77-beta.12：原版一個材質只有一組貼圖座標（texture_mapping_type／center／scale／rotation）：所有圖層使用第一個啟用圖層的座標
	public TextureLayerControls[] EffectiveTextureLayers { get {
		var all=(TextureLayers??Array.Empty<TextureLayerControls>()).Concat(new[]{Transmission?.ColorTexture,Transmission?.AlphaTexture}.OfType<TextureLayerControls>()).ToArray();
		var first=all.FirstOrDefault(t=>t.Enabled);if(first is null)return all;
		return all.Select(t=>t.Enabled&&!ReferenceEquals(t,first)?t with{Mapping=first.Mapping,Center=first.EffectiveCenter,Scale=first.EffectiveScale,RotationDegrees=first.EffectiveRotationDegrees}:t).ToArray(); } }
	/// <summary>啟用的貼圖圖層座標不同（只有第一個的座標有作用）。</summary>
	public bool HasDifferingTextureTransforms { get { var on=(TextureLayers??Array.Empty<TextureLayerControls>()).Concat(new[]{Transmission?.ColorTexture,Transmission?.AlphaTexture}.OfType<TextureLayerControls>()).Where(t=>t.Enabled).ToArray();
		return on.Any(t=>t.Mapping!=on[0].Mapping||t.EffectiveCenter!=on[0].EffectiveCenter||t.EffectiveScale!=on[0].EffectiveScale||t.EffectiveRotationDegrees!=on[0].EffectiveRotationDegrees); } }

	public PerlinLayerControls[] EffectivePerlinLayers => PerlinLayers ?? Array.Empty<PerlinLayerControls>();

	public GradientLayerControls[] EffectiveGradientLayers => Transmission?.ColorGradient is{} g?(GradientLayers??Array.Empty<GradientLayerControls>()).Append(g).ToArray():GradientLayers??Array.Empty<GradientLayerControls>();

	public void Validate()
	{
        SceneMaterials?.Validate(this);
        if(EffectiveTextureLayers.Any(t=>t.Enabled&&t.Type is TextureLayerType.Transparency or TextureLayerType.TransparencyAlpha)){if(Transmission?.Quality!=2)throw new NotSupportedException("Optical image textures require official Q2 rays.");}
        var reflection=EffectiveReflectionColor;if(!reflection.IsFinite||reflection.X<0||reflection.X>1||reflection.Y<0||reflection.Y>1||reflection.Z<0||reflection.Z>1)throw new ArgumentException("Reflection Color requires finite RGB in0..1.");
        if(HasSignedReflectancePerlin&&(Transmission?.Quality!=2||Transmission.EffectiveSampling.Enabled))throw new NotSupportedException("Signed reflectance Perlin requires deterministic Q2 rays without Glass Sampling.");
        if(HasSignedTransmission&&(Transmission?.Quality!=2||Transmission.EffectiveSampling.Enabled||HasReflectancePerlin))throw new NotSupportedException("Signed optical transmission requires deterministic Q2 rays without Glass Sampling or reflectance Perlin.");
        if(NeedsOwnOptics(this)&&Reflectance>1&&(Transmission?.Quality!=2||HasReflectancePerlin||Transmission.EffectiveSampling.Enabled))throw new NotSupportedException("Scene reflectance above1 requires deterministic Q2 signed radiance reduction without reflectance Perlin or Glass Sampling.");
        if(HasReflectionTint&&NeedsOptics(this)&&Transmission?.Quality!=2)throw new NotSupportedException("Colored scene reflections require the validated Q2 optical path, not the legacy Q0/Q1 approximations.");
        if(HasReflectionTint&&Reflectance>0&&HasReflectancePerlin&&!NeedsOwnOptics(this))throw new NotSupportedException("Reflection Color with active reflectance Perlin needs a validated combined adapter; no tint/gradient substitute is assumed.");
		if (!EffectiveSurfaceColor.IsFinite || !EffectiveSpecularColor.IsFinite || !EffectiveLuminosityColor.IsFinite || new double[10] { Shading, Specular, SpecularWidth, MetallicSpecular, MetallicWidth, Luminosity, SurfaceRoughness, MetallicRoughness, Reflectance, IndexOfRefraction }.Any((double v) => !double.IsFinite(v) || v < 0.0) || SurfaceRoughness > 1.0 || SpecularWidth <= 1E-10 || MetallicWidth <= 1E-10 || (FresnelReflectance && IndexOfRefraction <= 1E-10))
		{
			throw new ArgumentException("Invalid official material settings.");
		}
		EffectiveIridescence.Validate();
        if(EffectiveIridescence.Enabled&&NeedsOwnOptics(this)&&(Transmission?.Quality!=2||Reflectance>0&&HasReflectancePerlin))throw new NotSupportedException("Iridescence optics require Q2 and a validated RGB reflectance channel; legacy Q0/Q1 and reflectance Perlin remain guarded.");
		Transmission?.Validate();
		EffectiveTextureFractalization.Validate();
		EffectivePerlinNoise.Validate();
		TextureLayerControls[] effectiveTextureLayers = EffectiveTextureLayers;
		for (int num = 0; num < effectiveTextureLayers.Length; num++)
		{
			effectiveTextureLayers[num].Validate();
		}
		PerlinLayerControls[] effectivePerlinLayers = EffectivePerlinLayers;
		for (int num = 0; num < effectivePerlinLayers.Length; num++)
		{
			effectivePerlinLayers[num].Validate();
		}
		GradientLayerControls[] effectiveGradientLayers = EffectiveGradientLayers;
		for (int num = 0; num < effectiveGradientLayers.Length; num++)
		{
			effectiveGradientLayers[num].Validate();
		}
		if ((from x in EffectiveTextureLayers
			group x by x.Type).Any((IGrouping<TextureLayerType, TextureLayerControls> x) => x.Count() > 1) || (from x in EffectivePerlinLayers
			group x by x.Type).Any((IGrouping<PerlinLayerType, PerlinLayerControls> x) => x.Count() > 1) || (from x in EffectiveGradientLayers
			group x by x.Type).Any((IGrouping<MaterialGradientChannel, GradientLayerControls> x) => x.Count() > 1))
		{
			throw new ArgumentException("Material accepts at most one layer of each type.");
		}
	}
}
