using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class SurfaceMaterialParameter : HiddenTextureParameter<SurfaceMaterialGoo>
{
	public SurfaceMaterialParameter()
		: base(new GH_InstanceDescription("Surface Material", "Surface", "Official surface material settings.", "Mandelhopper", "03 Surface & Light"), new Guid("12621a1e-877f-4e78-9970-6bd7c772f1af"))
	{
	}
}
