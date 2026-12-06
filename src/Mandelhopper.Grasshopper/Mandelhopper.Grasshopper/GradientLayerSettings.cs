// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Grasshopper.Kernel;
using Mandelhopper.Core;
using Rhino.Geometry;

namespace Mandelhopper.Grasshopper;

public sealed class GradientLayerSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.secondary;
	internal static readonly (string, int)[] Types = new(string, int)[7]
	{
		("Surface", 0),
		("Luminosity", 3),
		("Roughness", 4),
		("Reflectance", 5),
		("Transparency", 6),
		("Specular", 1),
		("Diffuse", 2)
	};

	private static readonly (string, int)[] Modes = new(string, int)[5]
	{
		("Standard", 0),
		("Z Dot Point", 1),
		("Sphere", 2),
		("Cross", 3),
		("Line", 4)
	};

	public override Guid ComponentGuid => new Guid("85032213-933f-47b7-90d0-6b20f96ad8ec");

	public GradientLayerSettings()
		: base("Gradient Layer", "Gradient Layer", "One gradient channel with its own palette source and Extra Coloring.", "Mandelhopper", "03 Surface & Light")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddIntegerParameter("Type", "T", "Connect a Value List to choose the material target.", GH_ParamAccess.item, 0);
		p.AddBooleanParameter("Enabled", "E", "Enable this gradient layer.", GH_ParamAccess.item, @default: true);
		p.AddColourParameter("Colors", "C", "1–10001 colors. Empty uses the official target default.", GH_ParamAccess.list);
		p[2].Optional = true;
		p.AddNumberParameter("Positions", "P", "Matching unique ascending positions from 0 to 1.", GH_ParamAccess.list);
		p[3].Optional = true;
		p.AddIntegerParameter("Coloring Algorithm", "A", "Independent official fractal coloring algorithm.", GH_ParamAccess.item, 0);
		p.AddNumberParameter("Speed", "S", "Independent coloring speed.", GH_ParamAccess.item, 1.0);
		p.AddNumberParameter("Palette Offset", "O", "Independent palette offset, 0–256.", GH_ParamAccess.item, 0.0);
		p.AddBooleanParameter("Color 4D", "4D", "Include W in coloring measurements.", GH_ParamAccess.item, @default: false);
		p.AddNumberParameter("Sphere Radius", "SR", "Sphere algorithm radius.", GH_ParamAccess.item, 1.0);
		p.AddVectorParameter("Line Direction", "LD", "Line algorithm direction.", GH_ParamAccess.item, new Vector3d(1.0, 0.0, 0.0));
		p.AddParameter(new ExtraColoringParameter(), "Extra Coloring", "EC", "Optional independent Extra Coloring assembly.", GH_ParamAccess.item);
		p[10].Optional = true;
	
 p.AddBooleanParameter("Channel Enabled","CE","Optional independent official gradient-enable flag. Unconnected follows Enabled for legacy documents.",GH_ParamAccess.item);p[p.ParamCount-1].Optional=true;
 p.AddTextParameter(GradientTextName,"GT",GradientTextDescription,GH_ParamAccess.list);p[p.ParamCount-1].Optional=true;
}

	internal const string GradientTextName="Gradient Text";
	const string GradientTextDescription="Optional official .fract gradient text, one knot per line: position 0–10000 and RRGGBB hex (e.g. 4213 183522). Replaces Colors / Positions.";
	/// <summary>Fract → GH：色標超過這個數量時改用 Gradient Text Panel，不再逐一產生色票與 slider。</summary>
	internal const int GradientTextThreshold=16;

	/// <summary>原版 .fract 漸層文字（不含原版讀檔時補上的 1.0 收尾色標），每行一個色標「位置 色碼」。</summary>
	internal static string GradientText(MaterialGradientControls gradient)
	{
		var values=FractNative.Gradient(gradient).Split(' ',StringSplitOptions.RemoveEmptyEntries);
		return string.Join("\n",Enumerable.Range(0,values.Length/2).Select(i=>values[2*i]+" "+values[2*i+1]));
	}

	internal static int GradientKnots(MaterialGradientControls gradient)=>FractNative.Gradient(gradient).Split(' ',StringSplitOptions.RemoveEmptyEntries).Length/2;

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new GradientLayerParameter(), "Gradient Layer", "L", "Connect to the material input with the same target name.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		try
		{
			EnumValueListBinder.Populate(base.Params.Input[0], Types);
			EnumValueListBinder.Populate(base.Params.Input[4], Modes);
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, ex.Message);
		}
		int destination = 0;
		int destination2 = 0;
		bool destination3 = true;
		bool destination4 = false;
		double destination5 = 1.0;
		double destination6 = 0.0;
		double destination7 = 1.0;
		List<Color> list = new List<Color>();
		List<double> list2 = new List<double>();
		Vector3d destination8 = new Vector3d(1.0, 0.0, 0.0);
		ExtraColoringGoo destination9 = new ExtraColoringGoo();
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination3) || !da.GetData(4, ref destination2) || !da.GetData(5, ref destination5) || !da.GetData(6, ref destination6) || !da.GetData(7, ref destination4) || !da.GetData(8, ref destination7) || !da.GetData(9, ref destination8))
		{
			return;
		}
		da.GetDataList(2, list);
		da.GetDataList(3, list2);
		da.GetData(10, ref destination9);
		MaterialGradientChannel materialGradientChannel = (MaterialGradientChannel)destination;
		var text=new List<string>();int textIndex=Params.Input.FindIndex(p=>p.Name==GradientTextName);if(textIndex>=0)da.GetDataList(textIndex,text);
		string joined=string.Join(" ",text.Where(t=>t is not null));
		MaterialGradientControls gradient;
		if(!string.IsNullOrWhiteSpace(joined))
		{
			if(list.Count>0||list2.Count>0){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,"⟦Connect either Gradient Text or Colors/Positions, not both.‖Gradient Text 與 Colors／Positions 只能擇一接上。⟧");da.SetDataTree(0,new global::Grasshopper.Kernel.Data.GH_Structure<GradientLayerGoo>());return;}
			try{var parsed=FractNative.ParseGradient(joined,(MaterialGradientChannel)destination);gradient=new MaterialGradientControls((MaterialGradientChannel)destination,destination3,parsed.Colors.ToArray(),parsed.Positions.ToArray());}
			catch(Exception ex){AddRuntimeMessage(GH_RuntimeMessageLevel.Error,"⟦Gradient Text format error (each line: position 0–10000 and a 6-digit hex color)‖Gradient Text 格式錯誤（每行「位置 0–10000」與「6 位十六進位色碼」）⟧: "+ex.Message);da.SetDataTree(0,new global::Grasshopper.Kernel.Data.GH_Structure<GradientLayerGoo>());return;}
		}
		else gradient = ((list.Count == 0 && list2.Count == 0) ? new MaterialGradientControls(materialGradientChannel, destination3) : new MaterialGradientControls(materialGradientChannel, destination3, list.Select((Color c) => new Vector4d((double)(int)c.R / 255.0, (double)(int)c.G / 255.0, (double)(int)c.B / 255.0, 1.0)).ToArray(), list2.ToArray()));
		GradientLayerControls gradientLayerControls = new GradientLayerControls(materialGradientChannel, destination3, gradient, destination5, destination6, new FractalColoringSourceControls((FractalColoringAlgorithm)destination2, destination4, destination7, new Vector4d(destination8.X, destination8.Y, destination8.Z)), destination9.Value);
		try
		{
			bool channel=true;int channelIndex=Params.Input.FindIndex(p=>p.Name=="Channel Enabled");if(channelIndex>=0&&da.GetData(channelIndex,ref channel))gradientLayerControls=gradientLayerControls with{ChannelEnabled=channel};gradientLayerControls.Validate();
			base.Message = materialGradientChannel.ToString();
			da.SetData(0, new GradientLayerGoo(gradientLayerControls));
		}
		catch (Exception ex2)
		{
			da.SetDataTree(0,new global::Grasshopper.Kernel.Data.GH_Structure<GradientLayerGoo>());
            AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex2.Message);
		}
	}

 public override bool Read(global::GH_IO.Serialization.GH_IReader r){bool ok=base.Read(r);if(ok){if(!Params.Input.Any(p=>p.Name=="Channel Enabled")){Params.RegisterInputParam(new global::Grasshopper.Kernel.Parameters.Param_Boolean{Name="Channel Enabled",NickName="CE",Optional=true});Params.OnParametersChanged();}if(!Params.Input.Any(p=>p.Name==GradientTextName)){Params.RegisterInputParam(new global::Grasshopper.Kernel.Parameters.Param_String{Name=GradientTextName,NickName="GT",Description=GradientTextDescription,Access=GH_ParamAccess.list,Optional=true});Params.OnParametersChanged();}}return ok;}

 
}
