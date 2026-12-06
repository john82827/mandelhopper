using System;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class AntiAliasingSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.tertiary;
	public override Guid ComponentGuid => new Guid("ea853351-2547-4c08-8912-f85900810f61");

	public AntiAliasingSettings()
		: base("Anti-Aliasing Settings", "Anti-Aliasing", "Official hierarchical OpenCL anti-aliasing. Depth 0–5 produces 5, 9, 45, 81, 405 or 729 samples. Connect to Camera Effects.", "Mandelhopper", "04 Scene & Settings")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddBooleanParameter("Enabled", "E", "Enable official OpenCL AA sampling.", GH_ParamAccess.item, @default: false);
		p.AddIntegerParameter("OpenCL Depth", "D", "0–5 maps to 5, 9, 45, 81, 405 or 729 samples; default 1.", GH_ParamAccess.item, 1);
		p.AddBooleanParameter("Adaptive", "A", "Use the official noise-threshold idea to retain the five-sample result in already stable pixels.", GH_ParamAccess.item, @default: true);
		p.AddIntegerParameter("Size","Size","Original antialiasing_size for authoring/export retention; OpenCL uses Depth for the sampling count.",GH_ParamAccess.item,2);p[3].Optional=true;
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new AntiAliasingParameter(), "Anti-Aliasing", "AA", "Connect to Camera Effects.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		bool destination = false;
		bool destination2 = true;
		int destination3 = 1;
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination3) || !da.GetData(2, ref destination2))
		{
			return;
		}
		int size=2;if(Params.Input.Count>3)da.GetData(3,ref size);
		AntiAliasingControls antiAliasingControls = new AntiAliasingControls(destination, size, destination3, destination2);
		try
		{
			antiAliasingControls.Validate();
			da.SetData(0, new AntiAliasingGoo(antiAliasingControls));
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}
	public override bool Read(GH_IO.Serialization.GH_IReader reader){bool ok=base.Read(reader);if(ok&&Params.Input.Count==3){var p=new global::Grasshopper.Kernel.Parameters.Param_Integer{Name="Size",NickName="Size",Optional=true};p.SetPersistentData(2);Params.RegisterInputParam(p);Params.OnParametersChanged();}return ok;}
}
