using System;
using System.Linq;
using System.Text.Json.Serialization;

namespace Mandelhopper.Core;

public sealed class ColoringControls : IEquatable<ColoringControls>
{
	public bool Enabled { get; init; }

	public double Speed { get; init; }

	public double PaletteOffset { get; init; }

	public FractalColoringSourceControls Source { get; init; }

	public MaterialGradientControls[] Gradients { get; init; }

	public ExtraColoringControls Extra { get; init; }

	[JsonConstructor]
	public ColoringControls(bool enabled = false, double speed = 1.0, double paletteOffset = 0.0, FractalColoringSourceControls? source = null, MaterialGradientControls[]? gradients = null, ExtraColoringControls? extra = null)
	{
		Enabled = enabled;
		Speed = speed;
		PaletteOffset = paletteOffset;
		Source = source ?? new FractalColoringSourceControls();
		Gradients = gradients ?? new MaterialGradientControls[1]
		{
			new MaterialGradientControls()
		};
		Extra = extra ?? new ExtraColoringControls();
	}

	public void Validate()
	{
		if (!double.IsFinite(Speed) || Speed < 0.0 || Speed > 1000000000000000.0 || !double.IsFinite(PaletteOffset) || PaletteOffset < 0.0 || PaletteOffset > 256.0)
		{
			throw new ArgumentException("Invalid official palette speed or offset.");
		}
		Source.Validate();
		Extra.Validate();
		if (Gradients.Length > 7 || (from x in Gradients
			group x by x.Channel).Any((IGrouping<MaterialGradientChannel, MaterialGradientControls> x) => x.Count() > 1))
		{
			throw new ArgumentException("Use at most one gradient per channel.");
		}
		MaterialGradientControls[] gradients = Gradients;
		for (int num = 0; num < gradients.Length; num++)
		{
			gradients[num].Validate();
		}
	}

	public MaterialGradientControls Gradient(MaterialGradientChannel channel)
	{
		return Gradients.FirstOrDefault((MaterialGradientControls x) => x.Channel == channel) ?? new MaterialGradientControls(channel, enabled: false);
	}

	public bool Equals(ColoringControls? other)
	{
		if (other != null && Enabled == other.Enabled && Speed.Equals(other.Speed) && PaletteOffset.Equals(other.PaletteOffset) && Source == other.Source && Gradients.SequenceEqual(other.Gradients))
		{
			return Extra == other.Extra;
		}
		return false;
	}

	public override bool Equals(object? obj)
	{
		return Equals(obj as ColoringControls);
	}

	public override int GetHashCode()
	{
		HashCode hashCode = default(HashCode);
		hashCode.Add(Enabled);
		hashCode.Add(Speed);
		hashCode.Add(PaletteOffset);
		hashCode.Add(Source);
		hashCode.Add(Extra);
		MaterialGradientControls[] gradients = Gradients;
		foreach (MaterialGradientControls value in gradients)
		{
			hashCode.Add(value);
		}
		return hashCode.ToHashCode();
	}
}
