namespace Mandelhopper.Core;

public sealed record RenderEffectsControls(ImageAdjustmentsControls? Image = null, GlowControls? Glow = null, HdrBlurControls? HdrBlur = null, ChromaticAberrationControls? ChromaticAberration = null)
{
	public ImageAdjustmentsControls EffectiveImage => Image ?? new ImageAdjustmentsControls();

	public GlowControls EffectiveGlow => Glow ?? new GlowControls();

	public HdrBlurControls EffectiveHdrBlur => HdrBlur ?? new HdrBlurControls();

	public ChromaticAberrationControls EffectiveChromaticAberration => ChromaticAberration ?? new ChromaticAberrationControls();

	public void Validate()
	{
		EffectiveImage.Validate();
		EffectiveGlow.Validate();
		EffectiveHdrBlur.Validate();
		EffectiveChromaticAberration.Validate();
	}
}
