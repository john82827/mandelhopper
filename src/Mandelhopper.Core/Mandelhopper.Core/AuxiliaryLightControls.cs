using System;
using System.Linq;

namespace Mandelhopper.Core;

public sealed record AuxiliaryLightControls(bool Enabled = true, AuxiliaryLightType Type = AuxiliaryLightType.Point, Vector4d? Position = null, bool RelativeToCamera = false, bool UseTargetPoint = true, Vector4d? Target = null, Vector4d? RotationDegrees = null, Vector4d? Color = null, double Intensity = 1.0, LightDecay Decay = LightDecay.InverseSquare, double ConeAngleDegrees = 30.0, double ConeSoftAngleDegrees = 5.0, double Size = 0.5, bool CastShadows = true, double SoftShadowConeDegrees = 1.0, bool Penetrating = true, bool RepeatTexture = false, double ProjectionHorizontalAngleDegrees = 60.0, double ProjectionVerticalAngleDegrees = 60.0, string TexturePath = "", int BeamSamples = 16)
{
    public double Visibility {get;init;}
    public bool Volumetric {get;init;}
    public double VolumetricVisibility {get;init;}=1;
    public double ContourSharpness {get;init;}=1;
    /// <summary>Upstream light number (light&lt;N&gt;_*) this light occupies; 0 = automatic (next free number from 2, the
    /// earlier behaviour). Only the official parameter table uses it; the Mandelhopper engine does not. Not written to JSON
    /// when 0, so earlier saved settings are unchanged.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int OfficialIndex {get;init;}
	public Vector4d EffectivePosition => Position ?? new Vector4d(3.0, -3.0, 3.0);

	public Vector4d EffectiveTarget => Target ?? new Vector4d(0.0, 0.0, 0.0);

	public Vector4d EffectiveRotationDegrees => RotationDegrees ?? new Vector4d(0.0, 0.0, 0.0);

	public Vector4d EffectiveColor => Color ?? new Vector4d(1.0, 1.0, 1.0, 1.0);

	public void Validate()
	{
        if(OfficialIndex<0||OfficialIndex>999)throw new ArgumentException("Official light number requires 0 (automatic) or 1..999.");
        if(!double.IsFinite(VolumetricVisibility)||VolumetricVisibility<0||VolumetricVisibility>1e15)throw new ArgumentException("Invalid volumetric light visibility.");
        if(!double.IsFinite(ContourSharpness)||ContourSharpness<0||ContourSharpness>1e10)throw new ArgumentException("Light contour sharpness requires a finite value0..1e10.");
        if(!double.IsFinite(Visibility)||Visibility<0||Visibility>1e10||Enabled&&Visibility>0&&Intensity>0&&Size<=0)throw new ArgumentException("Visible emission requires finite visibility0..1e10 and positive size for an active luminous source.");
		bool flag = !Enum.IsDefined(Type) || !Enum.IsDefined(Decay) || !EffectivePosition.IsFinite || !EffectiveTarget.IsFinite || !EffectiveRotationDegrees.IsFinite || !EffectiveColor.IsFinite || new double[7] { Intensity, ConeAngleDegrees, ConeSoftAngleDegrees, Size, SoftShadowConeDegrees, ProjectionHorizontalAngleDegrees, ProjectionVerticalAngleDegrees }.Any((double v) => !double.IsFinite(v) || v < 0.0 || v > 10000000000.0) || ConeAngleDegrees > 180.0 || ConeSoftAngleDegrees > 180.0 || ProjectionHorizontalAngleDegrees > 179.9 || ProjectionVerticalAngleDegrees > 179.9;
		if (!flag)
		{
			int beamSamples = BeamSamples;
			bool flag2 = ((beamSamples < 1 || beamSamples > 256) ? true : false);
			flag = flag2;
		}
		if (flag)
		{
			throw new ArgumentException("Invalid official auxiliary light settings.");
		}
	}

	public (Vector4d Position, Vector4d Target, Vector4d Direction, Vector4d Right, Vector4d Top) Resolve(RayCamera camera)
	{
		Validate();
		camera.Validate();
		Vector4d vector4d = Transform(EffectivePosition);
		Vector4d vector4d2 = Transform(EffectiveTarget);
		Vector4d vector4d3;
		Vector4d b;
		if (UseTargetPoint)
		{
			vector4d3 = vector4d - vector4d2;
			vector4d3 = ((vector4d3.Length > 1E-10) ? vector4d3.Unit : new Vector4d(1.0, 0.0, 0.0));
			b = (RelativeToCamera ? camera.Up : new Vector4d(0.0, 0.0, 1.0));
		}
		else
		{
			Vector4d vector4d4 = ((Type == AuxiliaryLightType.Directional) ? new Vector4d(EffectiveRotationDegrees.X, 0.0 - EffectiveRotationDegrees.Y, EffectiveRotationDegrees.Z) : new Vector4d(0.0 - EffectiveRotationDegrees.X, EffectiveRotationDegrees.Y, EffectiveRotationDegrees.Z)) * (Math.PI * 5.0 / 904.0); // light.cpp uses PI/180.8, including for .fract values.
			vector4d3 = RotateZ(RotateX(RotateY(new Vector4d(0.0, -1.0, 0.0), vector4d4.Y), vector4d4.X), vector4d4.Z).Unit;
			b = RotateZ(RotateX(RotateY(new Vector4d(0.0, 0.0, 1.0), vector4d4.Y), vector4d4.X), vector4d4.Z).Unit;
		}
		Vector4d vector4d5 = Vector4d.Cross(vector4d3, b);
		if (vector4d5.Length < 1E-10)
		{
			b = new Vector4d(0.0, 1.0, 0.0);
			vector4d5 = Vector4d.Cross(vector4d3, b);
		}
		vector4d5 = vector4d5.Unit;
		b = Vector4d.Cross(vector4d3, vector4d5).Unit;
		return (Position: vector4d, Target: vector4d2, Direction: vector4d3, Right: vector4d5, Top: b);
		Vector4d Transform(Vector4d p)
		{
			if (!RelativeToCamera)
			{
				return p;
			}
			return camera.Eye + camera.Right * p.X + camera.Up * p.Y + camera.Forward * p.Z;
		}
	}

	private static Vector4d RotateX(Vector4d v, double a)
	{
		return new Vector4d(v.X, v.Y * Math.Cos(a) - v.Z * Math.Sin(a), v.Y * Math.Sin(a) + v.Z * Math.Cos(a));
	}

	private static Vector4d RotateY(Vector4d v, double a)
	{
		return new Vector4d(v.X * Math.Cos(a) + v.Z * Math.Sin(a), v.Y, (0.0 - v.X) * Math.Sin(a) + v.Z * Math.Cos(a));
	}

	private static Vector4d RotateZ(Vector4d v, double a)
	{
		return new Vector4d(v.X * Math.Cos(a) - v.Y * Math.Sin(a), v.X * Math.Sin(a) + v.Y * Math.Cos(a), v.Z);
	}
}
