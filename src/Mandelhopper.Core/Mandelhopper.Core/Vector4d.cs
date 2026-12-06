using System;
using System.Text.Json.Serialization;

namespace Mandelhopper.Core;

public readonly record struct Vector4d(double X, double Y, double Z, double W = 0.0)
{
	[JsonIgnore]
	public double Length => Math.Sqrt(X * X + Y * Y + Z * Z + W * W);

	[JsonIgnore]
	public bool IsFinite
	{
		get
		{
			if (double.IsFinite(X) && double.IsFinite(Y) && double.IsFinite(Z))
			{
				return double.IsFinite(W);
			}
			return false;
		}
	}

	[JsonIgnore]
	public Vector4d Unit
	{
		get
		{
			if (!(Length > 0.0))
			{
				throw new ArgumentException("Zero direction.");
			}
			return this * (1.0 / Length);
		}
	}

	public override string ToString()
	{
		return FormattableString.Invariant($"({X:G}, {Y:G}, {Z:G}, {W:G})");
	}

	public static Vector4d operator +(Vector4d a, Vector4d b)
	{
		return new Vector4d(a.X + b.X, a.Y + b.Y, a.Z + b.Z, a.W + b.W);
	}

	public static Vector4d operator -(Vector4d a, Vector4d b)
	{
		return new Vector4d(a.X - b.X, a.Y - b.Y, a.Z - b.Z, a.W - b.W);
	}

	public static Vector4d operator *(Vector4d a, double s)
	{
		return new Vector4d(a.X * s, a.Y * s, a.Z * s, a.W * s);
	}

	public static double Dot(Vector4d a, Vector4d b)
	{
		return a.X * b.X + a.Y * b.Y + a.Z * b.Z;
	}

	public static Vector4d Cross(Vector4d a, Vector4d b)
	{
		return new Vector4d(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
	}
}
