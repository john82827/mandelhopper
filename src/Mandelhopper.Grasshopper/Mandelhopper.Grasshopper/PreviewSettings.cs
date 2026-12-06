using System;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class PreviewSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.quarternary;
	public override Guid ComponentGuid => new Guid("3a6c9a71-55ad-4c29-9ffc-cd84dff60c03");

	public PreviewSettings()
		: base("Preview Settings", "Preview Settings", "Dynamic resolution, frame-rate target and settling. During motion, volumetric fog uses an unlit approximation, Multiple Rays AO is deferred, and Orbit Jacobian can be deferred; settled rendering restores full quality.", "Mandelhopper", "04 Scene & Settings")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddNumberParameter("Dynamic Ratio", "R", "Fraction of full output width and height while moving.", GH_ParamAccess.item, 0.6);
		p.AddIntegerParameter("Target FPS", "FPS", "Scheduling target; actual presentation rate depends on rendering time.", GH_ParamAccess.item, 30);
		p.AddIntegerParameter("Settle Time", "MS", "Milliseconds without camera motion before full-quality rendering.", GH_ParamAccess.item, 350);
		p.AddIntegerParameter("Dynamic Steps", "S", "Dynamic march step limit, capped by shared Settings.", GH_ParamAccess.item, 160);
		p.AddIntegerParameter("Dynamic Iterations", "N", "Dynamic iteration limit, capped by Field iterations.", GH_ParamAccess.item, 96);
		p.AddIntegerParameter("Tile Rows", "T", "Rows per dynamic OpenCL dispatch; smaller batches improve cancellation granularity.", GH_ParamAccess.item, 2);
		p.AddIntegerParameter("Dynamic Beam Samples", "BS", "Maximum Beam samples while the viewport is moving. Settled frames use Beam Light Settings → Beam Samples.", GH_ParamAccess.item, 1);
		p.AddBooleanParameter("Dynamic Orbit Jacobian", "PJ", "Keep Orbit Jacobian during camera motion. False uses the faster Official Analytic distance estimate while moving, then restores the Field PM after settling.", GH_ParamAccess.item, false);
		p.AddBooleanParameter("Dynamic Fast Delta", "FD", "False (default): use the faster analytic DE while moving. True: use the four-offset Delta approximation. Settled Newton/Tails frames and Capture use the official six-sample Delta DE.", GH_ParamAccess.item, false);
		p.AddIntegerParameter("Newton Tile Rows", "NT", "Rows per OpenCL dispatch for Newton/Tails Delta during camera motion. Default 16 reduces launch overhead; lower values return control to Rhino more often.", GH_ParamAccess.item, 16);
		p.AddIntegerParameter("Dynamic Tree Iterations", "TN", "Maximum outer Sequence iterations for SphereTree during motion and the first lightweight frame. Settled/Capture keep the Field value.", GH_ParamAccess.item, 1);
		p.AddIntegerParameter("Dynamic Tree Passes", "TP", "Maximum inner Repeat passes for SphereTree during motion. Higher values retain finer branches but cost more. Settled/Capture keep the Field value.", GH_ParamAccess.item, 4);
		p.AddIntegerParameter("Jos Tile Rows", "JT", "Rows per dispatch for JosLeys-Kleinian Preview. Default 16 reduces launch overhead without changing orbit count or resolution; smaller values allow finer cancellation.", GH_ParamAccess.item, 16);
        p.AddBooleanParameter("Depth Composition", "DC", "True: first-hit world samples share Rhino object/GH depth, background behind geometry. False restores the original foreground image. Experimental; DOF/Stereo require off. Does not add native-object refraction or shadows.", GH_ParamAccess.item, false);
        p.AddIntegerParameter("Primary MC Maximum", "MC Max", "Viewport-only primary Monte Carlo ceiling. Default1 for checking scenes;0 retains the source maximum. Preserves GI, aperture, fog, materials and all Capture settings. A denoiser requiring three samples does not run below three.", GH_ParamAccess.item,1);
        p.AddParameter(MovingDisplayInput(), MovingDisplayName, "MD", MovingDisplayDescription, GH_ParamAccess.item);
	}

    // Depth Composition 開啟時，視角移動中的畫法（0.3.77-beta.32）；舊檔由 Read() 補上，未接 = 0（Point Cloud，舊行為）
    internal const string MovingDisplayName = "Moving Display";
    const string MovingDisplayDescription = "With Depth Composition on, how the viewport shows the fractal while the camera moves. 0 Point Cloud (default): reprojected depth samples, correct occlusion. 1 Image: latest low-resolution image as a background (Rhino/GH geometry stays in front); depth composition resumes after settling. Display only.";
    static readonly (string, int)[] MovingDisplayChoices = { ("Point Cloud", 0), ("Image", 1) };
    static global::Grasshopper.Kernel.Parameters.Param_Integer MovingDisplayInput() { var p = new global::Grasshopper.Kernel.Parameters.Param_Integer { Name = MovingDisplayName, NickName = "MD", Description = MovingDisplayDescription, Access = GH_ParamAccess.item, Optional = true }; p.SetPersistentData(0); return p; }
    public override bool Read(global::GH_IO.Serialization.GH_IReader reader) { bool ok = base.Read(reader); if (ok && !Params.Input.Exists(p => p.Name == MovingDisplayName)) { Params.RegisterInputParam(MovingDisplayInput()); Params.OnParametersChanged(); } return ok; }

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new PreviewControlsParameter(), "Settings", "P", "Connect to Preview Interaction input.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		double destination = 0.6;
		int destination2 = 30;
		int destination3 = 350;
		int destination4 = 160;
		int destination5 = 96;
		int destination6 = 2;
		int destination7 = 1;
		bool destination8 = false;
		bool destination9 = false;
		int destination10 = 16;
		int treeIterations = 1, treePasses = 4, josTileRows = 16; bool depthComposition=false; da.GetData(13,ref depthComposition);int maximumPrimarySamples=1;da.GetData(14,ref maximumPrimarySamples);
		int movingDisplay=0;int mdIndex=Params.Input.FindIndex(p=>p.Name==MovingDisplayName);if(mdIndex>=0){try{EnumValueListBinder.Populate(Params.Input[mdIndex],MovingDisplayChoices);}catch(Exception ex){AddRuntimeMessage(GH_RuntimeMessageLevel.Warning,ex.Message);}da.GetData(mdIndex,ref movingDisplay);}
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination2) || !da.GetData(2, ref destination3) || !da.GetData(3, ref destination4) || !da.GetData(4, ref destination5) || !da.GetData(5, ref destination6) || !da.GetData(6, ref destination7) || !da.GetData(7, ref destination8) || !da.GetData(8, ref destination9) || !da.GetData(9, ref destination10) || !da.GetData(10, ref treeIterations) || !da.GetData(11, ref treePasses) || !da.GetData(12, ref josTileRows))
		{
			return;
		}
		PreviewControls previewControls = new PreviewControls(destination, destination2, destination3, destination4, destination5, destination6, destination7, destination8, destination9, destination10, treeIterations, treePasses, josTileRows, depthComposition){MaximumPrimarySamples=maximumPrimarySamples,MovingDisplay=movingDisplay};
		try
		{
			previewControls.Validate();
			da.SetData(0, new PreviewControlsGoo(previewControls));
		}
		catch (ArgumentException ex)
		{
            da.SetDataTree(0,new global::Grasshopper.Kernel.Data.GH_Structure<PreviewControlsGoo>());
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}
}
