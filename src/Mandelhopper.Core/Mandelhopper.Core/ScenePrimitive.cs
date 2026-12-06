using System;

namespace Mandelhopper.Core;

public sealed record ScenePrimitive
{
	public bool Enabled { get; init; }

 public bool OfficialSurfaceColoring {get;init;}
 public WaterPrimitiveControls? Water {get;init;}

	public PrimitiveKind Kind { get; init; } = PrimitiveKind.Sphere;

	public CsgOperation Operation { get; init; } = CsgOperation.Union;

	public Vector4d Center { get; init; } = new Vector4d(0.0, 0.0, 0.0);

	public Vector4d RotationDegrees { get; init; } = new Vector4d(0.0, 0.0, 0.0);

	public Vector4d Repeat { get; init; } = new Vector4d(0.0, 0.0, 0.0);

	public Vector4d Dimensions { get; init; } = new Vector4d(1.0, 1.0, 1.0);

	public bool Empty { get; init; }

	public double WallThickness { get; init; }

	public double Rounding { get; init; }

	public bool LimitsEnabled { get; init; }

	public Vector4d LimitsMax { get; init; } = new Vector4d(0.7, 0.7, 0.7);

	public Vector4d LimitsMin { get; init; } = new Vector4d(-0.7, -0.7, -0.7);

	public bool SmoothDeCombineEnabled { get; init; }

	public double SmoothDeCombineDistance { get; init; } = 0.1;

	public int MaterialId { get; init; } = 1;

	public bool CylinderCaps { get; init; } = true;

	public bool IterationFogMask { get; init; }

	public double TorusTubeRadius { get; init; } = 0.2;

	public double TorusRadiusLPow { get; init; } = 1.0;

	public double TorusTubeRadiusLPow { get; init; } = 1.0;

	public double PrismAngleDegrees { get; init; } = 60.0;

	public double PrismTriangleHeight { get; init; } = 1.0;

	public void Validate()
	{
		if (!Enum.IsDefined(Kind) || !Enum.IsDefined(Operation))
		{
			throw new ArgumentException("Primitive kind and Boolean operator must use official values.");
		}
		Vector4d[] array = new Vector4d[6] { Center, RotationDegrees, Repeat, Dimensions, LimitsMax, LimitsMin };
		for (int i = 0; i < array.Length; i++)
		{
			Vector4d vector4d = array[i];
			if (!vector4d.IsFinite || vector4d.W != 0.0)
			{
				throw new ArgumentException("Primitive vectors must be finite XYZ values.");
			}
		}
		if (Repeat.X < 0.0 || Repeat.Y < 0.0 || Repeat.Z < 0.0)
		{
			throw new ArgumentException("Primitive repeat periods must be nonnegative.");
		}
		if(Kind==PrimitiveKind.Water)(Water??new()).Validate();
		PrimitiveKind kind = Kind;
		bool flag = ((kind == PrimitiveKind.Sphere || (uint)(kind - 6) <= 3u) ? true : false);
		if (flag && Dimensions.X <= 0.0)
		{
			throw new ArgumentException("Primitive radius must be positive.");
		}
		if (Kind == PrimitiveKind.Rectangle && (Dimensions.X <= 0.0 || Dimensions.Y <= 0.0))
		{
			throw new ArgumentException("Rectangle width and height must be positive.");
		}
		kind = Kind;
		flag = (((uint)(kind - 7) <= 1u || kind == PrimitiveKind.Prism) ? true : false);
		if (flag && Dimensions.Y <= 0.0)
		{
			throw new ArgumentException("Cylinder height must be positive.");
		}
		kind = Kind;
		flag = ((kind == PrimitiveKind.Box || kind == PrimitiveKind.Ellipsoid) ? true : false);
		if (flag && (Dimensions.X <= 0.0 || Dimensions.Y <= 0.0 || Dimensions.Z <= 0.0))
		{
			throw new ArgumentException("Box Size XYZ must be positive full extents.");
		}
		if (Kind == PrimitiveKind.Torus && (!double.IsFinite(TorusTubeRadius) || TorusTubeRadius <= 0.0 || !double.IsFinite(TorusRadiusLPow) || !double.IsFinite(TorusTubeRadiusLPow) || TorusRadiusLPow <= 0.0 || TorusTubeRadiusLPow <= 0.0))
		{
			throw new ArgumentException("Torus tube radius and L-powers must be finite and positive.");
		}
		if (Kind == PrimitiveKind.Prism && (!double.IsFinite(PrismAngleDegrees) || PrismAngleDegrees <= 0.0 || PrismAngleDegrees >= 180.0 || !double.IsFinite(PrismTriangleHeight) || PrismTriangleHeight <= 0.0))
		{
			throw new ArgumentException("Prism angle must be between 0 and 180 degrees; triangle height must be positive.");
		}
		if (!double.IsFinite(WallThickness) || WallThickness < 0.0 || !double.IsFinite(Rounding) || Rounding < 0.0 || !double.IsFinite(SmoothDeCombineDistance) || SmoothDeCombineDistance <= 0.0 || MaterialId < 0)
		{
			throw new ArgumentException("Primitive wall, rounding, smooth distance and material ID are invalid.");
		}
		if (LimitsEnabled && (LimitsMax.X <= LimitsMin.X || LimitsMax.Y <= LimitsMin.Y || LimitsMax.Z <= LimitsMin.Z))
		{
			throw new ArgumentException("Enabled primitive limits require Max greater than Min on every axis.");
		}
	}

	public double PrimitiveDistance(Vector4d worldPoint)
	{
		return Distance(worldPoint, signed: false);
	}

	public double SignedDistance(Vector4d worldPoint)
	{
		return Distance(worldPoint, signed: true);
	}

	private double Distance(Vector4d worldPoint, bool signed)
	{
		Validate();
		if (!worldPoint.IsFinite)
		{
			throw new ArgumentException("Point must be finite.");
		}
		Vector4d p = Rotate(new Vector4d(worldPoint.X - Center.X, worldPoint.Y - Center.Y, worldPoint.Z - Center.Z), RotationDegrees);
		PrimitiveKind kind = Kind;
		if (((uint)(kind - 3) <= 1u || (uint)(kind - 7) <= 4u) ? true : false)
		{
			p = RepeatMod(p, Repeat);
		}
		double num;
		if (Kind == PrimitiveKind.Plane)
		{
			num = (Empty ? Math.Abs(p.Z) : p.Z);
			num = (signed ? (num - WallThickness) : Math.Max(num - WallThickness, 0.0));
		}
        else if(Kind==PrimitiveKind.Water){var water=Water??new();num=p.Z+water.Offset(p);if(p.Z<water.Length*water.RelativeAmplitude*10)p=p with{X=p.X-water.AnimationSpeed*water.Frame*.1*.05*(water.ProgressionSpeed*3-3)};if(Empty)num=Math.Abs(num);num=signed?num-WallThickness:Math.Max(num-WallThickness,0);}
		else if (Kind == PrimitiveKind.Sphere)
		{
			num = p.Length - Dimensions.X;
			if (Empty)
			{
				num = Math.Abs(num);
			}
			num = (signed ? (num - WallThickness) : Math.Max(num - WallThickness, 0.0));
		}
		else if (Kind == PrimitiveKind.Box)
		{
			double num2 = Math.Max(Math.Abs(p.X) - Dimensions.X * 0.5, 0.0);
			double num3 = Math.Max(Math.Abs(p.Y) - Dimensions.Y * 0.5, 0.0);
			double num4 = Math.Max(Math.Abs(p.Z) - Dimensions.Z * 0.5, 0.0);
			if (Empty)
			{
				num = Math.Abs(Math.Max(Math.Max(Math.Abs(p.X) - Dimensions.X * 0.5, -10000000000.0), Math.Max(Math.Abs(p.Y) - Dimensions.Y * 0.5, Math.Abs(p.Z) - Dimensions.Z * 0.5)));
			}
			else
			{
				double val = Math.Abs(p.X) - Dimensions.X * 0.5;
				double val2 = Math.Abs(p.Y) - Dimensions.Y * 0.5;
				double val3 = Math.Abs(p.Z) - Dimensions.Z * 0.5;
				num = Math.Sqrt(num2 * num2 + num3 * num3 + num4 * num4) + (signed ? Math.Min(Math.Max(val, Math.Max(val2, val3)), 0.0) : 0.0) - Rounding;
			}
			num = (signed ? (num - WallThickness) : Math.Max(num - WallThickness, 0.0));
		}
		else if (Kind == PrimitiveKind.Rectangle)
		{
			double num5 = Math.Max(Math.Abs(p.X) - Dimensions.X * 0.5, 0.0);
			double num6 = Math.Max(Math.Abs(p.Y) - Dimensions.Y * 0.5, 0.0);
			num = Math.Sqrt(num5 * num5 + num6 * num6 + p.Z * p.Z);
		}
		else if (Kind == PrimitiveKind.Circle)
		{
			num = Math.Max(Math.Abs(p.Z), Math.Sqrt(p.X * p.X + p.Y * p.Y) - Dimensions.X);
		}
		else if (Kind == PrimitiveKind.Cone)
		{
			double y = Dimensions.Y;
			double x = Dimensions.X;
			double num7 = 1.0 / Math.Sqrt(1.0 + x * x / (y * y));
			double num8 = p.Z - y;
			num = Math.Sqrt(p.X * p.X + p.Y * p.Y) * num7 + num8 * x / y * num7;
			if (!CylinderCaps)
			{
				num = Math.Abs(num);
			}
			num = Math.Max(0.0 - num8 - y, num);
			if (Empty)
			{
				num = Math.Abs(num);
			}
			num = (signed ? (num - WallThickness) : Math.Max(num - WallThickness, 0.0));
			p = new Vector4d(p.X, p.Y, num8);
		}
		else if (Kind == PrimitiveKind.Torus)
		{
			num = LengthPow(LengthPow(p.X, p.Y, Math.Pow(2.0, TorusRadiusLPow)) - Dimensions.X, p.Z, Math.Pow(2.0, TorusTubeRadiusLPow)) - TorusTubeRadius;
			if (Empty)
			{
				num = Math.Abs(num);
			}
			num = (signed ? (num - WallThickness) : Math.Max(num - WallThickness, 0.0));
		}
		else if (Kind == PrimitiveKind.Prism)
		{
			double num9 = PrismAngleDegrees * Math.PI / 360.0;
			double num10 = PrismTriangleHeight * Math.Sin(num9);
			num = Math.Max(Math.Abs(p.Z) - Dimensions.Y * 0.5, Math.Max(Math.Abs(p.X) * Math.Cos(num9) + p.Y * Math.Sin(num9), 0.0 - p.Y + num10) - num10);
			if (Empty)
			{
				num = Math.Abs(num);
			}
			num = (signed ? (num - WallThickness) : Math.Max(num - WallThickness, 0.0));
		}
		else if (Kind == PrimitiveKind.Ellipsoid)
		{
			double num11 = Math.Sqrt(Math.Pow(p.X / Dimensions.X, 2.0) + Math.Pow(p.Y / Dimensions.Y, 2.0) + Math.Pow(p.Z / Dimensions.Z, 2.0));
			double num12 = Math.Sqrt(Math.Pow(p.X / (Dimensions.X * Dimensions.X), 2.0) + Math.Pow(p.Y / (Dimensions.Y * Dimensions.Y), 2.0) + Math.Pow(p.Z / (Dimensions.Z * Dimensions.Z), 2.0));
			num = num11 * (num11 - 1.0) / num12;
			if (Empty)
			{
				num = Math.Abs(num);
			}
			num = (signed ? (num - WallThickness) : Math.Max(num - WallThickness, 0.0));
		}
		else
		{
			double num13 = Math.Sqrt(p.X * p.X + p.Y * p.Y) - Dimensions.X;
			if (!CylinderCaps)
			{
				num13 = Math.Abs(num13);
			}
			num = Math.Max(Math.Abs(p.Z) - Dimensions.Y * 0.5, num13);
			if (Empty)
			{
				num = Math.Abs(num);
			}
			num = (signed ? (num - WallThickness) : Math.Max(num - WallThickness, 0.0));
		}
		bool flag = LimitsEnabled;
		if (flag)
		{
			bool flag2;
			switch (Kind)
			{
			case PrimitiveKind.Water:
			case PrimitiveKind.Sphere:
			case PrimitiveKind.Box:
			case PrimitiveKind.Cone:
			case PrimitiveKind.Cylinder:
			case PrimitiveKind.Torus:
			case PrimitiveKind.Ellipsoid:
				flag2 = true;
				break;
			default:
				flag2 = false;
				break;
			}
			flag = flag2;
		}
		if (flag)
		{
			double val4 = Math.Max(p.X - LimitsMax.X, LimitsMin.X - p.X);
			double val5 = Math.Max(p.Y - LimitsMax.Y, LimitsMin.Y - p.Y);
			double val6 = Math.Max(p.Z - LimitsMax.Z, LimitsMin.Z - p.Z);
			num = Math.Max(num, Math.Max(val4, Math.Max(val5, val6)));
		}
		return num;
	}

	private static double LengthPow(double x, double y, double power)
	{
		return Math.Pow(Math.Pow(x, power) + Math.Pow(y, power), 1.0 / power);
	}

	private static Vector4d RepeatMod(Vector4d p, Vector4d r)
	{
		if (r.X == 0.0 && r.Y == 0.0 && r.Z == 0.0)
		{
			return p;
		}
		return new Vector4d(Axis(p.X, r.X), Axis(p.Y, r.Y), Axis(p.Z, r.Z));
		static double Axis(double x, double period)
		{
			if (!(period > 0.0))
			{
				return x;
			}
			return ((x - period * 0.5) % period + period) % period - period * 0.5;
		}
	}

	private static Vector4d Rotate(Vector4d p, Vector4d degrees)
	{
		double num = degrees.X * Math.PI / 180.0;
		double num2 = degrees.Y * Math.PI / 180.0;
		double num3 = degrees.Z * Math.PI / 180.0;
		double num4 = Math.Cos(num);
		double num5 = Math.Sin(num);
		p = new Vector4d(p.X, p.Y * num4 - p.Z * num5, p.Y * num5 + p.Z * num4);
		num4 = Math.Cos(num2);
		num5 = Math.Sin(num2);
		p = new Vector4d(p.X * num4 + p.Z * num5, p.Y, (0.0 - p.X) * num5 + p.Z * num4);
		num4 = Math.Cos(num3);
		num5 = Math.Sin(num3);
		return new Vector4d(p.X * num4 - p.Y * num5, p.X * num5 + p.Y * num4, p.Z);
	}
}
