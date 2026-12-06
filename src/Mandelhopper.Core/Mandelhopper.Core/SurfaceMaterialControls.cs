using System;

namespace Mandelhopper.Core;

public sealed record SurfaceMaterialControls(Vector4d? Color = null, double Shading = 1.0, TextureLayerControls? ColorTexture = null, PerlinLayerControls? SurfacePerlin = null, GradientLayerControls? SurfaceGradient = null)
{
	public Vector4d EffectiveColor => Color ?? new Vector4d(0.762951094834821, 0.762951094834821, 0.762951094834821, 1.0);

	public void Validate()
	{
		if (!EffectiveColor.IsFinite || !double.IsFinite(Shading) || Shading < 0.0)
		{
			throw new ArgumentException("Invalid surface material settings.");
		}
		ValidateType(ColorTexture, TextureLayerType.Color, "Color Texture");
		ValidateType(SurfacePerlin, PerlinLayerType.Surface, "Surface Perlin");
		ValidateType(SurfaceGradient, MaterialGradientChannel.Surface, "Surface Gradient");
	}

	private static void ValidateType(TextureLayerControls? v, TextureLayerType t, string n)
	{
		if ((object)v != null)
		{
			v.Validate();
			if (v.Type != t)
			{
				throw new ArgumentException($"{n} requires a {t} Texture Layer, received {v.Type}.");
			}
		}
	}

	private static void ValidateType(PerlinLayerControls? v, PerlinLayerType t, string n)
	{
		if ((object)v != null)
		{
			v.Validate();
			if (v.Type != t)
			{
				throw new ArgumentException($"{n} requires a {t} Perlin Layer, received {v.Type}.");
			}
		}
	}

	private static void ValidateType(GradientLayerControls? v, MaterialGradientChannel t, string n)
	{
		if ((object)v != null)
		{
			v.Validate();
			if (v.Type != t)
			{
				throw new ArgumentException($"{n} requires a {t} Gradient Layer, received {v.Type}.");
			}
		}
	}
}
