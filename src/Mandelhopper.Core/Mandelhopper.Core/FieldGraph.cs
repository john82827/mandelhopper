using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Mandelhopper.Core;

public sealed record FieldGraph(FieldNode Root, IReadOnlyList<PrimitiveFieldNode>? IterationFogMasks = null, bool PreserveLegacyIterationMetadata = false, MandelbulbFieldNode? LegacyMetadataSource = null)
{
	public const int MaximumNodes = 64;

	/// <summary>Upstream parameter patch of the components that built this Field (docs/OFFICIAL_PARAMETER_TABLE_PLAN.md,
	/// phase C). Not used by the Mandelhopper engine and not serialized.</summary>
	[System.Text.Json.Serialization.JsonIgnore] public FieldOfficialPatch? Official { get; init; }

	/// <summary>The patch when it was computed for the current root; null when absent or stale.</summary>
	[System.Text.Json.Serialization.JsonIgnore] public OfficialParameterPatch? OfficialPatch => Official is { } p && ReferenceEquals(p.Root, Root) ? p.Patch : null;

	/// <summary>This Field with <paramref name="patch"/> bound to its current root.</summary>
	public FieldGraph WithOfficialPatch(OfficialParameterPatch patch) => this with { Official = new FieldOfficialPatch(Root, patch) };

	/// <summary>工作開始時凍結用的 JSON 深拷貝；原版補丁不序列化，所以重新綁到拷貝的根（否則 Capture 會誤判成無法表達）。</summary>
	public FieldGraph Snapshot()
	{
		FieldGraph copy = System.Text.Json.JsonSerializer.Deserialize<FieldGraph>(System.Text.Json.JsonSerializer.Serialize(this))!;
		return OfficialPatch is { } patch ? copy.WithOfficialPatch(patch) : copy;
	}

	public void Validate()
	{
		if ((object)Root == null)
		{
			throw new ArgumentException("Field graph requires a root Field.");
		}
		Root.Validate();
        if(FieldDistanceModes.Active(this)&&(Root.PostOrder().Count(n=>n is OrbitProgramFieldNode)!=1||Root.PostOrder().Any(n=>n is MandelbulbFieldNode or OfficialFormulaFieldNode)))throw new ArgumentException("Distance Modes require one completed Steps orbit with optional primitives; multiple/legacy estimators remain guarded.");
        if(Root.PostOrder().OfType<OrbitProgramFieldNode>().Any(n=>n.Iteration.MaximumIterations>200000&&n.Program.Steps.FirstOrDefault() is Mandelhopper.Orbit.NineHybridHeaderStep{DistanceModes:{IterationThreshold:true}}))throw new ArgumentException("Iteration-threshold normal budget requires N <=200000.");
        if(Root.PostOrder().Any(n=>n is CameraDistanceFieldNode)&&Root is not CameraDistanceFieldNode&&Root is not FieldLimitNode{Input:CameraDistanceFieldNode})throw new ArgumentException("Camera distance must wrap the complete scene, inside any outer Field Limits.");
        if(Root.PostOrder().Any(n=>n is FieldLimitNode)&&Root is not FieldLimitNode)throw new ArgumentException("Field Limits must wrap the complete scene. Apply transforms/Boolean operations before its outermost bounds.");
		if (Root.PostOrder().Count + (IterationFogMasks?.Count ?? 0) > 64)
		{
			throw new ArgumentException($"A Field graph supports at most {64} nodes, including fog masks.");
		}
		if (IterationFogMasks == null)
		{
			return;
		}
		foreach (PrimitiveFieldNode iterationFogMask in IterationFogMasks)
		{
			iterationFogMask.Validate();
			if (!iterationFogMask.Primitive.IterationFogMask)
			{
				throw new ArgumentException("Auxiliary fog-mask primitives must enable Iteration Fog Mask.");
			}
		}
	}

	public MandelbulbFieldNode? RepresentativeFormula()
	{
		return Find(Root);
	}

	public bool HasFormula()
	{
		return Root.PostOrder().Any((FieldNode n) => (n is MandelbulbFieldNode || n is OfficialFormulaFieldNode || n is OrbitProgramFieldNode) ? true : false);
	}

	private static MandelbulbFieldNode? Find(FieldNode node)
	{
		if(node is CameraDistanceFieldNode view)return Find(view.Input);
		if(node is FieldLimitNode limits)return Find(limits.Input);
		if(node is FieldRepeatNode repeat)return Find(repeat.Input);
		if(node is FieldTransformNode transform)return Find(transform.Input);
		if(node is FieldThicknessNode thick)return Find(thick.Input);
		if (!(node is MandelbulbFieldNode result))
		{
			if (node is BooleanFieldNode booleanFieldNode)
			{
				return Find(booleanFieldNode.A) ?? Find(booleanFieldNode.B);
			}
			return null;
		}
		return result;
	}

	public FieldGraph LimitForPreview(int maximum, int treeIterations, int treePasses)=>LimitForPreview(maximum,treeIterations,treePasses,false);
	public FieldGraph LimitForPreview(int maximum, int treeIterations, int treePasses, bool preserveImageHybridIterations)
	{
		if (treeIterations < 1 || treePasses < 1) throw new ArgumentOutOfRangeException("treeIterations/treePasses");
		var limited = LimitIterations(maximum,preserveImageHybridIterations);
		FieldNode LimitTree(FieldNode node) => node switch
		{
			OrbitProgramFieldNode orbit when orbit.Program.Steps.Any(s => s is Mandelhopper.Orbit.SphereTreeStopStep && s.Window.Enabled) => orbit with
			{
				Iteration = orbit.Iteration with { MaximumIterations = Math.Min(orbit.Iteration.MaximumIterations, treeIterations) },
				Program = new Mandelhopper.Orbit.OrbitProgram(orbit.Program.Steps.Select(s => s is Mandelhopper.Orbit.RepeatBeginStep r ? r with { Count = Math.Min(r.Count, treePasses) } : s).ToArray())
			},
			BooleanFieldNode boolean => boolean with { A = LimitTree(boolean.A), B = LimitTree(boolean.B) },
			FieldThicknessNode thick => thick with { Input = LimitTree(thick.Input) },
			FieldTransformNode transform => transform with { Input = LimitTree(transform.Input) },
            FieldRepeatNode repeat=>repeat with{Input=LimitTree(repeat.Input)},
            FieldLimitNode limits => limits with { Input = LimitTree(limits.Input) },
            CameraDistanceFieldNode view => view with {Input=LimitTree(view.Input)},
			_ => node
		};
		return limited with { Root = LimitTree(limited.Root) };
	}

	public FieldGraph LimitIterations(int maximum)=>LimitIterations(maximum,false);
	public FieldGraph LimitIterations(int maximum, bool preserveImageHybridIterations)
	{
		if (maximum < 1)
		{
			throw new ArgumentOutOfRangeException("maximum");
		}
		return this with
		{
			Root = Limit(Root)
		};
		FieldNode Limit(FieldNode n)
		{
            if(n is CameraDistanceFieldNode view)return view with{Input=Limit(view.Input)};
            if(n is FieldLimitNode limits)return limits with{Input=Limit(limits.Input)};
			if(n is FieldRepeatNode repeat)return repeat with{Input=Limit(repeat.Input)};
			if(n is FieldTransformNode transform)return transform with{Input=Limit(transform.Input)};
			if(n is FieldThicknessNode thick)return thick with{Input=Limit(thick.Input)};
			if (n is MandelbulbFieldNode mandelbulbFieldNode)
			{
				return mandelbulbFieldNode with
				{
					Iteration = mandelbulbFieldNode.Iteration with
					{
						MaximumIterations = Math.Min(maximum, mandelbulbFieldNode.Iteration.MaximumIterations)
					}
				};
			}
			if (n is OfficialFormulaFieldNode officialFormulaFieldNode)
			{
				return officialFormulaFieldNode with
				{
					Iteration = officialFormulaFieldNode.Iteration with
					{
						MaximumIterations = Math.Min(maximum, officialFormulaFieldNode.Iteration.MaximumIterations)
					}
				};
			}
            if(n is OrbitProgramFieldNode imageOrbit && preserveImageHybridIterations && ImageHybridPreviewPolicy.Matches(imageOrbit.Program))return imageOrbit;
            if(n is OrbitProgramFieldNode orbit)return orbit with{Iteration=orbit.Iteration with{MaximumIterations=Math.Min(maximum,orbit.Iteration.MaximumIterations)}};
			if (n is PrimitiveFieldNode result)
			{
				return result;
			}
			if (!(n is BooleanFieldNode booleanFieldNode))
			{
				throw new ArgumentException("Unsupported Field node.");
			}
			return booleanFieldNode with
			{
				A = Limit(booleanFieldNode.A),
				B = Limit(booleanFieldNode.B)
			};
		}
	}

	[CompilerGenerated]
	private FieldGraph(FieldGraph original)
	{
		Root = original.Root;
		IterationFogMasks = original.IterationFogMasks;
		PreserveLegacyIterationMetadata = original.PreserveLegacyIterationMetadata;
		LegacyMetadataSource = original.LegacyMetadataSource;
	}
}
