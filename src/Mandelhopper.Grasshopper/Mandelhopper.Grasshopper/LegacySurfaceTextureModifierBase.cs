using System;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public abstract class LegacySurfaceTextureModifierBase(string name, string nickname, string description, Guid guid) : MandelhopperComponent(name, nickname, description, "Mandelhopper", "03 Surface & Light")
{
	public override Guid ComponentGuid => guid;

	public override GH_Exposure Exposure => GH_Exposure.hidden;



	protected static SurfaceTextureControls Base(IGH_DataAccess da)
	{
		SurfaceTextureGoo destination = new SurfaceTextureGoo();
		da.GetData(0, ref destination);
		return destination.Value;
	}
}
