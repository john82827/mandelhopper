using System;
using System.Linq;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class MaterialSettings : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

 public override GH_Exposure Exposure=>GH_Exposure.primary;
	public override Guid ComponentGuid => new Guid("5c09a279-22b9-49bf-b7f2-337d996f8cf4");

	public MaterialSettings()
		: base("Material Settings", "Material", "Assemble material groups and named Texture, Perlin and Gradient layers for Preview or Capture.", "Mandelhopper", "03 Surface & Light")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		p.AddParameter(new SurfaceMaterialParameter(), "Surface", "S", "Optional Surface Material Settings.", GH_ParamAccess.item);
		p[0].Optional = true;
		p.AddParameter(new PlasticSpecularParameter(), "Plastic Specular", "P", "Optional Plastic Specular Settings.", GH_ParamAccess.item);
		p[1].Optional = true;
		p.AddParameter(new MetallicSpecularParameter(), "Metallic Specular", "M", "Optional Metallic Specular Settings.", GH_ParamAccess.item);
		p[2].Optional = true;
		p.AddParameter(new LuminosityMaterialParameter(), "Luminosity", "L", "Optional Luminosity Material Settings.", GH_ParamAccess.item);
		p[3].Optional = true;
		p.AddParameter(new RoughSurfaceParameter(), "Rough Surface", "R", "Optional Rough Surface Settings.", GH_ParamAccess.item);
		p[4].Optional = true;
		p.AddParameter(new ReflectionMaterialParameter(), "Reflection", "RF", "Optional Reflection Material Settings.", GH_ParamAccess.item);
		p[5].Optional = true;
		p.AddParameter(new TextureLayerParameter(), "Diffusion Texture", "DT", "Diffusion Texture Layer.", GH_ParamAccess.item);
		p[6].Optional = true;
		p.AddParameter(new TextureLayerParameter(), "Normal Map", "NM", "Normal Map Texture Layer.", GH_ParamAccess.item);
		p[7].Optional = true;
		p.AddParameter(new TextureLayerParameter(), "Displacement Texture", "DX", "Displacement Texture Layer.", GH_ParamAccess.item);
		p[8].Optional = true;
		p.AddParameter(new PerlinLayerParameter(), "Displacement Perlin", "DP", "Displacement Perlin Layer.", GH_ParamAccess.item);
		p[9].Optional = true;
		p.AddParameter(new GradientLayerParameter(), "Specular Gradient", "SG", "Specular Gradient Layer shared by enabled plastic and metallic specular.", GH_ParamAccess.item);
		p[10].Optional = true;
		p.AddParameter(new GradientLayerParameter(), "Diffuse Gradient", "DG", "Diffuse Gradient Layer.", GH_ParamAccess.item);
		p[11].Optional = true;
		p.AddParameter(new TransmissionMaterialParameter(), "Transmission", "T", "Optional transmission, refraction and interior absorption.", GH_ParamAccess.item);
		p[12].Optional = true;
        p.AddParameter(new SceneReflectionSettingParameter(),"Scene Reflection","SR","Independent reflection settings.",GH_ParamAccess.item);p[13].Optional=true;
        p.AddParameter(new SceneMaterialsSettingParameter(),"Scene Materials","SM","Independent object material table.",GH_ParamAccess.item);p[14].Optional=true;
        p.AddParameter(new IridescenceParameter(),"Iridescence","IR","Optional official thin-film specular/reflection settings.",GH_ParamAccess.item);p[15].Optional=true;
        p.AddParameter(new TextureFractalizationParameter(),"Texture Fractalization","TF","Optional cube-orbit texture coordinates and displacement reduction.",GH_ParamAccess.item);p[16].Optional=true;
	}

 public override bool Read(GH_IO.Serialization.GH_IReader reader){bool ok=base.Read(reader);if(ok&&Params.Input.Count==15){var p=new IridescenceParameter();p.Name="Iridescence";p.NickName="IR";p.Description="Optional official thin-film specular/reflection settings.";p.Access=GH_ParamAccess.item;p.Optional=true;Params.RegisterInputParam(p);Params.OnParametersChanged();}if(ok&&Params.Input.Count==16){var p=new TextureFractalizationParameter();p.Name="Texture Fractalization";p.NickName="TF";p.Description="Optional official cube-orbit texture mapping.";p.Access=GH_ParamAccess.item;p.Optional=true;Params.RegisterInputParam(p);Params.OnParametersChanged();}return ok;}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddParameter(new MaterialParameter(), "Material", "M", "Connect to Preview or Capture.", GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		SurfaceMaterialGoo destination = new SurfaceMaterialGoo();
		PlasticSpecularGoo destination2 = new PlasticSpecularGoo();
		MetallicSpecularGoo destination3 = new MetallicSpecularGoo();
		LuminosityMaterialGoo destination4 = new LuminosityMaterialGoo();
		RoughSurfaceGoo destination5 = new RoughSurfaceGoo();
		ReflectionMaterialGoo destination6 = new ReflectionMaterialGoo();
		TextureLayerGoo destination7 = null;
		TextureLayerGoo destination8 = null;
		TextureLayerGoo destination9 = null;
		PerlinLayerGoo destination10 = null;
		GradientLayerGoo destination11 = null;
		GradientLayerGoo destination12 = null;
		da.GetData(0, ref destination);
		da.GetData(1, ref destination2);
		da.GetData(2, ref destination3);
		da.GetData(3, ref destination4);
		da.GetData(4, ref destination5);
		da.GetData(5, ref destination6);
		da.GetData(6, ref destination7);
		da.GetData(7, ref destination8);
		da.GetData(8, ref destination9);
		da.GetData(9, ref destination10);
		da.GetData(10, ref destination11);
		da.GetData(11, ref destination12);
		TransmissionMaterialGoo transmission = null;
		da.GetData(12, ref transmission);
		try
		{
			SurfaceMaterialControls value = destination.Value;
			PlasticSpecularControls value2 = destination2.Value;
			MetallicSpecularControls value3 = destination3.Value;
			LuminosityMaterialControls value4 = destination4.Value;
			RoughSurfaceControls value5 = destination5.Value;
			ReflectionMaterialControls value6 = destination6.Value;
			value.Validate();
			value2.Validate();
			value3.Validate();
			value4.Validate();
			value5.Validate();
			value6.Validate();
			MaterialLayerValidation.Texture(destination7?.Value, TextureLayerType.Diffusion, "Diffusion Texture");
			MaterialLayerValidation.Texture(destination8?.Value, TextureLayerType.NormalMap, "Normal Map");
			MaterialLayerValidation.Texture(destination9?.Value, TextureLayerType.Displacement, "Displacement Texture");
			MaterialLayerValidation.Perlin(destination10?.Value, PerlinLayerType.Displacement, "Displacement Perlin");
			MaterialLayerValidation.Gradient(destination11?.Value, MaterialGradientChannel.Specular, "Specular Gradient");
			MaterialLayerValidation.Gradient(destination12?.Value, MaterialGradientChannel.Diffuse, "Diffuse Gradient");
			TextureLayerControls[] textureLayers = new TextureLayerControls[7]
			{
				value.ColorTexture,
				value4.LuminosityTexture,
				value5.RoughnessTexture,
				value6.ReflectanceTexture,
				destination7?.Value,
				destination8?.Value,
				destination9?.Value
			}.OfType<TextureLayerControls>().ToArray();
			PerlinLayerControls[] perlinLayers = new PerlinLayerControls[4]
			{
				value.SurfacePerlin,
				value4.LuminosityPerlin,
				value6.ReflectancePerlin,
				destination10?.Value
			}.OfType<PerlinLayerControls>().ToArray();
			GradientLayerControls[] gradientLayers = new GradientLayerControls[6]
			{
				value.SurfaceGradient,
				value4.LuminosityGradient,
				value5.RoughnessGradient,
				value6.ReflectanceGradient,
				destination11?.Value,
				destination12?.Value
			}.OfType<GradientLayerControls>().ToArray();
			MaterialControls materialControls = new MaterialControls(value.EffectiveColor, value.Shading, value2.Enabled, value2.Strength, value2.Width, value2.EffectiveColor, value3.Enabled, value3.Strength, value3.Width, value4.Strength, value4.EffectiveColor, value5.Enabled, value5.SurfaceRoughness, value5.MetallicRoughness, value6.Reflectance, value6.FresnelReflectance, value6.IndexOfRefraction, null, textureLayers, perlinLayers, gradientLayers, transmission?.Value);
			var sceneReflection=new SceneReflectionSettingGoo();var sceneMaterials=new SceneMaterialsSettingGoo();bool hasReflection=da.GetData(13,ref sceneReflection),hasMaterials=da.GetData(14,ref sceneMaterials);
            materialControls=CategorySettingAssembly.Apply(materialControls,hasReflection?sceneReflection.Value:null,hasMaterials?sceneMaterials.Value:null);
            var iridescence=new IridescenceGoo();if(Params.Input.Count>15&&da.GetData(15,ref iridescence))materialControls=materialControls with{Iridescence=iridescence.Value};var textureFractalization=new TextureFractalizationGoo();if(Params.Input.Count>16&&da.GetData(16,ref textureFractalization))materialControls=materialControls with{TextureFractalization=textureFractalization.Value};materialControls.Validate();
			da.SetData(0, new MaterialGoo(materialControls));
		}
		catch (Exception ex)
		{
			da.SetDataTree(0,new global::Grasshopper.Kernel.Data.GH_Structure<MaterialGoo>());AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex.Message);
		}
	}
}
