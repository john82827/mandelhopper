using System;

namespace Mandelhopper.Core;

public sealed record LuminosityMaterialControls(double Strength = 0.0, Vector4d? Color = null, TextureLayerControls? LuminosityTexture = null, PerlinLayerControls? LuminosityPerlin = null, GradientLayerControls? LuminosityGradient = null)
{
	public Vector4d EffectiveColor => Color ?? new Vector4d(1.0, 1.0, 1.0, 1.0);

	public void Validate()
	{
		if (!EffectiveColor.IsFinite || !double.IsFinite(Strength) || Strength < 0.0)
		{
			throw new ArgumentException("Invalid luminosity material settings.");
		}
		MaterialLayerValidation.Texture(LuminosityTexture, TextureLayerType.Luminosity, "Luminosity Texture");
		MaterialLayerValidation.Perlin(LuminosityPerlin, PerlinLayerType.Luminosity, "Luminosity Perlin");
		MaterialLayerValidation.Gradient(LuminosityGradient, MaterialGradientChannel.Luminosity, "Luminosity Gradient");
	}
}
