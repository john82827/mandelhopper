using System;
using Grasshopper.Kernel;

namespace Mandelhopper.Grasshopper;

public sealed class TextureLayerParameter : HiddenTextureParameter<TextureLayerGoo>
{
	public TextureLayerParameter()
		: base(new GH_InstanceDescription("Texture Layer", "Texture Layer", "Independent material texture layer.", "Mandelhopper", "03 Surface & Light"), new Guid("781f047a-97e0-4a57-b019-c75330bb50c1"))
	{
	}
}
