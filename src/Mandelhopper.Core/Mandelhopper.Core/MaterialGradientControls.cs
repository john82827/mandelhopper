using System;
using System.Linq;
using System.Text.Json.Serialization;

namespace Mandelhopper.Core;

public sealed class MaterialGradientControls : IEquatable<MaterialGradientControls>
{
    public const int MaximumKnots = 10001;
	public MaterialGradientChannel Channel { get; init; }

	public bool Enabled { get; init; }

	public Vector4d[] Colors { get; init; }

	public double[] Positions { get; init; }

	[JsonConstructor]
	public MaterialGradientControls(MaterialGradientChannel channel = MaterialGradientChannel.Surface, bool enabled = true, Vector4d[]? colors = null, double[]? positions = null)
	{
		Channel = channel;
		Enabled = enabled;
		Colors = colors ?? DefaultColors(channel);
		Positions = positions ?? DefaultPositions(channel);
	}

	public void Validate()
	{
		bool flag = !Enum.IsDefined(Channel);
		if (!flag)
		{
			int num = Colors.Length;
			bool flag2 = ((num < 1 || num > MaximumKnots) ? true : false);
			flag = flag2;
		}
		if (flag || Colors.Length != Positions.Length || Colors.Any((Vector4d x) => !x.IsFinite) || Positions.Any((double x) => !double.IsFinite(x) || x < 0.0 || x > 1.0) || !Positions.SequenceEqual(Positions.OrderBy((double x) => x)) || Positions.Distinct().Count() != Positions.Length)
		{
			throw new ArgumentException("Gradient needs 1–10001 finite colors with the same number of unique ascending positions from 0 to 1.");
		}
	}

	public bool Equals(MaterialGradientControls? other)
	{
		if (other != null && Channel == other.Channel && Enabled == other.Enabled && Colors.SequenceEqual(other.Colors))
		{
			return Positions.SequenceEqual(other.Positions);
		}
		return false;
	}

	public override bool Equals(object? obj)
	{
		return Equals(obj as MaterialGradientControls);
	}

	public override int GetHashCode()
	{
		HashCode hashCode = default(HashCode);
		hashCode.Add(Channel);
		hashCode.Add(Enabled);
		Vector4d[] colors = Colors;
		foreach (Vector4d value in colors)
		{
			hashCode.Add(value);
		}
		double[] positions = Positions;
		foreach (double value2 in positions)
		{
			hashCode.Add(value2);
		}
		return hashCode.ToHashCode();
	}

	private static Vector4d[] DefaultColors(MaterialGradientChannel channel)
	{
		return channel switch
		{
			MaterialGradientChannel.Surface => new Vector4d[10]
			{
				Rgb(253, 96, 41),
				Rgb(105, 132, 3),
				Rgb(255, 245, 155),
				Rgb(245, 189, 34),
				Rgb(11, 94, 135),
				Rgb(198, 136, 118),
				Rgb(165, 28, 100),
				Rgb(59, 159, 238),
				Rgb(212, 255, 212),
				Rgb(171, 165, 60)
			}, 
			MaterialGradientChannel.Luminosity => new Vector4d[1]
			{
				new Vector4d(0.0, 0.0, 0.0, 1.0)
			}, 
			_ => new Vector4d[1]
			{
				new Vector4d(1.0, 1.0, 1.0, 1.0)
			}, 
		};
	}

	private static double[] DefaultPositions(MaterialGradientChannel channel)
	{
		if (channel != MaterialGradientChannel.Surface)
		{
			return new double[1];
		}
		return new double[10] { 0.0, 0.1, 0.2, 0.3, 0.4, 0.5, 0.6, 0.7, 0.8, 0.9 };
	}

	private static Vector4d Rgb(int r, int g, int b)
	{
		return new Vector4d((double)r / 255.0, (double)g / 255.0, (double)b / 255.0, 1.0);
	}
}
