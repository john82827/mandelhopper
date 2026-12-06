namespace Mandelhopper.Core;

public sealed record CameraEffectsControls(AntiAliasingControls? AntiAliasing = null, DepthOfFieldControls? DepthOfField = null, StereoControls? Stereo = null)
{
    public ProjectionLensControls? Lens {get;init;}
    public MonteCarloControls? MonteCarlo {get;init;}
    public bool LegacyVerticalFlip {get;init;}
    public bool OfficialPixelOrigin {get;init;}
	public AntiAliasingControls EffectiveAntiAliasing => AntiAliasing ?? new AntiAliasingControls();

	public DepthOfFieldControls EffectiveDepthOfField => DepthOfField ?? new DepthOfFieldControls();

	public StereoControls EffectiveStereo => Stereo ?? new StereoControls();

	public void Validate()
	{
        ProjectionLensControls.EnsureCompatibility(this);
        MonteCarlo?.Validate();MonteCarloControls.EnsureCompatibility(this);
		EffectiveAntiAliasing.Validate();
		EffectiveDepthOfField.Validate();
		EffectiveStereo.Validate();
	}
}
