using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class MetallicSpecularParameter : HiddenTextureParameter<MetallicSpecularGoo>
{
	public MetallicSpecularParameter()
		: base(new GH_InstanceDescription("Metallic Specular", "Metallic", "Official metallic specular settings.", "Mandelhopper", "03 Surface & Light"), new Guid("f7c6db39-35ae-4030-870c-76dd9f655d31"))
	{
	}
}
