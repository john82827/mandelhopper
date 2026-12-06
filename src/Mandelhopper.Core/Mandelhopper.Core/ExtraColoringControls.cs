namespace Mandelhopper.Core;

public sealed record ExtraColoringControls(bool Enabled = false, ExtraColorInitialControls? Initial = null, ExtraColorOrbitControls? Orbit = null, ExtraColorXyzControls? Xyz = null, ExtraColorIterationControls? Iteration = null, ExtraColorCurveControls? Curves = null)
{
    public HybridColorWeights? HybridWeights {get;init;}
	public ExtraColorInitialControls EffectiveInitial => Initial ?? new ExtraColorInitialControls();

	public ExtraColorOrbitControls EffectiveOrbit => Orbit ?? new ExtraColorOrbitControls();

	public ExtraColorXyzControls EffectiveXyz => Xyz ?? new ExtraColorXyzControls();

	public ExtraColorIterationControls EffectiveIteration => Iteration ?? new ExtraColorIterationControls();

	public ExtraColorCurveControls EffectiveCurves => Curves ?? new ExtraColorCurveControls();

	public void Validate()
	{
        HybridWeights?.Validate();
		EffectiveInitial.Validate();
		EffectiveOrbit.Validate();
		EffectiveXyz.Validate();
		EffectiveIteration.Validate();
		EffectiveCurves.Validate();
	}
}
