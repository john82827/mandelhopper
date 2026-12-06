using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Mandelhopper.Core;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "$field")]
[JsonDerivedType(typeof(MandelbulbFieldNode), "mandelbulb")]
[JsonDerivedType(typeof(OfficialFormulaFieldNode), "official-formula")]
[JsonDerivedType(typeof(OrbitProgramFieldNode), "orbit-program")]
[JsonDerivedType(typeof(PrimitiveFieldNode), "primitive")]
[JsonDerivedType(typeof(BooleanFieldNode), "boolean")]
[JsonDerivedType(typeof(FieldThicknessNode), "field-thickness")]
[JsonDerivedType(typeof(FieldTransformNode), "field-transform")]
[JsonDerivedType(typeof(FieldRepeatNode), "field-repeat")]
[JsonDerivedType(typeof(FieldLimitNode), "field-limits")]
[JsonDerivedType(typeof(CameraDistanceFieldNode), "camera-distance")]
public abstract record FieldNode
{
	public abstract void Validate(int depth = 0);

	internal abstract void Flatten(List<FieldNode> nodes);

	public IReadOnlyList<FieldNode> PostOrder()
	{
		Validate();
		List<FieldNode> list = new List<FieldNode>();
		Flatten(list);
		return list;
	}
}
