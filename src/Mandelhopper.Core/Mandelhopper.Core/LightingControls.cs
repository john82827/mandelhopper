using System;
using System.Linq;

namespace Mandelhopper.Core;

[method: System.Text.Json.Serialization.JsonConstructor]
public sealed record LightingControls(bool Enabled = true, Vector4d? RotationDegrees = null, bool RelativeToCamera = true, Vector4d? Color = null, double Intensity = 1.0, Vector4d? FillColor = null, double Visibility = 1.0, double Size = 0.5, double ContourSharpness = 1.0, bool CastShadows = true, bool Penetrating = true, double SoftShadowConeDegrees = 1.0, double ShadowDistance = 0.0, GlobalIlluminationControls? GlobalIllumination = null)
{
    // Preserve the original public constructor ABI for binary clients.
    public LightingControls(bool enabled,Vector4d? rotationDegrees,bool relativeToCamera,Vector4d? color,double intensity,Vector4d? fillColor,double visibility,double size,double contourSharpness,bool castShadows,bool penetrating,double softShadowConeDegrees,double shadowDistance):this(enabled,rotationDegrees,relativeToCamera,color,intensity,fillColor,visibility,size,contourSharpness,castShadows,penetrating,softShadowConeDegrees,shadowDistance,null){}

	public OrbitTrapLightControls? OrbitTrapLights {get;init;}
    public bool Volumetric {get;init;}
    public double VolumetricVisibility {get;init;}=1;
	public Vector4d EffectiveRotationDegrees => RotationDegrees ?? new Vector4d(-45.0, 45.0, 0.0);

	public Vector4d EffectiveColor => Color ?? new Vector4d(1.0, 1.0, 1.0, 1.0);

	public Vector4d EffectiveFillColor => FillColor ?? new Vector4d(0.0, 0.0, 0.0, 1.0);

	public void Validate()
	{
        if(!double.IsFinite(VolumetricVisibility)||VolumetricVisibility<0||VolumetricVisibility>1e15)throw new ArgumentException("Invalid volumetric light visibility.");
        OrbitTrapLights?.Validate();
        GlobalIllumination?.Validate();
		if (!double.IsFinite(ShadowDistance) || ShadowDistance < 0.0 || ShadowDistance > 10000000000.0) throw new ArgumentException("Invalid surface shadow distance.");
		if (!EffectiveRotationDegrees.IsFinite || EffectiveRotationDegrees.W != 0.0 || !EffectiveColor.IsFinite || !EffectiveFillColor.IsFinite || new double[5] { Intensity, Visibility, Size, ContourSharpness, SoftShadowConeDegrees }.Any((double v) => !double.IsFinite(v) || v < 0.0 || v > 10000000000.0))
		{
			throw new ArgumentException("Invalid official directional light settings.");
		}
	}

	public Vector4d ResolveDirection(RayCamera camera)
	{
		Validate();
		camera.Validate();
		Vector4d effectiveRotationDegrees = EffectiveRotationDegrees;
		Vector4d vector4d = new Vector4d(effectiveRotationDegrees.X, 0.0 - effectiveRotationDegrees.Y, effectiveRotationDegrees.Z) * (Math.PI * 5.0 / 904.0); // light.cpp uses PI/180.8, including for .fract values.
		if (RelativeToCamera)
		{
			Vector4d v = camera.Forward * -1.0;
			v = Rotate(v, camera.Forward, vector4d.Z);
			v = Rotate(v, camera.Right, vector4d.Y);
			return Rotate(v, camera.Up, vector4d.X).Unit;
		}
		Vector4d v2 = new Vector4d(0.0, -1.0, 0.0);
		v2 = Rotate(v2, new Vector4d(0.0, 1.0, 0.0), vector4d.Z);
		v2 = Rotate(v2, new Vector4d(1.0, 0.0, 0.0), vector4d.Y);
		return Rotate(v2, new Vector4d(0.0, 0.0, 1.0), vector4d.X).Unit;
	}

	private static Vector4d Rotate(Vector4d v, Vector4d axis, double angle)
	{
		Vector4d unit = axis.Unit;
		return v * Math.Cos(angle) + Vector4d.Cross(unit, v) * Math.Sin(angle) + unit * (Vector4d.Dot(unit, v) * (1.0 - Math.Cos(angle)));
	}
}
