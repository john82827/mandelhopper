using System;
using System.Runtime.CompilerServices;

namespace Mandelhopper.Core;

public sealed record AppearanceControls(Vector4d BaseColor, Vector4d BackgroundColor, Vector4d LightDirection, double Ambient = 0.2, double Diffuse = 0.8, double Specular = 0.35, double Shininess = 8.0, double FogDensity = 0.0, Vector4d? FogColor = null)
{
	public static AppearanceControls Default { get; } = new AppearanceControls(new Vector4d(0.7, 0.7, 0.7, 1.0), new Vector4d(0.0, 0.0, 0.0), new Vector4d(-0.5, 0.70710678, -0.5));

	public void Validate()
	{
		if (!BaseColor.IsFinite || !BackgroundColor.IsFinite || !(FogColor ?? BackgroundColor).IsFinite || !LightDirection.IsFinite || LightDirection.W != 0.0 || LightDirection.Length <= 1E-09 || Ambient < 0.0 || Diffuse < 0.0 || Specular < 0.0 || Shininess < 1.0 || Shininess > 256.0 || FogDensity < 0.0 || FogDensity > 1000.0 || !double.IsFinite(Ambient) || !double.IsFinite(Diffuse) || !double.IsFinite(Specular) || !double.IsFinite(Shininess) || !double.IsFinite(FogDensity))
		{
			throw new ArgumentException("Invalid appearance controls: shininess is 1–256 and fog density is 0–1000 per model unit.");
		}
	}

	[CompilerGenerated]
	private AppearanceControls(AppearanceControls original)
	{
		BaseColor = original.BaseColor;
		BackgroundColor = original.BackgroundColor;
		LightDirection = original.LightDirection;
		Ambient = original.Ambient;
		Diffuse = original.Diffuse;
		Specular = original.Specular;
		Shininess = original.Shininess;
		FogDensity = original.FogDensity;
		FogColor = original.FogColor;
	}
}
