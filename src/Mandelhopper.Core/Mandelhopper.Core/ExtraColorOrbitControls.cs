namespace Mandelhopper.Core;

public sealed record ExtraColorOrbitControls(bool OrbitTrap = true, double OrbitTrapWeight = 1.0, bool AuxiliaryColor = false, double AuxiliaryColorWeight = 1.0, double HybridAuxiliaryColorWeight = 0.0, bool Radius = false, double RadiusWeight = 1.0, bool RadiusSquared = false, bool RadiusDivide1e13 = false, bool RadiusDivDe = false, double RadiusDivDeWeight = 1.0, bool RadiusDivDeSquared = false, bool RadiusDivDeDivide1e13 = false)
{
	public void Validate()
	{
		double[] array = new double[5] { OrbitTrapWeight, AuxiliaryColorWeight, HybridAuxiliaryColorWeight, RadiusWeight, RadiusDivDeWeight };
		for (int i = 0; i < array.Length; i++)
		{
			ExtraColoringValidation.Number(array[i], "Extra coloring source weight");
		}
	}
}
