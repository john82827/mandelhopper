using System;

namespace Mandelhopper.Core;

public sealed record PreviewQuality(int MaximumSteps = 512, double MaximumDistance = 100.0, double DetailLevel = 1.0, double DeFactor = 1.0, double Smoothness = 1.0, bool FastVolumetricFog = false, SurfaceNormalMethod NormalMethod = SurfaceNormalMethod.FormulaProfile, PolynomialDistanceMethod PolynomialDistanceMethod = PolynomialDistanceMethod.OrbitJacobian, int HitRefinementSteps = 30, bool Interactive = false, bool CaptureTransmissionDiagnostics = false, int SampleIndex = 0)
{
    public StereoEyeSample? StereoEye {get;init;}
    public ProjectionLensControls? Lens {get;init;}
    public PrimaryRaySample? MonteCarloRay {get;init;}
    public RayMarchPrecisionControls? Precision {get;init;}
    public bool OfficialPrimaryStepJitter {get;init;}
    public bool OfficialPixelOrigin {get;init;}
    // Settled (non-interactive) renders only: when >0 the GPU backend grows or
    // shrinks the rows per dispatch so each dispatch takes about this many
    // milliseconds (capped at 128 rows, at most doubling per step). Pixel
    // results do not depend on the batch size. 0 keeps the caller's fixed rows.
    public double AdaptiveDispatchMilliseconds {get;init;}
    /// <summary>Viewport-only combined sampling cap; a spectral pair is indivisible.</summary>
    public int PreviewSamplingBudget {get;init;}
	public void Validate()
	{
        StereoEye?.Validate();Lens?.Validate();
        MonteCarloRay?.Validate();
        Precision?.Validate();
        if(PreviewSamplingBudget<0||PreviewSamplingBudget>65536)throw new ArgumentException("Invalid preview sampling budget.");
		bool flag = !Enum.IsDefined(PolynomialDistanceMethod) || !Enum.IsDefined(NormalMethod);
		if (!flag)
		{
			int maximumSteps = MaximumSteps;
			bool flag2 = ((maximumSteps < 1 || maximumSteps > 100000) ? true : false);
			flag = flag2;
		}
		if (flag || HitRefinementSteps<0 || HitRefinementSteps>30 || !double.IsFinite(MaximumDistance) || MaximumDistance <= 0.0 || !double.IsFinite(DetailLevel) || DetailLevel <= 0.0 || !double.IsFinite(DeFactor) || DeFactor <= 0.0 || !double.IsFinite(Smoothness) || Smoothness <= 0.0)
		{
			throw new ArgumentException("Invalid rendering quality.");
		}
	}
}
