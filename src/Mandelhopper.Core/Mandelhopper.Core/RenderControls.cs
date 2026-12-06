using System;

namespace Mandelhopper.Core;

public sealed record RenderControls(int Steps = 512, double Distance = 0.0, double Detail = 1.0, double DeFactor = 1.0, double Smoothness = 1.0, SurfaceNormalMethod NormalMethod = SurfaceNormalMethod.FormulaProfile, PolynomialDistanceMethod PolynomialDistanceMethod = PolynomialDistanceMethod.OrbitJacobian, int OverrideMask = 127)
{
    public RayMarchPrecisionControls? Precision {get;init;}
    public bool OfficialPrimaryStepJitter {get;init;}
    public const int AllOverrides = 127;
    public RenderControls ApplyTo(RenderControls defaults) => defaults with
    {
        Steps = (OverrideMask & 1) != 0 ? Steps : defaults.Steps,
        Distance = (OverrideMask & 2) != 0 ? Distance : defaults.Distance,
        Detail = (OverrideMask & 4) != 0 ? Detail : defaults.Detail,
        DeFactor = (OverrideMask & 8) != 0 ? DeFactor : defaults.DeFactor,
        Smoothness = (OverrideMask & 16) != 0 ? Smoothness : defaults.Smoothness,
        NormalMethod = (OverrideMask & 32) != 0 ? NormalMethod : defaults.NormalMethod,
        PolynomialDistanceMethod = (OverrideMask & 64) != 0 ? PolynomialDistanceMethod : defaults.PolynomialDistanceMethod,
        Precision = Precision ?? defaults.Precision,
        OfficialPrimaryStepJitter = OfficialPrimaryStepJitter || defaults.OfficialPrimaryStepJitter,
        OverrideMask = AllOverrides
    };
	public PreviewQuality Resolve(double viewportDistance)
	{
		return new PreviewQuality(Steps, (Distance == 0.0) ? viewportDistance : Distance, Detail, DeFactor, Smoothness, FastVolumetricFog: false, NormalMethod, PolynomialDistanceMethod){Precision=Precision,OfficialPrimaryStepJitter=OfficialPrimaryStepJitter};
	}

    /// <summary>Free viewport navigation can extend a preset's camera-relative ray horizon.
    /// The stored preset is unchanged and its explicit distance remains a lower bound.</summary>
    public PreviewQuality ResolveViewportPreview(double viewportDistance, bool lockPresetDistance = false)
    {
        var quality = Resolve(viewportDistance);
        return lockPresetDistance ? quality : quality with
        {
            MaximumDistance = Math.Max(quality.MaximumDistance, viewportDistance)
        };
    }

	public void Validate()
	{
		if (!double.IsFinite(Distance) || Distance < 0.0)
		{
			throw new ArgumentException("Distance must be zero (viewport) or positive.");
		}
        if (OverrideMask < 0 || OverrideMask > AllOverrides) throw new ArgumentException("Invalid March override mask.");
        Precision?.Validate();
		Resolve(100.0).Validate();
	}
}
