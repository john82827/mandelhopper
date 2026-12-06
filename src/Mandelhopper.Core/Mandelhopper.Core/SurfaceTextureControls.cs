using System;
using System.Linq;

namespace Mandelhopper.Core;

public sealed record SurfaceTextureControls(bool ColorEnabled = false, double ColorIntensity = 1.0, string ColorPath = "", bool LuminosityEnabled = false, double LuminosityIntensity = 1.0, string LuminosityPath = "", MaterialTextureMapping Mapping = MaterialTextureMapping.Planar, Vector4d? Center = null, Vector4d? Scale = null, Vector4d? RotationDegrees = null, bool DiffusionEnabled = false, double DiffusionIntensity = 1.0, string DiffusionPath = "", bool RoughnessEnabled = false, double RoughnessIntensity = 1.0, string RoughnessPath = "", bool NormalMapEnabled = false, double NormalMapHeight = 1.0, bool NormalMapFromBumpmap = false, bool NormalMapInvertGreen = false, string NormalMapPath = "", bool ReflectanceEnabled = false, double ReflectanceIntensity = 1.0, string ReflectancePath = "", bool DisplacementEnabled = false, double DisplacementHeight = 0.1, string DisplacementPath = "")
{
	public Vector4d EffectiveCenter => Center ?? new Vector4d(0.0, 0.0, 0.0);

	public Vector4d EffectiveScale => Scale ?? new Vector4d(1.0, 1.0, 1.0);

	public Vector4d EffectiveRotationDegrees => RotationDegrees ?? new Vector4d(0.0, 0.0, 0.0);

	public void Validate()
	{
		if (!Enum.IsDefined(Mapping) || !EffectiveCenter.IsFinite || !EffectiveScale.IsFinite || !EffectiveRotationDegrees.IsFinite || EffectiveCenter.W != 0.0 || EffectiveScale.W != 0.0 || EffectiveRotationDegrees.W != 0.0 || new double[5] { ColorIntensity, LuminosityIntensity, DiffusionIntensity, RoughnessIntensity, ReflectanceIntensity }.Any((double x) => !double.IsFinite(x) || x < 0.0 || x > 10000000000.0) || !double.IsFinite(NormalMapHeight) || NormalMapHeight < 0.0001 || NormalMapHeight > 10000.0 || !double.IsFinite(DisplacementHeight) || DisplacementHeight < 1E-12 || DisplacementHeight > 10000.0 || EffectiveScale.X < 1E-20 || EffectiveScale.Y < 1E-20 || EffectiveScale.Z < 1E-20)
		{
			throw new ArgumentException("Invalid official material texture settings.");
		}
	}
}
