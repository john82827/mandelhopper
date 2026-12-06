using System;

namespace Mandelhopper.Core;

public sealed record RoughSurfaceControls(bool Enabled = false, double SurfaceRoughness = 0.01, double MetallicRoughness = 0.1, TextureLayerControls? RoughnessTexture = null, GradientLayerControls? RoughnessGradient = null)
{
	public void Validate()
	{
		if (!double.IsFinite(SurfaceRoughness) || SurfaceRoughness < 0.0 || SurfaceRoughness > 1.0 || !double.IsFinite(MetallicRoughness) || MetallicRoughness < 0.0)
		{
			throw new ArgumentException("Invalid rough-surface settings.");
		}
		MaterialLayerValidation.Texture(RoughnessTexture, TextureLayerType.Roughness, "Roughness Texture");
		MaterialLayerValidation.Gradient(RoughnessGradient, MaterialGradientChannel.Roughness, "Roughness Gradient");
	}
}
