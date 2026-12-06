using System;
using System.Drawing;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class PlasticSpecularSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.primary;
	public override Guid ComponentGuid => new Guid("9372e91e-e8a4-42fc-8e4a-1ccb65bb877a");

	public PlasticSpecularSettings()
		: base("Plastic Specular Settings", "Plastic Specular", "Official plastic specular settings. Connect to Material Settings.", "Mandelhopper", "03 Surface & Light")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddBooleanParameter("Enabled", "E", "Enable plastic specular.", GH_ParamAccess.item, @default: true);
		p.AddNumberParameter("Strength", "S", "Official specular strength, default 5.", GH_ParamAccess.item, 5.0);
		p.AddNumberParameter("Width", "W", "Official specular width, default 0.05.", GH_ParamAccess.item, 0.05);
		p.AddColourParameter("Color", "C", "Official specular color.", GH_ParamAccess.item, Color.White);
	
 
}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new PlasticSpecularParameter(), "Plastic Specular", "P", "Connect to Material Settings.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		bool destination = true;
		double destination2 = 5.0;
		double destination3 = 0.05;
		Color destination4 = Color.White;
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination2) || !da.GetData(2, ref destination3) || !da.GetData(3, ref destination4))
		{
			return;
		}
		PlasticSpecularControls plasticSpecularControls = new PlasticSpecularControls(destination, destination2, destination3, new Vector4d((double)(int)destination4.R / 255.0, (double)(int)destination4.G / 255.0, (double)(int)destination4.B / 255.0, 1.0));
		try
		{
			plasticSpecularControls.Validate();
			da.SetData(0, new PlasticSpecularGoo(plasticSpecularControls));
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}

 

 
}
