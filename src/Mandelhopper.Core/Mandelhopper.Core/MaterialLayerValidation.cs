using System;

namespace Mandelhopper.Core;

public static class MaterialLayerValidation
{
	public static void Texture(TextureLayerControls? v, TextureLayerType t, string n)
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

	public static void Perlin(PerlinLayerControls? v, PerlinLayerType t, string n)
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

	public static void Gradient(GradientLayerControls? v, MaterialGradientChannel t, string n)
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
