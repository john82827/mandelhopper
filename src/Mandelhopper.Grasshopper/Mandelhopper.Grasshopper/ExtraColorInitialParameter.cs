using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class ExtraColorInitialParameter : HiddenCameraParameter<ExtraColorInitialGoo>
{
	public ExtraColorInitialParameter()
		: base(new GH_InstanceDescription("Mandelhopper Extra Color Initial", "Initial", "Initial color sources.", "Mandelhopper", "03 Surface & Light"), new Guid("fcbf30b5-e41e-4a14-a793-144ced35df03"))
	{
	}
}
