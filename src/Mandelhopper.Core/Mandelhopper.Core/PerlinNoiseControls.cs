namespace Mandelhopper.Core;

public sealed record PerlinNoiseControls(PerlinNoiseFieldControls? Field = null, PerlinNoiseChannelControls? Color = null, PerlinNoiseChannelControls? Luminosity = null, PerlinNoiseChannelControls? Displacement = null, PerlinNoiseChannelControls? Reflectance = null)
{
	public PerlinNoiseFieldControls EffectiveField => Field ?? new PerlinNoiseFieldControls();

	public PerlinNoiseChannelControls EffectiveColor => Color ?? new PerlinNoiseChannelControls();

	public PerlinNoiseChannelControls EffectiveLuminosity => Luminosity ?? new PerlinNoiseChannelControls();

	public PerlinNoiseChannelControls EffectiveDisplacement => Displacement ?? new PerlinNoiseChannelControls();

	public PerlinNoiseChannelControls EffectiveReflectance => Reflectance ?? new PerlinNoiseChannelControls();

	public void Validate()
	{
		EffectiveField.Validate();
		EffectiveColor.Validate();
		EffectiveLuminosity.Validate();
		EffectiveDisplacement.Validate();
		EffectiveReflectance.Validate();
	}
}
