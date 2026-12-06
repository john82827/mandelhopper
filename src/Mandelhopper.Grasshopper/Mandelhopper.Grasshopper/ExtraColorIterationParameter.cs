using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class ExtraColorIterationParameter : HiddenCameraParameter<ExtraColorIterationGoo>
{
	public ExtraColorIterationParameter()
		: base(new GH_InstanceDescription("Mandelhopper Extra Color Iteration", "Iteration", "Iteration color controls.", "Mandelhopper", "03 Surface & Light"), new Guid("e9d0f607-c041-4658-b80f-d444fa7c4cad"))
	{
	}
}
