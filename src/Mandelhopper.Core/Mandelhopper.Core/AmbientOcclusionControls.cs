using System;
using System.IO;

namespace Mandelhopper.Core;

public sealed record AmbientOcclusionControls(bool Enabled = false, AmbientOcclusionMode Mode = AmbientOcclusionMode.ScreenSpace, double Intensity = 1.0, int Quality = 4, double FastTune = 1.0, Vector4d? Color = null, Vector4d? LightMapRotationDegrees = null, string LightMapPath = "", bool ScreenSpaceRandom = false)
{
	public Vector4d EffectiveColor => Color ?? new Vector4d(1.0, 1.0, 1.0, 1.0);

	// 0.3.77-beta.12：原版 ao_light_map_rotation 只有一個角度（Z）；X／Y 不使用
	public Vector4d EffectiveLightMapRotationDegrees => new Vector4d(0.0, 0.0, LightMapRotationDegrees?.Z ?? 0.0);

	public void Validate()
	{
		bool flag = !Enum.IsDefined(Mode) || !double.IsFinite(Intensity) || Intensity < 0.0 || Intensity > 1000000000000000.0;
		if (!flag)
		{
			int quality = Quality;
			bool flag2 = ((quality < 1 || quality > 10) ? true : false);
			flag = flag2;
		}
		if (flag || !double.IsFinite(FastTune) || FastTune < 1E-05 || FastTune > 100000.0 || !EffectiveColor.IsFinite || !EffectiveLightMapRotationDegrees.IsFinite || EffectiveLightMapRotationDegrees.W != 0.0 || Math.Abs(EffectiveLightMapRotationDegrees.X) > 180.0 || Math.Abs(EffectiveLightMapRotationDegrees.Y) > 180.0 || Math.Abs(EffectiveLightMapRotationDegrees.Z) > 180.0)
		{
			throw new ArgumentException("Invalid official ambient occlusion settings.");
		}
		if (LightMapPath.Length > 0 && !Path.IsPathFullyQualified(LightMapPath))
		{
			throw new ArgumentException("AO Light Map Path must be empty or an absolute image path.");
		}
	}
}
