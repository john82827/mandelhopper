using System;
using System.IO;
using System.Linq;

namespace Mandelhopper.Core;

public sealed record BackgroundControls(bool ThreeColors = true, Vector4d? Color1 = null, Vector4d? Color2 = null, Vector4d? Color3 = null, double Brightness = 1.0, double Gamma = 1.0, double Alpha = 0.0, bool Textured = false, BackgroundMapping Mapping = BackgroundMapping.Equirectangular, Vector4d? RotationDegrees = null, double HorizontalScale = 1.0, double VerticalScale = 1.0, double OffsetX = 0.0, double OffsetY = 0.0, string TexturePath = "")
{
	public static BackgroundControls Default => new BackgroundControls();

	public Vector4d EffectiveColor1 => Color1 ?? new Vector4d(0.0, 0.5845120927748532, 1.0, 1.0);

	public Vector4d EffectiveColor2 => Color2 ?? new Vector4d(1.0, 1.0, 1.0, 1.0);

	public Vector4d EffectiveColor3 => Color3 ?? new Vector4d(0.0, 0.15259021896696423, 0.007629510948348211, 1.0);

	public Vector4d EffectiveRotationDegrees => RotationDegrees ?? new Vector4d(0.0, 0.0, 0.0);

	public void Validate()
	{
		if (!EffectiveColor1.IsFinite || !EffectiveColor2.IsFinite || !EffectiveColor3.IsFinite || !Enum.IsDefined(Mapping) || !EffectiveRotationDegrees.IsFinite || EffectiveRotationDegrees.W != 0.0 || new double[6] { Brightness, Gamma, HorizontalScale, VerticalScale, OffsetX, OffsetY }.Any((double v) => !double.IsFinite(v)) || Brightness < 0.0 || Brightness > 1000.0 || Gamma <= 0.0 || Gamma > 1000.0 || HorizontalScale < 0.001 || HorizontalScale > 1000.0 || VerticalScale < 0.001 || VerticalScale > 1000.0 || Math.Abs(OffsetX) > 1000.0 || Math.Abs(OffsetY) > 1000.0 || !double.IsFinite(Alpha) || Alpha < 0.0 || Alpha > 1.0)
		{
			throw new ArgumentException("Invalid official background settings.");
		}
		if (TexturePath.Length > 0 && !Path.IsPathFullyQualified(TexturePath))
		{
			throw new ArgumentException("Background Texture Path must be empty or an absolute image path.");
		}
	}
}
