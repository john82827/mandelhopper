namespace Mandelhopper.Core;

public sealed record CloudsControls(CloudFieldControls? Field = null, CloudVolumeControls? Volume = null, CloudLightingControls? Lighting = null)
{
	public CloudFieldControls EffectiveField => Field ?? new CloudFieldControls();

	public CloudVolumeControls EffectiveVolume => Volume ?? new CloudVolumeControls();

	public CloudLightingControls EffectiveLighting => Lighting ?? new CloudLightingControls();

	public void Validate()
	{
		EffectiveField.Validate();
		EffectiveVolume.Validate();
		EffectiveLighting.Validate();
	}
}
