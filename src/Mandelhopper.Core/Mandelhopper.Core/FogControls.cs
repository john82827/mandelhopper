using System;
using System.Runtime.CompilerServices;

namespace Mandelhopper.Core;

public sealed record FogControls(BasicFogControls Basic, DistanceFogControls Distance, IterationFogControls? Iteration = null, CloudsControls? Clouds = null, VolumetricScatteringControls? Scattering = null, double ShadowStepScale = 1.0, int ShadowMaxSteps = 0)
{
	/// <summary>Reuse volume illumination for this many march samples.1 retains official shared RNG; cached Fog GI uses an explicit independent-stream approximation.</summary>
	public int LightingSampleStride { get; init; } = 1;
    public double VolumetricStepFactor {get;init;}=1;
    public double CloudsLightsBoost {get;init;}=0;
	public static FogControls Default { get; } = new FogControls(new BasicFogControls(), new DistanceFogControls());

	public IterationFogControls EffectiveIteration => Iteration ?? new IterationFogControls();

	public CloudsControls EffectiveClouds => Clouds ?? new CloudsControls();

	public VolumetricScatteringControls EffectiveScattering => Scattering ?? new VolumetricScatteringControls();

	public void Validate()
	{
		if(!double.IsFinite(VolumetricStepFactor)||VolumetricStepFactor<1e-15||VolumetricStepFactor>1e15||!double.IsFinite(CloudsLightsBoost)||CloudsLightsBoost<0||CloudsLightsBoost>1e15)throw new ArgumentException("Invalid official volume step factor or cloud light boost.");
		Basic.Validate();
		Distance.Validate();
		EffectiveIteration.Validate();
		EffectiveClouds.Validate();
		EffectiveScattering.Validate();
		if (LightingSampleStride < 1 || LightingSampleStride > 64) throw new ArgumentException("Fog Lighting Sample Stride must be 1–64 (1 = full quality).");
		if (!double.IsFinite(ShadowStepScale) || ShadowStepScale < 0.05 || ShadowStepScale > 100.0 || ShadowMaxSteps < 0 || ShadowMaxSteps > 100000)
		{
			throw new ArgumentException("Fog shadow Step Scale must be 0.05–100; Max Steps must be 0 (render limit) or 1–100000.");
		}
	}

	[CompilerGenerated]
	private FogControls(FogControls original)
	{
		Basic = original.Basic;
		Distance = original.Distance;
		Iteration = original.Iteration;
		Clouds = original.Clouds;
		Scattering = original.Scattering;
		ShadowStepScale = original.ShadowStepScale;
		ShadowMaxSteps = original.ShadowMaxSteps;
		LightingSampleStride = original.LightingSampleStride;
        VolumetricStepFactor=original.VolumetricStepFactor;CloudsLightsBoost=original.CloudsLightsBoost;
	}
}

