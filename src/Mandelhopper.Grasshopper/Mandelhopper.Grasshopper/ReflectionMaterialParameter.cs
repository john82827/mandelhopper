using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class ReflectionMaterialParameter : HiddenTextureParameter<ReflectionMaterialGoo>
{
	public ReflectionMaterialParameter()
		: base(new GH_InstanceDescription("Reflection Material", "Reflection", "Official reflection settings.", "Mandelhopper", "03 Surface & Light"), new Guid("0fddcfa8-0531-477b-b891-19c93ca2c4df"))
	{
	}
}
