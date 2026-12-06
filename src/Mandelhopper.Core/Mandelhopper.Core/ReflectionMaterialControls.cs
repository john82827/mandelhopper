using System;

namespace Mandelhopper.Core;

public sealed record ReflectionMaterialControls(double Reflectance = 0.0, bool FresnelReflectance = false, double IndexOfRefraction = 1.5, TextureLayerControls? ReflectanceTexture = null, PerlinLayerControls? ReflectancePerlin = null, GradientLayerControls? ReflectanceGradient = null)
{
	public void Validate()
	{
		if (!double.IsFinite(Reflectance) || Reflectance < 0.0 || !double.IsFinite(IndexOfRefraction) || IndexOfRefraction < 0.0 || (FresnelReflectance && IndexOfRefraction <= 1E-10))
		{
			throw new ArgumentException("Invalid reflection material settings.");
		}
		MaterialLayerValidation.Texture(ReflectanceTexture, TextureLayerType.Reflectance, "Reflectance Texture");
		MaterialLayerValidation.Perlin(ReflectancePerlin, PerlinLayerType.Reflectance, "Reflectance Perlin");
		MaterialLayerValidation.Gradient(ReflectanceGradient, MaterialGradientChannel.Reflectance, "Reflectance Gradient");
	}
}
