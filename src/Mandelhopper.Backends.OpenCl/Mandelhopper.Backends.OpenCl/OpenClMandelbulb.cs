using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Mandelhopper.Core;

namespace Mandelhopper.Backends.OpenCl;

public sealed partial class OpenClMandelbulb : IDisposable
{
	private static class Native
	{
		private const string Dll = "OpenCL.dll";

		[DllImport("OpenCL.dll")]
		internal static extern int clGetPlatformIDs(uint count, [Out] nint[]? platforms, out uint size);

		[DllImport("OpenCL.dll")]
		internal static extern int clGetDeviceIDs(nint platform, ulong type, uint count, [Out] nint[]? devices, out uint size);

		[DllImport("OpenCL.dll")]
		internal static extern int clGetDeviceInfo(nint device, uint key, nuint size, [Out] byte[]? value, out nuint actual);

		[DllImport("OpenCL.dll")]
		internal static extern nint clCreateContext(nint props, uint count, nint[] devices, nint callback, nint user, out int error);

		[DllImport("OpenCL.dll")]
		internal static extern nint clCreateCommandQueue(nint context, nint device, ulong props, out int error);

		[DllImport("OpenCL.dll", CharSet = CharSet.Ansi)]
		internal static extern nint clCreateProgramWithSource(nint context, uint count, string[] strings, nuint[]? lengths, out int error);
		[DllImport("OpenCL.dll")]
		internal static extern nint clCreateProgramWithBinary(nint context, uint count, nint[] devices, nuint[] lengths, nint[] binaries, out int binaryStatus, out int error);
		[DllImport("OpenCL.dll")]
		internal static extern int clGetProgramInfo(nint program, uint key, nuint size, nint value, out nuint actual);

		[DllImport("OpenCL.dll", CharSet = CharSet.Ansi)]
		internal static extern int clBuildProgram(nint program, uint count, nint[] devices, string? options, nint callback, nint user);

		[DllImport("OpenCL.dll")]
		internal static extern int clGetProgramBuildInfo(nint program, nint device, uint key, nuint size, [Out] byte[]? bytes, out nuint actual);

		[DllImport("OpenCL.dll", CharSet = CharSet.Ansi)]
		internal static extern nint clCreateKernel(nint program, string name, out int error);

		[DllImport("OpenCL.dll")]
		internal static extern nint clCreateBuffer(nint context, ulong flags, nuint bytes, nint data, out int error);

		[DllImport("OpenCL.dll")]
		internal static extern int clSetKernelArg(nint kernel, uint index, nuint size, ref nint value);

		[DllImport("OpenCL.dll")]
		internal static extern int clEnqueueNDRangeKernel(nint queue, nint kernel, uint dimension, nuint[]? offset, nuint[] global, nuint[]? local, uint events, nint wait, nint result);

		[DllImport("OpenCL.dll")]
		internal static extern int clEnqueueReadBuffer(nint queue, nint buffer, uint blocking, nuint offset, nuint size, nint ptr, uint events, nint wait, nint result);

		[DllImport("OpenCL.dll")]
		internal static extern int clReleaseMemObject(nint memory);

		[DllImport("OpenCL.dll")]
        internal static extern int clGetKernelWorkGroupInfo(nint kernel,nint device,uint key,nuint size,[Out] byte[] bytes,out nuint actual);
		[DllImport("OpenCL.dll")]
		internal static extern int clReleaseKernel(nint kernel);

		[DllImport("OpenCL.dll")]
		internal static extern int clReleaseProgram(nint program);

		[DllImport("OpenCL.dll")]
		internal static extern int clReleaseCommandQueue(nint queue);

		[DllImport("OpenCL.dll")]
		internal static extern int clReleaseContext(nint context);
	}

    private void ValidateProgramFamily(FieldGraph field){
        if(AboxProgramsOnly&&!CanUseAboxContinuationProgram(field))throw new ArgumentException("Dedicated native Orbit GPU requires a supported exact operation layout and distance profile.");
        if(AboxProgramsOnly&&AboxProgramLayout<2&&GetAboxProgramLayout(field)>=2)throw new ArgumentException("Legacy ABox GPU accepts only Mod11/13 layouts.");
        if(AboxProgramsOnly&&AboxProgramLayout>=0&&GetAboxProgramLayout(field)!=AboxProgramLayout)throw new ArgumentException("ABox layout differs from the compiled program.");
        if(Kleinian4DProgramsOnly&&!CanUseKleinian4DProgram(field))throw new ArgumentException("4D-specialized GPU requires an exact zero-rotation single 4D Orbit Field.");
        if(BoxProgramsOnly&&!CanUseBoxProgram(field))throw new ArgumentException("Box-specialized GPU requires a supported single box Orbit Field.");
    }
    public bool BoxProgramsOnly { get; }
    public bool Kleinian4DProgramsOnly { get; }
    public static bool CanUseKleinian4DProgram(FieldGraph field){
        if(field.Root is not OrbitProgramFieldNode n || n.Distance!=Mandelhopper.Orbit.DistanceProfile.Custom)return false;
        var packed=Mandelhopper.Orbit.InstructionPacking.Pack(n.Program);
        if(!packed.Where((v,j)=>j%32==0).SequenceEqual(new float[]{168,170,3,45,88,166}))return false;
        return new[]{4,5,6,8,9,10}.All(j=>packed[128+j]==0);
    }
    public static bool CanUseBoxProgram(FieldGraph field) => field.Root is OrbitProgramFieldNode n && IsBoxProgram(n.Program);
    private static bool IsBoxProgram(Mandelhopper.Orbit.OrbitProgram program){
        var ops=Mandelhopper.Orbit.InstructionPacking.Pack(program).Where((v,j)=>j%32==0).ToArray();
        return ops.Any(v=>v>=79&&v<=97||v>=138&&v<=144) && ops.All(v=>v==0||v==1||v==5||v==8||v==6||v==10||v==14||v==19||v==25||v==7||v==63||v==67||v>=79&&v<=97||v>=138&&v<=144);
    }
	private static readonly string FieldAndRenderSource = ReadEmbeddedShader("FieldAndRenderSource");

	private nint context;

	private nint queue;

	private nint program;

	private nint kernel;

	private nint renderKernel;

	private nint dummyTextureBuffer;
	public bool ProgramCacheHit { get; private set; }
	public string ProgramBinaryFormat { get; private set; } = "source";
	public string ProgramBuildLog { get; private set; } = "";

	public string ProgramCacheDescription => !ProgramCacheHit ? "source build" : ProgramBinaryFormat == "PTX" ? "PTX cache / NVIDIA JIT" : "device binary cache";
	public string DriverJitCachePath => Device.Vendor.Contains("NVIDIA",StringComparison.OrdinalIgnoreCase) ? Environment.GetEnvironmentVariable("CUDA_CACHE_PATH") ?? "driver default" : "not applicable";
	public double ProgramBuildMilliseconds { get; private set; }
	public double ProgramWaitMilliseconds { get; private set; }

	private nint backgroundTextureBuffer;

	private nint environmentTextureBuffer;

	private nint colorTextureBuffer;

	private nint luminosityTextureBuffer;

	private nint diffusionTextureBuffer;

	private nint roughnessTextureBuffer;

	private nint normalMapTextureBuffer;

	private nint reflectanceTextureBuffer;

	private nint displacementTextureBuffer;

	private nint auxiliaryTextureBuffer;

	private string backgroundTextureKey = "";

	private string environmentTextureKey = "";

	private string colorTextureKey = "";

	private string luminosityTextureKey = "";

	private string diffusionTextureKey = "";

	private string roughnessTextureKey = "";

	private string normalMapTextureKey = "";

	private string reflectanceTextureKey = "";

	private string displacementTextureKey = "";

	private string auxiliaryTextureKey = "";

	private const string Prefix = "#define REAL float\r\n#define REAL4 float4\r\ntypedef struct { float power; float alphaAngleOffset; float betaAngleOffset; } sBulb;\r\ntypedef struct { sBulb bulb; } sFractalCl;\r\ntypedef struct {\r\n    int i;\r\n    float4 c;\r\n    float4 const_c;\r\n    float4 old_z;\r\n    float pos_neg;\r\n    float r;\r\n    float DE;\r\n    float DE0;\r\n    float dist;\r\n    float pseudoKleinianDE;\r\n    float actualScale;\r\n    float actualScaleA;\r\n    float color;\r\n    float colorHybrid;\r\n    float temp1000;\r\n} sExtendedAuxCl;\r\n";

	private const string Suffix = "\r\n__kernel void probe(__global const float *input, __constant sFractalCl *params, __global float *output) {\r\n    size_t k = get_global_id(0) * 5;\r\n    float4 z = (float4)(input[k], input[k+1], input[k+2], input[k+3]);\r\n    sExtendedAuxCl aux; aux.r = length(z); aux.DE = input[k+4];\r\n    z = MandelbulbIteration(z, params, &aux);\r\n    output[k] = z.x; output[k+1] = z.y; output[k+2] = z.z; output[k+3] = z.w; output[k+4] = aux.DE;\r\n}";

	private const string PolynomialPrefix = "#define Q_UNUSED(x) (void)(x)\r\n#define M_PI_180_F (M_PI_F/180.0f)\r\ntypedef struct {float3 r0,r1,r2;} MhPolynomialMatrix;\r\nfloat4 Matrix33MulFloat4(MhPolynomialMatrix m,float4 z){return (float4)(dot(m.r0,z.xyz),dot(m.r1,z.xyz),dot(m.r2,z.xyz),z.w);}\r\ntypedef struct {\r\n    float4 constantMultiplier122,constantMultiplier1220,additionConstant000,additionConstant0000,offset1111,rotation44a,rotation44b;\r\n    float scaleA1,scale2,offsetA0,offsetB0;\r\n    int rotationEnabled,functionEnabledRFalse,startIterationsR,stopIterationsR,functionEnabledFalse;\r\n    int functionEnabledxFalse,functionEnabledyFalse,functionEnabledzFalse,functionEnabledwFalse;\r\n    int functionEnabledAxFalse,functionEnabledAyFalse,functionEnabledAzFalse,functionEnabledAwFalse;\r\n    MhPolynomialMatrix rotationMatrix;\r\n} MhPolynomialTransform;\r\ntypedef struct {float scale1,offset0;} MhPolynomialDE;\r\ntypedef struct {MhPolynomialTransform transformCommon;MhPolynomialDE analyticDE;} MhPolynomialFractalCl;";

	private static readonly string PolynomialDispatch = ReadEmbeddedShader("PolynomialDispatch");

	private static readonly string RenderSource = ReadEmbeddedShader("RenderSource");

	public GpuDevice Device { get; }

	public FieldSample[] EvaluateField(IReadOnlyList<Vector4d> points, MandelbulbField field)
	{
        ValidateProgramFamily(FieldGraphAdapter.FromLegacy(field));
		if (points.Count == 0)
		{
			return Array.Empty<FieldSample>();
		}
		field.Validate();
		float[] input = points.SelectMany((Vector4d p) => new float[4]
		{
			(float)p.X,
			(float)p.Y,
			(float)p.Z,
			(float)p.W
		}).ToArray();
		return DecodeSamples(Execute("field_probe", input, Pack(field).Concat(PackDeviceFieldGraph(field,15)).ToArray(), points.Count, checked(points.Count * 9)), points.Count);
	}

	public FieldSample[] EvaluateFieldGraph(IReadOnlyList<Vector4d> points, FieldGraph field)
	{
        var officialIds=OfficialIds(field);if(officialIds.Length>0&&!OfficialMatches(officialIds,HasExtendedExitPolicy(field)))return GetOfficialEngine(officialIds,extendedExit:HasExtendedExitPolicy(field)).EvaluateFieldGraph(points,field);
        if(!nineHybridProgram&&NineHybridScene.Contains(field))return GetNineEngine(field:field).EvaluateFieldGraph(points,field);
        if(!spatialControlsProgram&&WantsSpatialControls(field))return GetSpatialControlsEngine().EvaluateFieldGraph(points,field);
        if(!linearDeOffsetProgram&&WantsLinearDeOffset(field))return GetLinearDeOffsetEngine().EvaluateFieldGraph(points,field);
        if(!deltaPrecisionProgram&&WantsDeltaPrecision(field))return GetDeltaPrecisionEngine().EvaluateFieldGraph(points,field);
        if(!fieldLimitsProgram&&field.Root is FieldLimitNode)return GetFieldLimitsEngine().EvaluateFieldGraph(points,field);
        ValidateProgramFamily(field);
		if (points.Count == 0)
		{
			return Array.Empty<FieldSample>();
		}
		field.Validate();
		float[] input = points.SelectMany((Vector4d p) => new float[4]
		{
			(float)p.X,
			(float)p.Y,
			(float)p.Z,
			(float)p.W
		}).ToArray();
		return DecodeSamples(Execute("field_probe", input, Pack(field).Concat(PackDeviceFieldGraph(field,15)).ToArray(), points.Count, checked(points.Count * 9)), points.Count);
	}

	public Vector4d[] EvaluateFieldNormals(IReadOnlyList<Vector4d> points, FieldGraph field, double delta, int samples = 0)
	{
        var officialIds=OfficialIds(field);if(officialIds.Length>0&&!OfficialMatches(officialIds,HasExtendedExitPolicy(field)))return GetOfficialEngine(officialIds,extendedExit:HasExtendedExitPolicy(field)).EvaluateFieldNormals(points,field,delta,samples);
        if(!nineHybridProgram&&NineHybridScene.Contains(field))return GetNineEngine(field:field).EvaluateFieldNormals(points,field,delta,samples);
        if(!spatialControlsProgram&&WantsSpatialControls(field))return GetSpatialControlsEngine().EvaluateFieldNormals(points,field,delta,samples);
        if(!linearDeOffsetProgram&&WantsLinearDeOffset(field))return GetLinearDeOffsetEngine().EvaluateFieldNormals(points,field,delta,samples);
        if(!deltaPrecisionProgram&&WantsDeltaPrecision(field))return GetDeltaPrecisionEngine().EvaluateFieldNormals(points,field,delta,samples);
        if(!fieldLimitsProgram&&field.Root is FieldLimitNode)return GetFieldLimitsEngine().EvaluateFieldNormals(points,field,delta,samples);
        ValidateProgramFamily(field);
		if (!double.IsFinite(delta) || delta <= 0.0 || (samples != 0 && (samples < 3 || samples > 11 || samples % 2 == 0)))
		{
			throw new ArgumentException("Invalid normal probe.");
		}
		if (points.Count == 0)
		{
			return Array.Empty<Vector4d>();
		}
		field.Validate();
		float[] sourceArray = points.SelectMany((Vector4d p) => new float[4]
		{
			(float)p.X,
			(float)p.Y,
			(float)p.Z,
			0f
		}).ToArray();
		float[] config = Pack(field).Concat(PackDeviceFieldGraph(field,15)).Concat(new float[2]
		{
			(float)delta,
			samples
		}).ToArray();
		Vector4d[] array = new Vector4d[points.Count];
		for (int num = 0; num < points.Count; num += 64)
		{
			int num2 = Math.Min(64, points.Count - num);
			float[] array2 = new float[num2 * 4];
			Array.Copy(sourceArray, num * 4, array2, 0, array2.Length);
			float[] array3 = Execute("field_normal_probe", array2, config, num2, checked(num2 * 3));
			for (int num3 = 0; num3 < num2; num3++)
			{
				array[num + num3] = new Vector4d(array3[num3 * 3], array3[num3 * 3 + 1], array3[num3 * 3 + 2]);
			}
		}
		return array;
	}

	private static FieldSample[] DecodeSamples(float[] output, int count)
	{
		return (from i in Enumerable.Range(0, count)
			select new FieldSample(new Vector4d(output[9 * i], output[9 * i + 1], output[9 * i + 2], output[9 * i + 3]), output[9 * i + 4], output[9 * i + 5], output[9 * i + 6], (int)output[9 * i + 7], output[9 * i + 8] != 0f)).ToArray();
	}

	public bool[] EvaluateIterationFogMask(IReadOnlyList<Vector4d> points, FieldGraph field)
	{
        var officialIds=OfficialIds(field);if(officialIds.Length>0&&!OfficialMatches(officialIds,HasExtendedExitPolicy(field)))return GetOfficialEngine(officialIds,extendedExit:HasExtendedExitPolicy(field)).EvaluateIterationFogMask(points,field);
        if(!nineHybridProgram&&NineHybridScene.Contains(field))return GetNineEngine(field:field).EvaluateIterationFogMask(points,field);
        ValidateProgramFamily(field);
		if (points.Count == 0)
		{
			return Array.Empty<bool>();
		}
		field.Validate();
		float[] input = points.SelectMany((Vector4d p) => new float[4]
		{
			(float)p.X,
			(float)p.Y,
			(float)p.Z,
			(float)p.W
		}).ToArray();
		return (from value in Execute("mask_probe", input, PackDeviceFieldGraph(field), points.Count, points.Count)
			select value != 0f).ToArray();
	}

	internal static float[] PackScene(SceneComposition? scene)
	{
		if ((object)scene == null)
		{
			return new float[1];
		}
		scene.Validate();
		List<float> list = new List<float>(1 + scene.Primitives.Count * 30) { scene.PrimitiveOnly ? (-(scene.Primitives.Count + 1)) : scene.Primitives.Count };
		foreach (ScenePrimitive primitive in scene.Primitives)
		{
			list.AddRange(new _003C_003Ez__ReadOnlyArray<float>(new float[30]
			{
				(float)primitive.Kind,
				(float)primitive.Operation,
				primitive.Enabled ? 1 : 0,
				(float)primitive.Center.X,
				(float)primitive.Center.Y,
				(float)primitive.Center.Z,
				(float)primitive.RotationDegrees.X,
				(float)primitive.RotationDegrees.Y,
				(float)primitive.RotationDegrees.Z,
				(float)primitive.Repeat.X,
				(float)primitive.Repeat.Y,
				(float)primitive.Repeat.Z,
				(float)primitive.Dimensions.X,
				(float)primitive.Dimensions.Y,
				(float)primitive.Dimensions.Z,
				primitive.Empty ? 1 : 0,
				(float)primitive.WallThickness,
				(float)primitive.Rounding,
				primitive.LimitsEnabled ? 1 : 0,
				(float)primitive.LimitsMax.X,
				(float)primitive.LimitsMax.Y,
				(float)primitive.LimitsMax.Z,
				(float)primitive.LimitsMin.X,
				(float)primitive.LimitsMin.Y,
				(float)primitive.LimitsMin.Z,
				primitive.SmoothDeCombineEnabled ? 1 : 0,
				(float)primitive.SmoothDeCombineDistance,
				primitive.MaterialId,
				primitive.CylinderCaps ? 1 : 0,
				primitive.IterationFogMask ? 1 : 0
			}));
		}
		return list.ToArray();
	}

	internal static float[] PackFieldGraph(MandelbulbField field)
	{
		return PackFieldGraph(FieldGraphAdapter.FromLegacy(field));
	}

	internal static float[] PackFieldGraph(FieldGraph field)
		=> PackFieldGraph(field,false);

    private (int Start,int End)[] officialPayloadRanges=Array.Empty<(int,int)>();
    private float[] PackDeviceFieldGraph(FieldGraph field,int prefixWords=0,MaterialControls? sceneMaterialRoot=null,TextureFractalizationControls? textureFractalization=null,InteriorMediumControls? interiorMedium=null,bool objectDisplacement=false){var packed=PackFieldGraph(field,Device.Vendor.Contains("NVIDIA",StringComparison.OrdinalIgnoreCase),prefixWords);if(textureFractalization is not null)packed=TextureFractalizationPacking.Wrap(packed,textureFractalization);if(sceneMaterialRoot is not null||interiorMedium?.Active==true){var sceneTable=sceneMaterialRoot?.SceneMaterials??new SceneMaterialControls(1,[]);packed=ObjectDisplacementPacking.WrapContext(packed,sceneTable,objectDisplacement||SceneMaterialControls.UsesObjectDisplacement(sceneMaterialRoot),SceneMaterialControls.UsesSignedSmoothDisplacement(field,sceneMaterialRoot));if(interiorMedium?.Active==true){int root=1+((int)Math.Abs(packed[0])-1)*96;packed[root+42]=1;packed[root+43]=(float)interiorMedium.Transparency;packed[root+44]=(float)interiorMedium.EffectiveColor.X;packed[root+45]=(float)interiorMedium.EffectiveColor.Y;packed[root+46]=(float)interiorMedium.EffectiveColor.Z;packed[root+47]=interiorMedium.MaximumSamples;packed[root+48]=interiorMedium.InsideColoring?1:0;packed[root+49]=interiorMedium.SubsurfaceScattering?1:0;}}var ranges=new List<(int,int)>();int count=(int)Math.Abs(packed[0]);for(int node=0;node<count;node++){int k=1+node*96;if(packed[k]!=5)continue;int offset=(int)packed[k+1],steps=(int)packed[k+2];for(int n=0;n<steps;n++){int p=offset+n*32;if(packed[p]==257){int start=prefixWords+offset+(int)packed[p+5];ranges.Add((start,start+6384/4));}}}officialPayloadRanges=ranges.ToArray();return packed;}
    // Native formula structures carry integer/boolean bit patterns in FLOAT32
    // transport words. Each material block repeats the same graph bytes; only
    // these declared raw ABI ranges may bypass numeric finiteness validation.
    internal static (int Start,int End)[] RepeatOfficialPayloadRanges((int Start,int End)[] ranges,int stride,int blockCount)
    {
        if(stride<1||blockCount<1||ranges.Any(r=>r.Start<0||r.End<=r.Start||r.End>stride))throw new ArgumentException("Invalid native payload block ranges.");
        var result=new List<(int Start,int End)>();
        for(int block=0;block<blockCount;block++)foreach(var range in ranges)result.Add((checked(range.Start+block*stride),checked(range.End+block*stride)));
        return result.ToArray();
    }
    private bool FiniteConfiguration(float[] values){for(int i=0;i<values.Length;i++){if(float.IsFinite(values[i]))continue;if(officialFormulaIds is null||!officialPayloadRanges.Any(r=>r.Start>=0&&r.End<=values.Length&&i>=r.Start&&i<r.End))return false;}return true;}
    private float[] PackDeviceFieldGraph(MandelbulbField field,int prefixWords=0)=>PackDeviceFieldGraph(FieldGraphAdapter.FromLegacy(field),prefixWords);
	internal static float[] PackFieldGraph(FieldGraph field,bool allowDetailFast,int prefixWords=0)
	{
		field.Validate();
		var repeatFrames=new Dictionary<FieldNode,float[]>(ReferenceEqualityComparer.Instance);var transformFrames=new Dictionary<FieldNode,(FieldAffine Inverse,double Scale)>(ReferenceEqualityComparer.Instance);
        if(field.Root.PostOrder().OfType<FieldRepeatNode>().Any())field=ExpandRepeats(field,out repeatFrames);else field=ExpandTransforms(field,out transformFrames);
		List<FieldNode> list = (field.IterationFogMasks ?? Array.Empty<PrimitiveFieldNode>()).Cast<FieldNode>().Concat(field.Root.PostOrder()).ToList();
		if (list.Count > 64)
		{
			throw new ArgumentException("OpenCL Field graphs support at most 64 nodes.");
		}
		Dictionary<FieldNode, int> dictionary = new Dictionary<FieldNode, int>(ReferenceEqualityComparer.Instance);
		for (int i = 0; i < list.Count; i++)
		{
			dictionary[list[i]] = i;
		}
		bool flag = field.PreserveLegacyIterationMetadata || field.HasFormula();
        bool detailFast=allowDetailFast&&field.Root.PostOrder().OfType<FieldThicknessNode>().Any(t=>t.Thickness>0&&t.OptimizeBasicLeaves);
		List<float> list2 = new List<float>(1 + list.Count * 96) { flag ? (-list.Count) : list.Count };
		var payload=new List<float>();
        foreach (FieldNode item in list)
		{
			FieldNode packedItem=detailFast&&item is OrbitProgramFieldNode leaf ? ExactDetailLeaf(leaf)??item : item;
			float[] array = new float[96];
            if(repeatFrames.TryGetValue(item,out var coordinates)){array[95]=-(1+list.Count*96+payload.Count);payload.AddRange(coordinates);}
            if(transformFrames.TryGetValue(item,out var frame)){array[95]=1+list.Count*96+payload.Count;payload.AddRange(frame.Inverse.Values.Select(v=>(float)v));payload.Add((float)frame.Scale);}
            if(item is FieldRepeatNode pattern){array[0]=10;array[1]=dictionary[pattern.Input];array[2]=(float)pattern.Periods.X;array[3]=(float)pattern.Periods.Y;array[4]=(float)pattern.Periods.Z;list2.AddRange(array);continue;}
            if(item is FieldTransformNode transform){array[0]=7;array[1]=dictionary[transform.Input];array[2]=(float)transform.Transform.DistanceScale;list2.AddRange(array);continue;}
            if(item is CameraDistanceFieldNode view){array[0]=9;array[1]=dictionary[view.Input];array[2]=(float)view.Eye.X;array[3]=(float)view.Eye.Y;array[4]=(float)view.Eye.Z;array[5]=(float)view.MinimumDistance;list2.AddRange(array);continue;}
            if(item is FieldLimitNode limits){array[0]=8;array[1]=dictionary[limits.Input];array[2]=(float)limits.Minimum.X;array[3]=(float)limits.Minimum.Y;array[4]=(float)limits.Minimum.Z;array[5]=(float)limits.Maximum.X;array[6]=(float)limits.Maximum.Y;array[7]=(float)limits.Maximum.Z;list2.AddRange(array);continue;}
            if(item is FieldThicknessNode thick){array[0]=6;array[1]=dictionary[thick.Input];array[2]=(float)thick.Thickness;array[3]=thick.OptimizeBasicLeaves&&DetailSignedBound(thick.Input)?1:0;list2.AddRange(array);continue;}
            if(packedItem is OrbitProgramFieldNode orbit){if(orbit.Program.Steps.Any(t=>t is Mandelhopper.Orbit.OfficialKernelStep))while((prefixWords+1+list.Count*96+payload.Count)%4!=0)payload.Add(0);array[0]=5;array[1]=1+list.Count*96+payload.Count;array[2]=orbit.Program.Steps.Count;array[3]=(int)orbit.Distance;array[4]=(int)orbit.Color;array[7]=orbit.SceneMaterialId;
                // Family tags require an exact operation layout; the Abs Power2 tag also requires exact parameters.
                var instructions=Mandelhopper.Orbit.InstructionPacking.Pack(orbit.Program);
                bool boxOnly=IsBoxProgram(orbit.Program);
                int[][] boxLayouts=[[79,81,82,80,88,0,87,10],[79,81,82,88,87,10],[83,84,19,80,10],[85,81,82,80,0,86,87,14],[85,81,25,82,80,79,88,0,86,87,14]];
                int layout=Array.FindIndex(boxLayouts,ops=>instructions.Where((v,j)=>j%32==0).Select(v=>(int)v).SequenceEqual(ops));
                bool josSequence=orbit.Distance==Mandelhopper.Orbit.DistanceProfile.JosKleinian
                    && (instructions.Where((v,j)=>j%32==0).SequenceEqual(new float[]{40,150,56,22,17,0,42})
                        || instructions.Where((v,j)=>j%32==0).SequenceEqual(new float[]{40,41,56,22,17,0,42}))
                    && Enumerable.Range(0,7).All(j=>instructions[j*32+1]==1 && instructions[j*32+2]==0 && instructions[j*32+3]>=int.MaxValue)
                    && instructions[4*32+8]==0;
                bool FullLayout(int[] ops) => orbit.Distance==Mandelhopper.Orbit.DistanceProfile.Custom
                    && instructions.Where((v,j)=>j%32==0).Select(v=>(int)v).SequenceEqual(ops)
                    && Enumerable.Range(0,ops.Length).All(j=>instructions[j*32+1]==1 && instructions[j*32+2]==0 && instructions[j*32+3]>=int.MaxValue);
                bool planeSequence=FullLayout([157,158,5,22,17,0,159]) && instructions[4*32+8]==0;
                bool cylinderSequence=FullLayout([44,45,0,160]);
                int[] mengerOps=[1,5,152,49,0,153,154,5,14,155,50,156];
                bool mengerSequence=orbit.Distance==Mandelhopper.Orbit.DistanceProfile.Custom
                    && instructions.Where((v,j)=>j%32==0).Select(v=>(int)v).SequenceEqual(mengerOps)
                    && Enumerable.Range(0,12).All(j=>j==4&&instructions[j*32+1]==0 || instructions[j*32+1]==1&&instructions[j*32+2]==0&&instructions[j*32+3]>=int.MaxValue)
                    && instructions[2*32+4]==0&&instructions[5*32+4]==0&&instructions[6*32+4]==0&&instructions[3*32+5]==1;
                int[][] variantLayouts=[[3,43,4,5,19,10],[3,1,161,4,5,19,10],[162,45,25,0],[100,3,45,0],[44,45,5,25,0]];
                int variantLayout=Array.FindIndex(variantLayouts,ops=>instructions.Where((v,j)=>j%32==0).Select(v=>(int)v).SequenceEqual(ops)
                    && Enumerable.Range(0,ops.Length).All(j=>instructions[j*32+1]==0 || instructions[j*32+2]==0&&instructions[j*32+3]>=int.MaxValue));
                if(variantLayout>=0&&orbit.Distance!=(variantLayout<2?Mandelhopper.Orbit.DistanceProfile.Linear:Mandelhopper.Orbit.DistanceProfile.PseudoKleinian))variantLayout=-1;
                int aboxLayout=AboxContinuationLayout(orbit.Program);
                if(!AboxDistanceMatches(aboxLayout,orbit.Distance))aboxLayout=-1;
                array[5]=aboxLayout>=0?29+aboxLayout:variantLayout>=0?24+variantLayout:mengerSequence?23:planeSequence?21:cylinderSequence?22:josSequence?20:instructions.SequenceEqual(Mandelhopper.Orbit.InstructionPacking.Pack(Mandelhopper.Orbit.Recipes.MandelbulbAbsPower2().Program))?1:layout>=0?10+layout:boxOnly?2:0;
             var it=orbit.Iteration;array[9]=it.MaximumIterations;array[10]=(float)it.Bailout;array[11]=0;array[12]=it.Julia?1:0;array[13]=(float)it.JuliaConstant.X;array[14]=(float)it.JuliaConstant.Y;array[15]=(float)it.JuliaConstant.Z;array[16]=(float)it.ConstantMultiplier.X;array[17]=(float)it.ConstantMultiplier.Y;array[18]=(float)it.ConstantMultiplier.Z;array[20]=(float)it.InitialW;array[85]=(float)it.JuliaConstant.W;array[86]=(float)it.ConstantMultiplier.W;array[36]=(float)orbit.RadiusColorFactor;array[87]=orbit.OfficialOutputFunction;array[89]=(float)(orbit.DeltaRelativeStep??0);array[90]=(float)orbit.LinearDeOffset;if(orbit.SeedRepeat is{} repeat){array[91]=(float)repeat.X;array[92]=(float)repeat.Y;array[93]=(float)repeat.Z;}
             int nativeSlot=-1;var nativeDescriptors=Mandelhopper.Orbit.NineHybridCode.IsNine(orbit.Program)?orbit.Program.Steps.Skip(1).Take(9).Cast<Mandelhopper.Orbit.NineHybridDescriptorStep>().ToArray():null;
             for(int stepIndex=0;stepIndex<orbit.Program.Steps.Count;stepIndex++){var step=orbit.Program.Steps[stepIndex];if(step is Mandelhopper.Orbit.NineHybridBeginStep begin)nativeSlot=begin.Slot;else if(step is Mandelhopper.Orbit.NineHybridEndStep)nativeSlot=-1;else if(step is Mandelhopper.Orbit.OfficialKernelStep&&step.Window.Enabled&&(nativeDescriptors is null||nativeSlot>=0&&nativeDescriptors[nativeSlot].Enabled)){array[88]=instructions[stepIndex*32+5];break;}}
             payload.AddRange(Mandelhopper.Orbit.InstructionPacking.Pack(orbit.Program));list2.AddRange(array);continue;}

			if (!(packedItem is MandelbulbFieldNode mandelbulbFieldNode))
			{
				if (!(packedItem is OfficialFormulaFieldNode officialFormulaFieldNode))
				{
					if (!(item is PrimitiveFieldNode primitiveFieldNode))
					{
						if (!(item is BooleanFieldNode booleanFieldNode))
						{
							throw new ArgumentException("Unsupported Field node " + item.GetType().Name + ".");
						}
						array[0] = 3f;
						array[1] = (float)booleanFieldNode.Operation;
						array[2] = dictionary[booleanFieldNode.A];
						array[3] = dictionary[booleanFieldNode.B];
						array[4] = (booleanFieldNode.Smooth ? 1 : 0);
						array[5] = (float)booleanFieldNode.SmoothDistance;
                        if(booleanFieldNode.OfficialEvaluation){var cutter=booleanFieldNode.Operation==CsgOperation.ReverseSubtraction?booleanFieldNode.A:booleanFieldNode.B;array[6]=1+(cutter.PostOrder().Count(n=>n is PrimitiveFieldNode)==1&&!cutter.PostOrder().Any(n=>n is BooleanFieldNode or OrbitProgramFieldNode or MandelbulbFieldNode or OfficialFormulaFieldNode)?2:0);}
					}
					else
					{
						array[0] = 2f;array[1]=primitiveFieldNode.Primitive.OfficialSurfaceColoring?1:0;array[2]=primitiveFieldNode.Primitive.MaterialId==1?0:primitiveFieldNode.Primitive.MaterialId;
						PackPrimitive(array, 6, primitiveFieldNode.Primitive);
						array[36] = (primitiveFieldNode.InvertIterationFogMask ? 1 : 0);
					}
				}
				else
				{
					array[0] = 4f;
					array[1] = (float)officialFormulaFieldNode.Formula.Kind;
					array[6] = (float)officialFormulaFieldNode.Formula.Scale;
					array[7] = (float)officialFormulaFieldNode.Formula.MinimumRadius;
					array[8] = (float)officialFormulaFieldNode.Formula.FixedRadius;
					array[9] = officialFormulaFieldNode.Iteration.MaximumIterations;
					array[10] = (float)officialFormulaFieldNode.Iteration.Bailout;
					array[11] = (officialFormulaFieldNode.Iteration.AddConstant ? 1 : 0);
					array[12] = (officialFormulaFieldNode.Iteration.Julia ? 1 : 0);
					array[13] = (float)officialFormulaFieldNode.Iteration.JuliaConstant.X;
					array[14] = (float)officialFormulaFieldNode.Iteration.JuliaConstant.Y;
					array[15] = (float)officialFormulaFieldNode.Iteration.JuliaConstant.Z;
					array[16] = (float)officialFormulaFieldNode.Iteration.ConstantMultiplier.X;
					array[17] = (float)officialFormulaFieldNode.Iteration.ConstantMultiplier.Y;
					array[18] = (float)officialFormulaFieldNode.Iteration.ConstantMultiplier.Z;
					array[19] = 1f;
					array[20] = (float)officialFormulaFieldNode.Iteration.InitialW;
					array[85] = (float)officialFormulaFieldNode.Iteration.JuliaConstant.W;
					array[86] = (float)officialFormulaFieldNode.Iteration.ConstantMultiplier.W;
					array[21] = (float)officialFormulaFieldNode.Formula.Offset.X;
					array[22] = (float)officialFormulaFieldNode.Formula.Offset.Y;
					array[23] = (float)officialFormulaFieldNode.Formula.Offset.Z;
					array[24] = (float)officialFormulaFieldNode.Formula.Offset.W;
					array[25] = (officialFormulaFieldNode.Formula.NormalFold ? 1 : 0);
					array[26] = (officialFormulaFieldNode.Formula.ReverseFold ? 1 : 0);
					array[27] = officialFormulaFieldNode.Formula.OffsetStart;
					array[28] = officialFormulaFieldNode.Formula.OffsetStop;
					array[29] = (float)officialFormulaFieldNode.Formula.FoldingLimit;
					array[30] = (float)officialFormulaFieldNode.Formula.FoldingValue;
					array[31] = (float)officialFormulaFieldNode.Formula.EffectiveBoxFoldColor.X;
					array[32] = (float)officialFormulaFieldNode.Formula.EffectiveBoxFoldColor.Y;
					array[33] = (float)officialFormulaFieldNode.Formula.EffectiveBoxFoldColor.Z;
					array[34] = (float)officialFormulaFieldNode.Formula.InnerSphereColor;
					array[35] = (float)officialFormulaFieldNode.Formula.OuterSphereColor;
					array[36] = (float)officialFormulaFieldNode.Formula.RadiusColorFactor;
					if (officialFormulaFieldNode.Formula.IsPolynomial)
					{
						PackPolynomial(array, officialFormulaFieldNode.Formula);
					}
				}
			}
			else
			{
				array[0] = 1f;
				array[6] = (float)mandelbulbFieldNode.Formula.Power;
				array[7] = (float)mandelbulbFieldNode.Formula.AlphaRadians;
				array[8] = (float)mandelbulbFieldNode.Formula.BetaRadians;
				array[9] = mandelbulbFieldNode.Iteration.MaximumIterations;
				array[10] = (float)mandelbulbFieldNode.Iteration.Bailout;
				array[11] = (mandelbulbFieldNode.Iteration.AddConstant ? 1 : 0);
				array[12] = (mandelbulbFieldNode.Iteration.Julia ? 1 : 0);
				array[13] = (float)mandelbulbFieldNode.Iteration.JuliaConstant.X;
				array[14] = (float)mandelbulbFieldNode.Iteration.JuliaConstant.Y;
				array[15] = (float)mandelbulbFieldNode.Iteration.JuliaConstant.Z;
				array[16] = (float)mandelbulbFieldNode.Iteration.ConstantMultiplier.X;
				array[17] = (float)mandelbulbFieldNode.Iteration.ConstantMultiplier.Y;
				array[18] = (float)mandelbulbFieldNode.Iteration.ConstantMultiplier.Z;
				array[19] = 1f;
				array[20] = (float)mandelbulbFieldNode.Iteration.InitialW;
				array[85] = (float)mandelbulbFieldNode.Iteration.JuliaConstant.W;
				array[86] = (float)mandelbulbFieldNode.Iteration.ConstantMultiplier.W;
			}
			list2.AddRange(array);
		}
        if(field.Root.PostOrder().Any(n=>n is FieldTransformNode or FieldRepeatNode||n is BooleanFieldNode{OfficialEvaluation:true}||n is OrbitProgramFieldNode{SceneMaterialId:>0}))list2[1+(list.Count-1)*96+94]=field.Root.PostOrder().Count(n=>n is MandelbulbFieldNode or OfficialFormulaFieldNode or OrbitProgramFieldNode or PrimitiveFieldNode);
		list2.AddRange(payload);
        bool native=field.Root.PostOrder().OfType<OrbitProgramFieldNode>().Any(n=>n.Program.Steps.Any(s=>s is Mandelhopper.Orbit.OfficialKernelStep));
        int wordLimit=native?262144:8192;
        if(list2.Count>wordLimit)throw new ArgumentException(native?"Official-core Field graph exceeds the 1 MiB global parameter budget.":"Orbit Field graph exceeds the shared 32 KiB parameter budget.");return list2.ToArray();
	}

	private static float[] Pack(FieldGraph field)
	{
		field.Validate();
		MandelbulbFieldNode mandelbulbFieldNode = field.RepresentativeFormula() ?? field.LegacyMetadataSource;
		return Pack(new MandelbulbField(mandelbulbFieldNode?.Formula ?? new MandelbulbParameters(), mandelbulbFieldNode?.Iteration ?? field.Root.PostOrder().OfType<OrbitProgramFieldNode>().FirstOrDefault()?.Iteration ?? new IterationSettings()));
	}

	private static void PackPrimitive(float[] d, int k, ScenePrimitive p)
	{
		d[k] = (float)p.Kind;
		d[k + 1] = (float)p.Operation;
		d[k + 2] = (p.Enabled ? 1 : 0);
		d[k + 3] = (float)p.Center.X;
		d[k + 4] = (float)p.Center.Y;
		d[k + 5] = (float)p.Center.Z;
		d[k + 6] = (float)p.RotationDegrees.X;
		d[k + 7] = (float)p.RotationDegrees.Y;
		d[k + 8] = (float)p.RotationDegrees.Z;
		d[k + 9] = (float)p.Repeat.X;
		d[k + 10] = (float)p.Repeat.Y;
		d[k + 11] = (float)p.Repeat.Z;
		d[k + 12] = (float)p.Dimensions.X;
		d[k + 13] = (float)p.Dimensions.Y;
		d[k + 14] = (float)p.Dimensions.Z;
		d[k + 15] = (p.Empty ? 1 : 0);
		d[k + 16] = (float)p.WallThickness;
		d[k + 17] = (float)p.Rounding;
		d[k + 18] = (p.LimitsEnabled ? 1 : 0);
		d[k + 19] = (float)p.LimitsMax.X;
		d[k + 20] = (float)p.LimitsMax.Y;
		d[k + 21] = (float)p.LimitsMax.Z;
		d[k + 22] = (float)p.LimitsMin.X;
		d[k + 23] = (float)p.LimitsMin.Y;
		d[k + 24] = (float)p.LimitsMin.Z;
		d[k + 25] = (p.SmoothDeCombineEnabled ? 1 : 0);
		d[k + 26] = (float)p.SmoothDeCombineDistance;
		d[k + 27] = p.MaterialId;
		d[k + 28] = (p.CylinderCaps ? 1 : 0);
		d[k + 29] = (p.IterationFogMask ? 1 : 0);
		d[k + 31] = (float)p.TorusTubeRadius;
		d[k + 32] = (float)p.TorusRadiusLPow;
		d[k + 33] = (float)p.TorusTubeRadiusLPow;
		d[k + 34] = (float)p.PrismAngleDegrees;
		d[k + 35] = (float)p.PrismTriangleHeight;
        if(p.Kind==PrimitiveKind.Water){var w=p.Water??new();d[k+36]=(float)w.Length;d[k+37]=(float)w.RelativeAmplitude;d[k+38]=w.Iterations;d[k+39]=(float)w.AnimationSpeed;d[k+40]=(float)w.ProgressionSpeed;d[k+41]=w.Frame;}
	}

	private static float[] Pack(MandelbulbField field)
	{
		field.Validate();
		MandelbulbParameters formula = field.Formula;
		IterationSettings iteration = field.Iteration;
		return new float[15]
		{
			(float)formula.Power,
			(float)formula.AlphaRadians,
			(float)formula.BetaRadians,
			iteration.MaximumIterations,
			(float)iteration.Bailout,
			iteration.AddConstant ? 1 : 0,
			iteration.Julia ? 1 : 0,
			(float)iteration.JuliaConstant.X,
			(float)iteration.JuliaConstant.Y,
			(float)iteration.JuliaConstant.Z,
			(float)iteration.ConstantMultiplier.X,
			(float)iteration.ConstantMultiplier.Y,
			(float)iteration.ConstantMultiplier.Z,
			1f,
			(float)iteration.InitialW
		};
	}

	private float[] Execute(string name, float[] input, float[] config, int count, int outputCount)
	{
		EnsureGpuProgram();
		ObjectDisposedException.ThrowIf(context == IntPtr.Zero, this);
		if (input.Any((float x) => !float.IsFinite(x)) || !FiniteConfiguration(config))
		{
			throw new ArgumentException("Values cannot be represented as finite FP32 inputs.");
		}
		nint num = IntPtr.Zero;
		nint value = IntPtr.Zero;
		nint value2 = IntPtr.Zero;
		nint value3 = IntPtr.Zero;
		try
		{
			num = Native.clCreateKernel(program, name, out var error);
			Check(error, "create " + name);
			value = Buffer(input);
			value2 = Buffer(config);
			value3 = Native.clCreateBuffer(context, 2uL, checked((nuint)outputCount * 4), IntPtr.Zero, out error);
			Check(error, "output allocation");
			Check(Native.clSetKernelArg(num, 0u, (nuint)IntPtr.Size, ref value), "input argument");
			Check(Native.clSetKernelArg(num, 1u, (nuint)IntPtr.Size, ref value2), "config argument");
			Check(Native.clSetKernelArg(num, 2u, (nuint)IntPtr.Size, ref value3), "output argument");
			Check(Native.clEnqueueNDRangeKernel(queue, num, 1u, null, new nuint[1] { (nuint)count }, null, 0u, IntPtr.Zero, IntPtr.Zero), "run " + name);
			float[] array = new float[outputCount];
			GCHandle gCHandle = GCHandle.Alloc(array, GCHandleType.Pinned);
			try
			{
				Check(Native.clEnqueueReadBuffer(queue, value3, 1u, 0u, checked((nuint)outputCount * 4), gCHandle.AddrOfPinnedObject(), 0u, IntPtr.Zero, IntPtr.Zero), "read " + name);
			}
			finally
			{
				gCHandle.Free();
			}
			return array;
		}
		finally
		{
			if (value != IntPtr.Zero)
			{
				Native.clReleaseMemObject(value);
			}
			if (value2 != IntPtr.Zero)
			{
				Native.clReleaseMemObject(value2);
			}
			if (value3 != IntPtr.Zero)
			{
				Native.clReleaseMemObject(value3);
			}
			if (num != IntPtr.Zero)
			{
				Native.clReleaseKernel(num);
			}
		}
	}

	private float[] ExecuteRender(float[] camera, float[] config, int count, int outputCount, nint backgroundTexture, nint environmentTexture, nint colorTexture, nint luminosityTexture, nint diffusionTexture, nint roughnessTexture, nint normalMapTexture, nint reflectanceTexture, nint displacementTexture, nint auxiliaryTexture, byte[]? activeMask = null)
	{
		EnsureGpuProgram();
		ObjectDisposedException.ThrowIf(context == IntPtr.Zero, this);
		if (camera.Any((float x) => !float.IsFinite(x)) || !FiniteConfiguration(config))
		{
			throw new ArgumentException("Values cannot be represented as finite FP32 inputs.");
		}
		nint value = IntPtr.Zero;
		nint value2 = IntPtr.Zero;
		nint value3 = IntPtr.Zero;
        nint maskBuffer = IntPtr.Zero;
		try
		{
            if(alignedLightingProgram)config[31]=count;
			value = Buffer(camera);
			value2 = Buffer(config);
			value3 = Native.clCreateBuffer(context, 2uL, checked((nuint)outputCount * 4), IntPtr.Zero, out var error);
			Check(error, "output allocation");
			Check(Native.clSetKernelArg(renderKernel, 0u, (nuint)IntPtr.Size, ref value), "camera argument");
			Check(Native.clSetKernelArg(renderKernel, 1u, (nuint)IntPtr.Size, ref value2), "config argument");
			Check(Native.clSetKernelArg(renderKernel, 2u, (nuint)IntPtr.Size, ref backgroundTexture), "background texture argument");
			Check(Native.clSetKernelArg(renderKernel, 3u, (nuint)IntPtr.Size, ref environmentTexture), "environment texture argument");
			Check(Native.clSetKernelArg(renderKernel, 4u, (nuint)IntPtr.Size, ref colorTexture), "color texture argument");
			Check(Native.clSetKernelArg(renderKernel, 5u, (nuint)IntPtr.Size, ref luminosityTexture), "luminosity texture argument");
			Check(Native.clSetKernelArg(renderKernel, 6u, (nuint)IntPtr.Size, ref diffusionTexture), "diffusion texture argument");
			Check(Native.clSetKernelArg(renderKernel, 7u, (nuint)IntPtr.Size, ref roughnessTexture), "roughness texture argument");
			Check(Native.clSetKernelArg(renderKernel, 8u, (nuint)IntPtr.Size, ref normalMapTexture), "normal-map texture argument");
			Check(Native.clSetKernelArg(renderKernel, 9u, (nuint)IntPtr.Size, ref reflectanceTexture), "reflectance texture argument");
			Check(Native.clSetKernelArg(renderKernel, 10u, (nuint)IntPtr.Size, ref displacementTexture), "displacement texture argument");
			Check(Native.clSetKernelArg(renderKernel, 11u, (nuint)IntPtr.Size, ref auxiliaryTexture), "auxiliary texture argument");
			Check(Native.clSetKernelArg(renderKernel, 12u, (nuint)IntPtr.Size, ref value3), "output argument");
            if(activeMask is not null&&activeMask.Length!=count)throw new ArgumentException("Sampling mask dimensions differ from dispatch");
            if(transmissionProgram){
                maskBuffer=Buffer(activeMask??new byte[]{1});
                Check(Native.clSetKernelArg(renderKernel,13u,(nuint)IntPtr.Size,ref maskBuffer),"sampling mask argument");
            }
            if(activeMask is null){int padded=lightingWorkGroup>0?checked((count+lightingWorkGroup-1)/lightingWorkGroup*lightingWorkGroup):count;Check(Native.clEnqueueNDRangeKernel(queue, renderKernel, 1u, null, new nuint[1]{(nuint)padded}, LightingLocal(padded), 0u, IntPtr.Zero, IntPtr.Zero), "run render_fast");}
            else foreach(var run in ActiveRenderRuns(activeMask))Check(Native.clEnqueueNDRangeKernel(queue,renderKernel,1u,new nuint[]{(nuint)run.Offset},new nuint[]{(nuint)run.Count},LightingLocal(run.Count),0,IntPtr.Zero,IntPtr.Zero),"run active render tiles");
			float[] array = new float[outputCount];
			GCHandle gCHandle = GCHandle.Alloc(array, GCHandleType.Pinned);
			try
			{
				int readResult=Native.clEnqueueReadBuffer(queue, value3, 1u, 0u, checked((nuint)outputCount * 4), gCHandle.AddrOfPinnedObject(), 0u, IntPtr.Zero, IntPtr.Zero);
                if(readResult==-5)
                {
                    var info=new byte[8];
                    int privateResult=Native.clGetKernelWorkGroupInfo(renderKernel,Device.Handle,0x11B4,8,info,out _);
                    string privateMemory=privateResult==0?BitConverter.ToUInt64(info).ToString():"unavailable";
                    throw new InvalidOperationException($"OpenCL read render_fast failed: -5 (CL_OUT_OF_RESOURCES). Device: {Device.Name}; pixels: {count}; output bytes: {(long)outputCount*4}; local size: {(lightingWorkGroup>0?lightingWorkGroup.ToString():"driver-selected")}; reported private bytes per work item: {privateMemory}.");
                }
                Check(readResult,"read render_fast");
			}
			finally
			{
				gCHandle.Free();
			}
            if(activeMask is not null){int stride=outputCount/count;for(int i=0;i<count;i++)if(activeMask[i]==0)Array.Clear(array,i*stride,stride);}
			return array;
		}
		finally
		{
            if(maskBuffer!=IntPtr.Zero)Native.clReleaseMemObject(maskBuffer);
			if (value != IntPtr.Zero)
			{
				Native.clReleaseMemObject(value);
			}
			if (value2 != IntPtr.Zero)
			{
				Native.clReleaseMemObject(value2);
			}
			if (value3 != IntPtr.Zero)
			{
				Native.clReleaseMemObject(value3);
			}
		}
	}

	public static IReadOnlyList<GpuDevice> EnumerateGpuDevices()
	{
		ConfigureDriverJitCache();
		Check(Native.clGetPlatformIDs(0u, null, out var size), "enumerate platforms");
		nint[] array = new nint[size];
		Check(Native.clGetPlatformIDs(size, array, out var size2), "read platforms");
		// 1.0.0：只列 GPU（沒有 CPU 渲染路徑），依偏好排序——獨立顯卡 → 內顯，同類維持平台順序。
		// 索引 0 因此永遠是這台電腦最好的 GPU，GPU 輸入預設 0 = 自動。
		// GPUs only (no CPU rendering path), ordered discrete → integrated so index 0 is always the best available GPU.
		List<GpuDevice> list = new List<GpuDevice>();
		nint[] array2 = array;
		foreach (nint platform in array2)
		{
			uint size3;
			int num = Native.clGetDeviceIDs(platform, 4uL, 0u, null, out size3);
			if (num != -1)
			{
				Check(num, "enumerate GPU devices");
				nint[] array3 = new nint[size3];
				Check(Native.clGetDeviceIDs(platform, 4uL, size3, array3, out size2), "read GPU devices");
				foreach (nint id in array3)
				{
					if (InfoUInt(id, 0x1027u) == 0) continue; // CL_DEVICE_AVAILABLE
					ulong type = InfoULong(id, 0x1000u); // CL_DEVICE_TYPE
					if ((type & 4uL) == 0) continue; // 只要 GPU
					GpuDeviceKind kind = InfoUInt(id, 0x1035u) != 0 ? GpuDeviceKind.IntegratedGpu : GpuDeviceKind.DiscreteGpu; // CL_DEVICE_HOST_UNIFIED_MEMORY
					list.Add(new GpuDevice(id, Info(id, 4139u), Info(id, 4140u), Info(id, 4143u), kind));
				}
			}
		}
		return list.OrderBy(d => (int)d.Kind).ToList();
	}

	/// <summary>GPU 輸入代碼：0 以上 = 排序後的 GPU 索引（0 = 自動）；-1 = 自動；-2 = 獨立顯卡；-3 = 內顯。</summary>
	public const int AutoDevice = -1, DiscreteGpuDevice = -2, IntegratedGpuDevice = -3;

	/// <summary>把 GPU 輸入代碼換成裝置索引；指定的種類不存在時丟出雙語錯誤。Resolves a GPU input code to a device index.</summary>
	public static int ResolveDeviceIndex(int requested, IReadOnlyList<GpuDevice> devices)
	{
		if (requested >= 0) return requested;
		if (devices.Count == 0) throw new InvalidOperationException(Mandelhopper.Core.Bilingual.T("No OpenCL GPU found. Install or update the graphics driver.", "找不到 OpenCL GPU，請安裝或更新顯示卡驅動程式。"));
		GpuDeviceKind? kind = requested switch { DiscreteGpuDevice => GpuDeviceKind.DiscreteGpu, IntegratedGpuDevice => GpuDeviceKind.IntegratedGpu, _ => null };
		if (kind is null) return 0;
		for (int i = 0; i < devices.Count; i++) if (devices[i].Kind == kind) return i;
		string en = kind == GpuDeviceKind.DiscreteGpu ? "discrete GPU" : "integrated GPU";
		string zh = kind == GpuDeviceKind.DiscreteGpu ? "獨立顯卡" : "內顯";
		throw new InvalidOperationException(Mandelhopper.Core.Bilingual.T($"This computer has no {en}; choose Auto.", $"這台電腦沒有{zh}，請改選 Auto。"));
	}

	private static ulong InfoULong(nint id, uint key)
	{
		byte[] array = new byte[8];
		return Native.clGetDeviceInfo(id, key, 8u, array, out var actual) == 0 && actual >= 8 ? BitConverter.ToUInt64(array, 0) : 0uL;
	}

	private static uint InfoUInt(nint id, uint key)
	{
		byte[] array = new byte[4];
		return Native.clGetDeviceInfo(id, key, 4u, array, out var actual) == 0 && actual >= 4 ? BitConverter.ToUInt32(array, 0) : 1u;
	}

	private static string Info(nint id, uint key)
	{
		Check(Native.clGetDeviceInfo(id, key, 0u, null, out var actual), "device info size");
		byte[] array = new byte[checked((int)actual)];
		Check(Native.clGetDeviceInfo(id, key, actual, array, out var _), "device info");
		return Encoding.UTF8.GetString(array).TrimEnd('\0');
	}

	// Khronos CL_PROGRAM_BINARY_SIZES / CL_PROGRAM_BINARIES. A cache miss always
	// falls back to the official source path; binaries are device/driver specific.
	private static class OpenClProgramCache
	{
		internal static string PathFor(GpuDevice device, string driver, string source)
		{
			// Measurement switch (tests/PerfChecks): skip the shared program cache so a
			// cold source build can be timed without deleting the user's cache files.
			if (Environment.GetEnvironmentVariable("MANDELHOPPER_DISABLE_PROGRAM_CACHE") == "1") return string.Empty;
			string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
			if (string.IsNullOrEmpty(root)) return string.Empty;
			byte[] key = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", "Mandelhopper-OpenCL-v1", device.Name, device.Vendor, device.Version, driver, "-cl-std=CL1.2", source)));
			return Path.Combine(root, "Mandelhopper", "OpenCLCache", Convert.ToHexString(key) + ".bin");
		}

		internal static nint TryLoad(nint context, GpuDevice device, string path, out string format)
		{
			format = "source";
			if (string.IsNullOrEmpty(path)) return IntPtr.Zero;
			try
			{
				var bytes = File.ReadAllBytes(path);
				if (bytes.Length is < 64 or > 134217728) return IntPtr.Zero;
				var pinned = GCHandle.Alloc(bytes, GCHandleType.Pinned);
				try
				{
					nint result = Native.clCreateProgramWithBinary(context, 1, new[] { device.Handle }, new nuint[] { (nuint)bytes.Length }, new[] { pinned.AddrOfPinnedObject() }, out int binaryStatus, out int error);
					if (error == 0 && binaryStatus == 0)
					{
						string header = Encoding.ASCII.GetString(bytes, 0, Math.Min(bytes.Length, 512));
						format = header.Contains(".version", StringComparison.Ordinal) && header.Contains(".target", StringComparison.Ordinal)
							? "PTX"
							: bytes[0] == 127 && bytes[1] == 69 && bytes[2] == 76 && bytes[3] == 70 ? "ELF" : "device binary";
						return result;
					}
					if (result != IntPtr.Zero) Native.clReleaseProgram(result);
				}
				finally { pinned.Free(); }
			}
			catch (IOException) { }
			catch (UnauthorizedAccessException) { }
			return IntPtr.Zero;
		}

		internal static void TrySave(nint program, string path)
		{
			if (string.IsNullOrEmpty(path)) return;
			try
			{
				nint sizePointer = Marshal.AllocHGlobal(IntPtr.Size);
				try
				{
					if (Native.clGetProgramInfo(program, 0x1165, (nuint)IntPtr.Size, sizePointer, out _) != 0) return;
					long size = IntPtr.Size == 8 ? Marshal.ReadInt64(sizePointer) : Marshal.ReadInt32(sizePointer);
					if (size is < 64 or > 134217728) return;
					byte[] bytes = new byte[size];
					var pinned = GCHandle.Alloc(bytes, GCHandleType.Pinned);
					try
					{
						Marshal.WriteIntPtr(sizePointer, pinned.AddrOfPinnedObject());
						if (Native.clGetProgramInfo(program, 0x1166, (nuint)IntPtr.Size, sizePointer, out _) != 0) return;
					}
					finally { pinned.Free(); }
					Directory.CreateDirectory(Path.GetDirectoryName(path)!);
					string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
					try { File.WriteAllBytes(temporary, bytes); File.Move(temporary, path, true); }
					finally { if (File.Exists(temporary)) File.Delete(temporary); }
				}
				finally { Marshal.FreeHGlobal(sizePointer); }
			}
			catch (IOException) { }
			catch (UnauthorizedAccessException) { }
		}
	}

	// NVIDIA's OpenCL "binary" is PTX: a separate driver JIT cache stores GPU
	// machine code. Configure a bounded, dedicated path before GPU discovery.
	// Existing explicit CUDA settings are preserved; no user/machine env is changed.
	private static readonly object DriverJitGate = new();
	private static bool driverJitConfigured;
	private static void ConfigureDriverJitCache()
	{
		lock (DriverJitGate)
		{
			if (driverJitConfigured) return;
			driverJitConfigured = true;
			if (Environment.GetEnvironmentVariable("CUDA_CACHE_DISABLE") == "1") return;
			try
			{
				if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CUDA_CACHE_PATH")))
				{
					string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
					if (!string.IsNullOrEmpty(local))
					{
						string path = Path.Combine(local, "Mandelhopper", "NvidiaJitCache");
						Directory.CreateDirectory(path);
						Environment.SetEnvironmentVariable("CUDA_CACHE_PATH", path);
					}
				}
				if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CUDA_CACHE_MAXSIZE")))
					Environment.SetEnvironmentVariable("CUDA_CACHE_MAXSIZE", "4294967296");
			}
			catch (IOException) { }
			catch (UnauthorizedAccessException) { }
		}
	}
	private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, object> ProgramBuildGates = new();

	public OpenClMandelbulb(GpuDevice device) : this(device, null) { }

	public OpenClMandelbulb(GpuDevice device, Action<string>? progress) : this(device,progress,false) { }

	public OpenClMandelbulb(GpuDevice device, Action<string>? progress, bool boxProgramsOnly)
	 : this(device,progress,boxProgramsOnly,false) { }
	public OpenClMandelbulb(GpuDevice device, Action<string>? progress, bool boxProgramsOnly,bool kleinian4DProgramsOnly) : this(device,progress,boxProgramsOnly,kleinian4DProgramsOnly,false) {}
    public OpenClMandelbulb(GpuDevice device, Action<string>? progress, bool boxProgramsOnly,bool kleinian4DProgramsOnly,bool aboxProgramsOnly) : this(device,progress,boxProgramsOnly,kleinian4DProgramsOnly,aboxProgramsOnly,-1) {}
    private readonly bool nineHybridProgram;
    public bool NineHybridProgram=>nineHybridProgram;
    private OpenClMandelbulb? nineHybridEngine;
    private readonly string? fixedNineFingerprint;
    private OpenClMandelbulb GetNineEngine(bool transmission=false,bool gi=false,FieldGraph? field=null){
        Mandelhopper.Orbit.OrbitProgram? fixedProgram=field?.Root is OrbitProgramFieldNode n&&Mandelhopper.Orbit.NineHybridCode.IsNine(n.Program)?n.Program:null;
        int fixedIterations=field?.Root is OrbitProgramFieldNode orbit?orbit.Iteration.MaximumIterations:0;
        string? fingerprint=null;
        if(fixedProgram is not null&&!NineHybridStaticPolicy.Supports(fixedProgram))fixedProgram=null;
        if(fixedProgram is not null){
            fingerprint=System.Text.Json.JsonSerializer.Serialize(fixedProgram)+"/"+fixedIterations;
            if(nineHybridEngine is not null&&nineHybridEngine.TransmissionProgram==transmission&&nineHybridEngine.GlobalIlluminationProgram==gi&&nineHybridEngine.fixedNineFingerprint==fingerprint)return nineHybridEngine;
            try{Mandelhopper.Orbit.NineHybridCode.Emit(fixedProgram,fixedIterations);}catch(ArgumentException){fixedProgram=null;fingerprint=null;}
        }
        if(nineHybridEngine is not null&&(nineHybridEngine.TransmissionProgram!=transmission||nineHybridEngine.GlobalIlluminationProgram!=gi||nineHybridEngine.fixedNineFingerprint!=fingerprint)){nineHybridEngine.Dispose();nineHybridEngine=null;}
        return nineHybridEngine??=CreateChild(()=>new OpenClMandelbulb(Device,initializationProgress,false,false,false,-1,transmission,gi,true,fixedProgram,fixedIterations));
    }
    private OpenClMandelbulb? transmissionEngine;
    private OpenClMandelbulb? giEngine;
    private readonly Action<string>? initializationProgress;
    private readonly bool giProgram;
    public bool GlobalIlluminationProgram => giProgram;
    private OpenClMandelbulb GetGiEngine(bool trans){if(giEngine is not null&&giEngine.TransmissionProgram!=trans){giEngine.Dispose();giEngine=null;}return giEngine??=CreateChild(()=>new OpenClMandelbulb(Device,initializationProgress,false,false,false,-1,trans,true));}
    private static TransmissionMaterialControls OpticalMaterial(MaterialControls material){var t=material.Transmission??new();return t.SceneReflections&&t.Transparency==0?t with{IndexOfRefraction=material.IndexOfRefraction}:t;}
    private readonly bool transmissionProgram;
    public bool TransmissionProgram => transmissionProgram;
    public static int TransmissionLayout(FieldGraph field)=>GetAboxProgramLayout(field)==42?42:-1;
    public OpenClMandelbulb(GpuDevice device, Action<string>? progress, bool boxProgramsOnly,bool kleinian4DProgramsOnly,bool aboxProgramsOnly,int aboxProgramLayout)
      : this(device,progress,boxProgramsOnly,kleinian4DProgramsOnly,aboxProgramsOnly,aboxProgramLayout,false) {}
    public OpenClMandelbulb(GpuDevice device, Action<string>? progress, bool boxProgramsOnly,bool kleinian4DProgramsOnly,bool aboxProgramsOnly,int aboxProgramLayout,bool transmissionProgram) : this(device,progress,boxProgramsOnly,kleinian4DProgramsOnly,aboxProgramsOnly,aboxProgramLayout,transmissionProgram,false) {}
    public OpenClMandelbulb(GpuDevice device, Action<string>? progress, bool boxProgramsOnly,bool kleinian4DProgramsOnly,bool aboxProgramsOnly,int aboxProgramLayout,bool transmissionProgram,bool globalIlluminationProgram) : this(device,progress,boxProgramsOnly,kleinian4DProgramsOnly,aboxProgramsOnly,aboxProgramLayout,transmissionProgram,globalIlluminationProgram,false) {}
    public OpenClMandelbulb(GpuDevice device, Action<string>? progress, bool boxProgramsOnly,bool kleinian4DProgramsOnly,bool aboxProgramsOnly,int aboxProgramLayout,bool transmissionProgram,bool globalIlluminationProgram,bool nineHybridProgram,Mandelhopper.Orbit.OrbitProgram? fixedNineProgram=null,int fixedNineIterations=0,int[]? officialFormulaIds=null)
      : this(device,progress,boxProgramsOnly,kleinian4DProgramsOnly,aboxProgramsOnly,aboxProgramLayout,transmissionProgram,globalIlluminationProgram,nineHybridProgram,fixedNineProgram,fixedNineIterations,officialFormulaIds,false,false) {}
    private OpenClMandelbulb(GpuDevice device, Action<string>? progress, bool boxProgramsOnly,bool kleinian4DProgramsOnly,bool aboxProgramsOnly,int aboxProgramLayout,bool transmissionProgram,bool globalIlluminationProgram,bool nineHybridProgram,Mandelhopper.Orbit.OrbitProgram? fixedNineProgram,int fixedNineIterations,int[]? officialFormulaIds,bool extendedOfficialExitPolicy,bool visibleLightProgram,bool hybridColorProgram=false,bool alignedLightingProgram=false,bool fogSamplingProgram=false,bool extendedVisibleProgram=false,bool fieldLimitsProgram=false,bool coloredReflectionProgram=false,bool deltaPrecisionProgram=false,bool linearDeOffsetProgram=false,bool spatialControlsProgram=false,bool volumeLightingProgram=false,bool iridescenceProgram=false,bool cameraDispersionProgram=false,bool stereoProgram=false,bool volumeFogGiProgram=false,CompositeTextureGeometry textureGeometry=CompositeTextureGeometry.General)
	{
        this.textureGeometry=textureGeometry;this.stereoProgram=stereoProgram;this.cameraDispersionProgram=cameraDispersionProgram;this.iridescenceProgram=iridescenceProgram;this.volumeLightingProgram=volumeLightingProgram;this.volumeFogGiProgram=volumeFogGiProgram;this.spatialControlsProgram=spatialControlsProgram;this.linearDeOffsetProgram=linearDeOffsetProgram;this.deltaPrecisionProgram=deltaPrecisionProgram;this.coloredReflectionProgram=coloredReflectionProgram;this.fieldLimitsProgram=fieldLimitsProgram;this.extendedVisibleProgram=extendedVisibleProgram;this.fogSamplingProgram=fogSamplingProgram;this.fogFixedProgram=fixedNineProgram;this.fogFixedIterations=fixedNineIterations;this.alignedLightingProgram=alignedLightingProgram;this.hybridColorProgram=hybridColorProgram;this.visibleLightProgram=visibleLightProgram;this.extendedOfficialExitPolicy=extendedOfficialExitPolicy;this.officialFormulaIds=officialFormulaIds;this.nineHybridProgram=nineHybridProgram;fixedNineFingerprint=fixedNineProgram is null?null:System.Text.Json.JsonSerializer.Serialize(fixedNineProgram)+"/"+fixedNineIterations;this.transmissionProgram=transmissionProgram;this.giProgram=globalIlluminationProgram;this.initializationProgress=progress;
        if((giProgram||nineHybridProgram)&&(boxProgramsOnly||kleinian4DProgramsOnly||aboxProgramsOnly))throw new ArgumentException("GI uses the general Field program.");
        if(aboxProgramLayout < -1 || aboxProgramLayout >= AboxContinuationLayouts.Length || (!aboxProgramsOnly&&aboxProgramLayout!=-1))throw new ArgumentOutOfRangeException(nameof(aboxProgramLayout));
        AboxProgramLayout=aboxProgramLayout;
        AboxProgramsOnly=aboxProgramsOnly;
        if((boxProgramsOnly?1:0)+(kleinian4DProgramsOnly?1:0)+(aboxProgramsOnly?1:0)>1)throw new ArgumentException("GPU program families are mutually exclusive.");
        Kleinian4DProgramsOnly=kleinian4DProgramsOnly;
        BoxProgramsOnly=boxProgramsOnly;
		Device = device;
        string BuildSource(){
			using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Mandelhopper.Upstream.mandelbulb.cl");
			using StreamReader streamReader = new StreamReader(stream);
			string text = string.Join("\n", Prefix, streamReader.ReadToEnd(), Suffix, PolynomialSource(), FieldAndRenderSource, RenderSource);
            // Retained dedicated families cannot contain Octopus; keep their shader/cache bytes.
            if(boxProgramsOnly||Kleinian4DProgramsOnly||(aboxProgramsOnly&&aboxProgramLayout<13))text=text.Replace("||(int)p[0]==198","");
			if(aboxProgramsOnly)text=aboxProgramLayout<2?AboxOnlyLegacyProgramSource(text):AboxOnlyProgramSource(text,aboxProgramLayout);
            if(boxProgramsOnly)text=BoxProgramSource(text);
            if(kleinian4DProgramsOnly)text=Kleinian4DProgramSource(text);
            if(!aboxProgramsOnly&&!boxProgramsOnly&&!kleinian4DProgramsOnly || aboxProgramsOnly&&aboxProgramLayout==42)text=Mod1HitAccuracySource(text);
            if(!aboxProgramsOnly&&!boxProgramsOnly&&!kleinian4DProgramsOnly)text=JosOriginalHitAccuracySource(text);
            if(!aboxProgramsOnly&&!boxProgramsOnly&&!kleinian4DProgramsOnly)text=FieldTransformShaderSource(text);
            if(nineHybridProgram)text=NineHybridShaderSource.Build(text,officialFormulaIds is null?fixedNineProgram:null,fixedNineIterations);
            if(officialFormulaIds is not null)text=OfficialProgramSource(text,officialFormulaIds,extendedOfficialExitPolicy);
            if(deltaPrecisionProgram)text=DeltaPrecisionShaderSource.Build(text);
            if(linearDeOffsetProgram)text=LinearDeOffsetShaderSource.Build(text);
            if(spatialControlsProgram)text=SpatialControlsShaderSource.Build(text);
            if(alignedLightingProgram&&fixedNineProgram is not null&&officialFormulaIds is not null)text=StaticOfficialLightingSource(text,fixedNineProgram);
            if(fieldLimitsProgram)text=FieldLimitsShaderSource.Build(text);
            if(spatialControlsProgram)text=DistanceModesShaderSource.Finish(text);
            if(fogSamplingProgram)text=FogSamplingShaderSource.Build(text);
            if(transmissionProgram)text=TransmissionShaderSource.Build(text);
            if(coloredReflectionProgram)text=ColoredReflectionShaderSource.Build(text);
            if(visibleLightProgram)text=extendedVisibleProgram?ExtendedVisibleLightShaderSource.Build(text):VisiblePointLightShaderSource.Build(text);
            if(hybridColorProgram)text=HybridColorShaderSource.Build(text);
            if(spatialControlsProgram)text=PrimitiveSurfaceShaderSource.Build(text);
            if(spatialControlsProgram)text=SceneMaterialShaderSource.Build(text);
            if(spatialControlsProgram&&coloredReflectionProgram)text=SceneMaterialShaderSource.FinishColoredReflection(text);
            if(spatialControlsProgram)text=MonteCarloSoftShadowSource.Build(text,transmissionProgram);
            if(giProgram){text=GlobalIlluminationShaderSource.Build(text,transmissionProgram);if(spatialControlsProgram)text=SceneMaterialShaderSource.FinishGi(text);}
            if(alignedLightingProgram)text=AlignedLightingSource(text);
            if(spatialControlsProgram){text=PrimarySamplingShaderSource.Finish(text)+MonteCarloDenoiserShaderSource.Kernels;if(!transmissionProgram&&!giProgram)text=OpaqueWorldNormalsSource.Build(text);}
            if(fogSamplingProgram||volumeLightingProgram)text=IterationFogShadowShaderSource.Build(text);
            if(volumeLightingProgram)text=OfficialVolumeIntegrationSource.BuildForRender(text,volumeFogGiProgram);
            if(iridescenceProgram)text=IridescenceShaderSource.Build(text,transmissionProgram);
            if(cameraDispersionProgram)text=CameraDispersionShaderSource.Build(text,transmissionProgram);
            if(stereoProgram)text=OfficialStereoShaderSource.Build(text,transmissionProgram);
            if(spatialControlsProgram)text=FieldRepeatShaderSource.Finish(text);
            if(spatialControlsProgram)text=ObjectDisplacementShaderSource.BuildForRender(text,textureGeometry!=CompositeTextureGeometry.NoDisplacement);
            if(spatialControlsProgram)text=TextureFractalizationShaderSource.Build(text);
            text=SimpleGlowShaderSource.Build(text,transmissionProgram);
            if(textureGeometry!=CompositeTextureGeometry.General)text=OmitInactiveTextureGeometry(text);
            if(transmissionProgram&&giProgram&&volumeLightingProgram)text=ShadowMediaShaderSource.LimitCompositeInlining(text);
            // Optical/GI helpers appended after the official family must use its
            // read-only global-buffer ABI as well. Opaque source bytes stay exact.
            if(spatialControlsProgram||officialFormulaIds is not null&&(transmissionProgram||giProgram||visibleLightProgram))text=System.Text.RegularExpressions.Regex.Replace(text,@"\b__constant\s+((?:const\s+)?\w+\s*\*)",m=>"__global const "+m.Groups[1].Value.Replace("const ","",StringComparison.Ordinal));
            // Intel's source compiler aborts on the new non-inlined private-state helper.
            // Inline only this appended helper on Intel; retain existing operations.
            if(device.Vendor.Contains("Intel",StringComparison.OrdinalIgnoreCase))
                text=text.Replace("__attribute__((noinline)) float4 mh_next_atomic_step", "inline __attribute__((always_inline)) float4 mh_next_atomic_step");

 return text;
        }
        programSourceFactory=BuildSource;
        void Initialize(){
		ConfigureDriverJitCache();
		try
		{
			progress?.Invoke("GPU context / queue");
			context = Native.clCreateContext(IntPtr.Zero, 1u, new nint[1] { device.Handle }, IntPtr.Zero, IntPtr.Zero, out var error);
			Check(error, "create context");
			queue = Native.clCreateCommandQueue(context, device.Handle, 0uL, out error);
			Check(error, "create queue");
			string text = BuildSource();

			string cachePath = OpenClProgramCache.PathFor(device, Info(device.Handle, 0x102D), text);
            progress?.Invoke($"GPU program variant: {Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16]}; cache {Path.GetFileNameWithoutExtension(cachePath)}");
			// Multiple Rhino viewports can initialize together after a cold open.
			// Compile once; waiting contexts load the freshly written binary.
			progress?.Invoke("waiting for GPU program initialization");
			var programWait=Stopwatch.StartNew();
			lock(ProgramBuildGates.GetOrAdd(string.IsNullOrEmpty(cachePath)?device.Handle.ToString():cachePath, _=>new object()))
			{
			ProgramWaitMilliseconds=programWait.Elapsed.TotalMilliseconds;
			progress?.Invoke("binary cache lookup");
			program = OpenClProgramCache.TryLoad(context, device, cachePath, out string binaryFormat);
			ProgramBinaryFormat=binaryFormat;
			bool cacheHit = program != IntPtr.Zero;
			if (program == IntPtr.Zero)
			{
				program = Native.clCreateProgramWithSource(context, 1u, new string[1] { text }, null, out error);
				Check(error, "create program");
			}
			if(device.Vendor.Contains("NVIDIA",StringComparison.OrdinalIgnoreCase))progress?.Invoke($"NVIDIA JIT cache: {DriverJitCachePath}; max {Environment.GetEnvironmentVariable("CUDA_CACHE_MAXSIZE") ?? "driver default"}; disabled {Environment.GetEnvironmentVariable("CUDA_CACHE_DISABLE") ?? "0"}");
			progress?.Invoke(cacheHit ? $"GPU init: binary cache build ({binaryFormat})" : "GPU init: source build (cache miss)");
			// NULL retains the binary's original build options (OpenCL specification).
			var programBuild=Stopwatch.StartNew();
			error = OpenClProgramCompiler.Run(device.Vendor, () => Native.clBuildProgram(program, 1u, new nint[1] { device.Handle }, cacheHit ? null : "-cl-std=CL1.2", IntPtr.Zero, IntPtr.Zero));
			if (error != 0 && cacheHit)
			{
				cacheHit = false;
				ProgramBinaryFormat="source";
				Native.clReleaseProgram(program);
				program = Native.clCreateProgramWithSource(context, 1u, new string[1] { text }, null, out error);
				Check(error, "create program after invalid cache");
				progress?.Invoke("GPU init: source build (binary cache rejected)");
				error = OpenClProgramCompiler.Run(device.Vendor, () => Native.clBuildProgram(program, 1u, new nint[1] { device.Handle }, "-cl-std=CL1.2", IntPtr.Zero, IntPtr.Zero));
			}
			ProgramBuildMilliseconds=programBuild.Elapsed.TotalMilliseconds;
			progress?.Invoke($"GPU program ready: build {ProgramBuildMilliseconds:0} ms; wait {ProgramWaitMilliseconds:0} ms");
			if (error != 0)
			{
				Native.clGetProgramBuildInfo(program, device.Handle, 4483u, 0u, null, out var actual);
				byte[] bytes = new byte[checked((int)actual)];
				Native.clGetProgramBuildInfo(program, device.Handle, 4483u, actual, bytes, out var _);
				throw new InvalidOperationException($"OpenCL build {error}: {Encoding.UTF8.GetString(bytes)}");
			}
			Native.clGetProgramBuildInfo(program, device.Handle, 4483u, 0u, null, out var logSize);
			byte[] buildLog = new byte[checked((int)logSize)];
			Native.clGetProgramBuildInfo(program, device.Handle, 4483u, logSize, buildLog, out _);
			ProgramBuildLog = Encoding.UTF8.GetString(buildLog).TrimEnd('\0');
			ProgramCacheHit = cacheHit;
			// Drivers may finalize a binary during build; retain that updated binary.
			if (!cacheHit || ProgramBuildMilliseconds>1000) OpenClProgramCache.TrySave(program, cachePath);
			}
			progress?.Invoke("GPU kernels / buffers");
			kernel = Native.clCreateKernel(program, "probe", out error);
			Check(error, "create probe kernel");
			renderKernel = Native.clCreateKernel(program, "render_fast", out error);
			Check(error, "create render kernel");
            ConfigureLightingWorkGroup();
			dummyTextureBuffer = Buffer(new byte[1]);
		}
		catch
		{
			Dispose();
			throw;
		}
        }
        if(deferredConstructionDepth>0)pendingInitialization=Initialize;else Initialize();
	}

	public FormulaStepResult[] Evaluate(IReadOnlyList<FormulaStepInput> inputs, MandelbulbParameters parameters)
	{
		EnsureGpuProgram();
		ObjectDisposedException.ThrowIf(context == IntPtr.Zero, this);
		parameters.Validate();
		if (inputs.Count == 0)
		{
			return Array.Empty<FormulaStepResult>();
		}
		float[] packed = new float[checked(inputs.Count * 5)];
		for (int i = 0; i < inputs.Count; i++)
		{
			FormulaStepInput formulaStepInput = inputs[i];
			packed[i * 5] = (float)formulaStepInput.Z.X;
			packed[i * 5 + 1] = (float)formulaStepInput.Z.Y;
			packed[i * 5 + 2] = (float)formulaStepInput.Z.Z;
			packed[i * 5 + 3] = (float)formulaStepInput.Z.W;
			packed[i * 5 + 4] = (float)formulaStepInput.Derivative;
		}
		float[] array = new float[3]
		{
			(float)parameters.Power,
			(float)parameters.AlphaRadians,
			(float)parameters.BetaRadians
		};
		if (packed.Any((float v) => !float.IsFinite(v)) || array.Any((float v) => !float.IsFinite(v)))
		{
			throw new ArgumentException("Inputs cannot be represented by the FP32 probe.");
		}
		nint value = IntPtr.Zero;
		nint value2 = IntPtr.Zero;
		nint value3 = IntPtr.Zero;
		try
		{
			value = Buffer(packed);
			value2 = Buffer(array);
			value3 = Native.clCreateBuffer(context, 2uL, (nuint)(packed.Length * 4), IntPtr.Zero, out var error);
			Check(error, "create output buffer");
			Check(Native.clSetKernelArg(kernel, 0u, (nuint)IntPtr.Size, ref value), "input arg");
			Check(Native.clSetKernelArg(kernel, 1u, (nuint)IntPtr.Size, ref value2), "parameter arg");
			Check(Native.clSetKernelArg(kernel, 2u, (nuint)IntPtr.Size, ref value3), "output arg");
			Check(Native.clEnqueueNDRangeKernel(queue, kernel, 1u, null, new nuint[1] { (nuint)inputs.Count }, null, 0u, IntPtr.Zero, IntPtr.Zero), "execute");
			GCHandle gCHandle = GCHandle.Alloc(packed, GCHandleType.Pinned);
			try
			{
				Check(Native.clEnqueueReadBuffer(queue, value3, 1u, 0u, (nuint)(packed.Length * 4), gCHandle.AddrOfPinnedObject(), 0u, IntPtr.Zero, IntPtr.Zero), "read output");
			}
			finally
			{
				gCHandle.Free();
			}
			return (from num in Enumerable.Range(0, inputs.Count)
				select new FormulaStepResult(new Vector4d(packed[num * 5], packed[num * 5 + 1], packed[num * 5 + 2], packed[num * 5 + 3]), packed[num * 5 + 4])).ToArray();
		}
		finally
		{
			if (value != IntPtr.Zero)
			{
				Native.clReleaseMemObject(value);
			}
			if (value2 != IntPtr.Zero)
			{
				Native.clReleaseMemObject(value2);
			}
			if (value3 != IntPtr.Zero)
			{
				Native.clReleaseMemObject(value3);
			}
		}
	}

	private nint Buffer(float[] values)
	{
		GCHandle gCHandle = GCHandle.Alloc(values, GCHandleType.Pinned);
		try
		{
			int error;
			nint result = Native.clCreateBuffer(context, 36uL, (nuint)(values.Length * 4), gCHandle.AddrOfPinnedObject(), out error);
			Check(error, "copy input buffer");
			return result;
		}
		finally
		{
			gCHandle.Free();
		}
	}

	private nint Buffer(byte[] values)
	{
		GCHandle gCHandle = GCHandle.Alloc(values, GCHandleType.Pinned);
		try
		{
			int error;
			nint result = Native.clCreateBuffer(context, 36uL, (nuint)values.Length, gCHandle.AddrOfPinnedObject(), out error);
			Check(error, "copy byte input buffer");
			return result;
		}
		finally
		{
			gCHandle.Free();
		}
	}

	private nint BackgroundTextureBuffer(BackgroundControls background, out int width, out int height)
	{
		if (!background.Textured)
		{
			width = (height = 1);
			return dummyTextureBuffer;
		}
		ImageAsset imageAsset = ImageAssets.Background(background.TexturePath);
		width = imageAsset.Width;
		height = imageAsset.Height;
		if (backgroundTextureBuffer != IntPtr.Zero && backgroundTextureKey == imageAsset.Key)
		{
			return backgroundTextureBuffer;
		}
		if (backgroundTextureBuffer != IntPtr.Zero)
		{
			Native.clReleaseMemObject(backgroundTextureBuffer);
			backgroundTextureBuffer = IntPtr.Zero;
		}
		backgroundTextureBuffer = Buffer(imageAsset.Rgb);
		backgroundTextureKey = imageAsset.Key;
		return backgroundTextureBuffer;
	}

	private nint EnvironmentTextureBuffer(EnvironmentControls environment, out int width, out int height)
	{
		if (!environment.Enabled)
		{
			width = (height = 1);
			return dummyTextureBuffer;
		}
		ImageAsset imageAsset = ImageAssets.Environment(environment.EnvironmentPath);
		width = imageAsset.Width;
		height = imageAsset.Height;
		if (environmentTextureBuffer != IntPtr.Zero && environmentTextureKey == imageAsset.Key)
		{
			return environmentTextureBuffer;
		}
		if (environmentTextureBuffer != IntPtr.Zero)
		{
			Native.clReleaseMemObject(environmentTextureBuffer);
			environmentTextureBuffer = IntPtr.Zero;
		}
		environmentTextureBuffer = Buffer(imageAsset.Rgb);
		environmentTextureKey = imageAsset.Key;
		return environmentTextureBuffer;
	}

	private nint ColorTextureBuffer(SurfaceTextureControls textures, out int width, out int height)
	{
		if (!textures.ColorEnabled)
		{
			width = (height = 1);
			return dummyTextureBuffer;
		}
		ImageAsset imageAsset = ImageAssets.ColorTexture(textures.ColorPath);
		width = imageAsset.Width;
		height = imageAsset.Height;
		if (colorTextureBuffer != IntPtr.Zero && colorTextureKey == imageAsset.Key)
		{
			return colorTextureBuffer;
		}
		if (colorTextureBuffer != IntPtr.Zero)
		{
			Native.clReleaseMemObject(colorTextureBuffer);
		}
		colorTextureBuffer = Buffer(imageAsset.Rgb);
		colorTextureKey = imageAsset.Key;
		return colorTextureBuffer;
	}

	private nint LuminosityTextureBuffer(SurfaceTextureControls textures, out int width, out int height)
	{
		if (!textures.LuminosityEnabled)
		{
			width = (height = 1);
			return dummyTextureBuffer;
		}
		ImageAsset imageAsset = ImageAssets.LuminosityTexture(textures.LuminosityPath);
		width = imageAsset.Width;
		height = imageAsset.Height;
		if (luminosityTextureBuffer != IntPtr.Zero && luminosityTextureKey == imageAsset.Key)
		{
			return luminosityTextureBuffer;
		}
		if (luminosityTextureBuffer != IntPtr.Zero)
		{
			Native.clReleaseMemObject(luminosityTextureBuffer);
		}
		luminosityTextureBuffer = Buffer(imageAsset.Rgb);
		luminosityTextureKey = imageAsset.Key;
		return luminosityTextureBuffer;
	}

	private nint DiffusionTextureBuffer(SurfaceTextureControls textures, out int width, out int height)
	{
		return MaterialTextureBuffer(textures.DiffusionEnabled, textures.DiffusionPath, ImageAssets.DiffusionTexture, ref diffusionTextureBuffer, ref diffusionTextureKey, out width, out height);
	}

	private nint RoughnessTextureBuffer(SurfaceTextureControls textures, out int width, out int height)
	{
		return MaterialTextureBuffer(textures.RoughnessEnabled, textures.RoughnessPath, ImageAssets.RoughnessTexture, ref roughnessTextureBuffer, ref roughnessTextureKey, out width, out height);
	}

	private nint NormalMapTextureBuffer(SurfaceTextureControls textures, out int width, out int height)
	{
		return MaterialTextureBuffer(textures.NormalMapEnabled, textures.NormalMapPath, ImageAssets.NormalMapTexture, ref normalMapTextureBuffer, ref normalMapTextureKey, out width, out height);
	}

	private nint ReflectanceTextureBuffer(SurfaceTextureControls textures, out int width, out int height)
	{
		return MaterialTextureBuffer(textures.ReflectanceEnabled, textures.ReflectancePath, ImageAssets.ReflectanceTexture, ref reflectanceTextureBuffer, ref reflectanceTextureKey, out width, out height);
	}

	private nint DisplacementTextureBuffer(SurfaceTextureControls textures, out int width, out int height)
	{
		return MaterialTextureBuffer(textures.DisplacementEnabled, textures.DisplacementPath, ImageAssets.DisplacementTexture, ref displacementTextureBuffer, ref displacementTextureKey, out width, out height);
	}

	private nint AuxiliaryTextureBuffer(AuxiliaryLightingControls lights, out (int Offset, int Width, int Height)[] maps)
	{
		maps = new(int, int, int)[lights.Lights.Length];
		List<byte> list = new List<byte>();
		List<string> list2 = new List<string>();
		for (int i = 0; i < lights.Lights.Length; i++)
		{
			AuxiliaryLightControls auxiliaryLightControls = lights.Lights[i];
			if (auxiliaryLightControls.Enabled && auxiliaryLightControls.Type == AuxiliaryLightType.Projection)
			{
				ImageAsset imageAsset = ImageAssets.ProjectionTexture(auxiliaryLightControls.TexturePath);
				maps[i] = (Offset: list.Count / 3, Width: imageAsset.Width, Height: imageAsset.Height);
				list.AddRange(imageAsset.Rgb);
				list2.Add($"{i}:{imageAsset.Key}");
			}
		}
		if (list.Count == 0)
		{
			return dummyTextureBuffer;
		}
		string text = string.Join("|", list2);
		if (auxiliaryTextureBuffer != IntPtr.Zero && text == auxiliaryTextureKey)
		{
			return auxiliaryTextureBuffer;
		}
		if (auxiliaryTextureBuffer != IntPtr.Zero)
		{
			Native.clReleaseMemObject(auxiliaryTextureBuffer);
		}
		auxiliaryTextureBuffer = Buffer(list.ToArray());
		auxiliaryTextureKey = text;
		return auxiliaryTextureBuffer;
	}

	private nint MaterialTextureBuffer(bool enabled, string path, Func<string, ImageAsset> loader, ref nint buffer, ref string key, out int width, out int height)
	{
		if (!enabled)
		{
			width = (height = 1);
			return dummyTextureBuffer;
		}
		ImageAsset imageAsset = loader(path);
		width = imageAsset.Width;
		height = imageAsset.Height;
		if (buffer != IntPtr.Zero && key == imageAsset.Key)
		{
			return buffer;
		}
		if (buffer != IntPtr.Zero)
		{
			Native.clReleaseMemObject(buffer);
		}
		buffer = Buffer(imageAsset.Rgb);
		key = imageAsset.Key;
		return buffer;
	}

	public void Dispose()
	{
        ReleaseDeferredInitialization();
        ReleasePostProcessing();
        compositeRegularTextureEngine?.Dispose();compositeRegularTextureEngine=null;compositeDisplacedTextureEngine?.Dispose();compositeDisplacedTextureEngine=null;volumeLightingEngine?.Dispose();volumeLightingEngine=null;volumeFogGiEngine?.Dispose();volumeFogGiEngine=null;iridescenceEngine?.Dispose();iridescenceEngine=null;cameraDispersionEngine?.Dispose();cameraDispersionEngine=null;stereoEngine?.Dispose();stereoEngine=null;
        ReleaseSceneTextureAtlases();fogSamplingEngine?.Dispose();fogSamplingEngine=null;
        nineAboxEngine?.Dispose();nineAboxEngine=null;
        spatialControlsEngine?.Dispose();spatialControlsEngine=null;linearDeOffsetEngine?.Dispose();linearDeOffsetEngine=null;deltaPrecisionEngine?.Dispose();deltaPrecisionEngine=null;coloredReflectionEngine?.Dispose();coloredReflectionEngine=null;fieldLimitsEngine?.Dispose();fieldLimitsEngine=null;extendedVisibleEngine?.Dispose();extendedVisibleEngine=null;alignedLightingEngine?.Dispose();alignedLightingEngine=null;visibleEngine?.Dispose();visibleEngine=null;hybridColorEngine?.Dispose();hybridColorEngine=null;
        officialEngine?.Dispose();officialEngine=null;
        nineHybridEngine?.Dispose();nineHybridEngine=null;
        transmissionEngine?.Dispose(); transmissionEngine=null;
        giEngine?.Dispose();giEngine=null;
		if (backgroundTextureBuffer != IntPtr.Zero)
		{
			Native.clReleaseMemObject(backgroundTextureBuffer);
		}
		if (environmentTextureBuffer != IntPtr.Zero)
		{
			Native.clReleaseMemObject(environmentTextureBuffer);
		}
		if (colorTextureBuffer != IntPtr.Zero)
		{
			Native.clReleaseMemObject(colorTextureBuffer);
		}
		if (luminosityTextureBuffer != IntPtr.Zero)
		{
			Native.clReleaseMemObject(luminosityTextureBuffer);
		}
		if (diffusionTextureBuffer != IntPtr.Zero)
		{
			Native.clReleaseMemObject(diffusionTextureBuffer);
		}
		if (roughnessTextureBuffer != IntPtr.Zero)
		{
			Native.clReleaseMemObject(roughnessTextureBuffer);
		}
		if (normalMapTextureBuffer != IntPtr.Zero)
		{
			Native.clReleaseMemObject(normalMapTextureBuffer);
		}
		if (reflectanceTextureBuffer != IntPtr.Zero)
		{
			Native.clReleaseMemObject(reflectanceTextureBuffer);
		}
		if (displacementTextureBuffer != IntPtr.Zero)
		{
			Native.clReleaseMemObject(displacementTextureBuffer);
		}
		if (auxiliaryTextureBuffer != IntPtr.Zero)
		{
			Native.clReleaseMemObject(auxiliaryTextureBuffer);
		}
		if (dummyTextureBuffer != IntPtr.Zero)
		{
			Native.clReleaseMemObject(dummyTextureBuffer);
		}
		if (renderKernel != IntPtr.Zero)
		{
			Native.clReleaseKernel(renderKernel);
		}
		if (kernel != IntPtr.Zero)
		{
			Native.clReleaseKernel(kernel);
		}
		if (program != IntPtr.Zero)
		{
			Native.clReleaseProgram(program);
		}
		if (queue != IntPtr.Zero)
		{
			Native.clReleaseCommandQueue(queue);
		}
		if (context != IntPtr.Zero)
		{
			Native.clReleaseContext(context);
		}
		kernel = (renderKernel = (program = (queue = (context = (dummyTextureBuffer = (backgroundTextureBuffer = (environmentTextureBuffer = (colorTextureBuffer = (luminosityTextureBuffer = (diffusionTextureBuffer = (roughnessTextureBuffer = (normalMapTextureBuffer = (reflectanceTextureBuffer = (displacementTextureBuffer = (auxiliaryTextureBuffer = IntPtr.Zero)))))))))))))));
		backgroundTextureKey = (environmentTextureKey = (colorTextureKey = (luminosityTextureKey = (diffusionTextureKey = (roughnessTextureKey = (normalMapTextureKey = (reflectanceTextureKey = (displacementTextureKey = (auxiliaryTextureKey = "")))))))));
	}

	private static void Check(int result, string operation)
	{
		if (result != 0)
		{
			throw new InvalidOperationException($"OpenCL {operation} failed: {result}. No silent CPU fallback.");
		}
	}

	private static void PackPolynomial(float[] d, OfficialFormulaParameters f)
	{
		PolynomialFormulaControls effectivePolynomial = f.EffectivePolynomial;
		Vector4d vector4d = effectivePolynomial.EffectiveMultiplier(f.Kind);
		Vector4d effectiveSquareWeights = effectivePolynomial.EffectiveSquareWeights;
		FormulaRotationControls effectiveRotation = effectivePolynomial.EffectiveRotation;
		double[] array = new double[31]
		{
			vector4d.X,
			vector4d.Y,
			vector4d.Z,
			vector4d.W,
			effectivePolynomial.Addition.X,
			effectivePolynomial.Addition.Y,
			effectivePolynomial.Addition.Z,
			effectivePolynomial.Addition.W,
			effectivePolynomial.DerivativeBlend,
			effectiveSquareWeights.X,
			effectiveSquareWeights.Y,
			effectiveSquareWeights.Z,
			effectiveSquareWeights.W,
			effectivePolynomial.ConstantMixX,
			effectivePolynomial.ConstantMixY,
			effectivePolynomial.AbsoluteEnabled ? 1 : 0,
			effectivePolynomial.AbsoluteX ? 1 : 0,
			effectivePolynomial.AbsoluteY ? 1 : 0,
			effectivePolynomial.AbsoluteZ ? 1 : 0,
			effectivePolynomial.AbsoluteW ? 1 : 0,
			effectivePolynomial.DerivativeScale,
			effectivePolynomial.DerivativeOffset,
			effectiveRotation.Enabled ? 1 : 0,
			effectiveRotation.Start,
			effectiveRotation.Stop,
			effectiveRotation.AnglesA.X,
			effectiveRotation.AnglesA.Y,
			effectiveRotation.AnglesA.Z,
			effectiveRotation.AnglesB.X,
			effectiveRotation.AnglesB.Y,
			effectiveRotation.AnglesB.Z
		};
		for (int i = 0; i < array.Length; i++)
		{
			d[37 + i] = (float)array[i];
		}
		double num = effectiveRotation.AnglesA.X * Math.PI / 180.0;
		double num2 = effectiveRotation.AnglesA.Y * Math.PI / 180.0;
		double num3 = effectiveRotation.AnglesA.Z * Math.PI / 180.0;
		double num4 = Math.Cos(num);
		double num5 = Math.Sin(num);
		double num6 = Math.Cos(num2);
		double num7 = Math.Sin(num2);
		double num8 = Math.Cos(num3);
		double num9 = Math.Sin(num3);
		double[] array2 = new double[9]
		{
			num8 * num6,
			num8 * num7 * num5 - num9 * num4,
			num8 * num7 * num4 + num9 * num5,
			num9 * num6,
			num9 * num7 * num5 + num8 * num4,
			num9 * num7 * num4 - num8 * num5,
			0.0 - num7,
			num6 * num5,
			num6 * num4
		};
		for (int j = 0; j < 9; j++)
		{
			d[68 + j] = (float)array2[j];
		}
	}

	public FormulaStepResult[] EvaluatePolynomialStep(IReadOnlyList<FormulaStepInput> points, OfficialFormulaParameters formula, int iteration = 0, Vector4d constantPoint = default(Vector4d))
	{
		formula.Validate();
		if (!formula.IsPolynomial)
		{
			throw new ArgumentException("Polynomial formula required.");
		}
		if (points.Count == 0)
		{
			return Array.Empty<FormulaStepResult>();
		}
		FieldGraph field = new FieldGraph(new OfficialFormulaFieldNode(formula, new IterationSettings()));
		float[] input = points.SelectMany((FormulaStepInput p) => new float[5]
		{
			(float)p.Z.X,
			(float)p.Z.Y,
			(float)p.Z.Z,
			(float)p.Z.W,
			(float)p.Derivative
		}).ToArray();
		float[] config = PackDeviceFieldGraph(field).Concat(new float[5]
		{
			iteration,
			(float)constantPoint.X,
			(float)constantPoint.Y,
			(float)constantPoint.Z,
			(float)constantPoint.W
		}).ToArray();
		float[] output = Execute("polynomial_probe", input, config, points.Count, points.Count * 5);
		return (from i in Enumerable.Range(0, points.Count)
			select new FormulaStepResult(new Vector4d(output[i * 5], output[i * 5 + 1], output[i * 5 + 2], output[i * 5 + 3]), output[i * 5 + 4])).ToArray();
	}

	public Vector4d[] EvaluatePolynomialTangent(IReadOnlyList<FormulaStepInput> points, OfficialFormulaParameters formula, int axis, int iteration = 0, Vector4d constantPoint = default(Vector4d), IterationSettings? settings = null)
	{
		if ((axis < 0 || axis > 2) ? true : false)
		{
			throw new ArgumentOutOfRangeException("axis");
		}
		formula.Validate();
		if (!formula.IsPolynomial)
		{
			throw new ArgumentException("Polynomial required.");
		}
		if (points.Count == 0)
		{
			return Array.Empty<Vector4d>();
		}
		if ((object)settings == null)
		{
			settings = new IterationSettings();
		}
		settings.Validate();
		float[] input = points.SelectMany((FormulaStepInput p) => new float[5]
		{
			(float)p.Z.X,
			(float)p.Z.Y,
			(float)p.Z.Z,
			(float)p.Z.W,
			(float)p.Derivative
		}).ToArray();
		float[] config = PackFieldGraph(new FieldGraph(new OfficialFormulaFieldNode(formula, settings))).Concat(new float[6]
		{
			iteration,
			(float)constantPoint.X,
			(float)constantPoint.Y,
			(float)constantPoint.Z,
			(float)constantPoint.W,
			axis
		}).ToArray();
		float[] output = Execute("polynomial_tangent_probe", input, config, points.Count, points.Count * 4);
		return (from i in Enumerable.Range(0, points.Count)
			select new Vector4d(output[i * 4], output[i * 4 + 1], output[i * 4 + 2], output[i * 4 + 3])).ToArray();
	}

	private static string PolynomialSource()
	{
		string text = "#define Q_UNUSED(x) (void)(x)\r\n#define M_PI_180_F (M_PI_F/180.0f)\r\ntypedef struct {float3 r0,r1,r2;} MhPolynomialMatrix;\r\nfloat4 Matrix33MulFloat4(MhPolynomialMatrix m,float4 z){return (float4)(dot(m.r0,z.xyz),dot(m.r1,z.xyz),dot(m.r2,z.xyz),z.w);}\r\ntypedef struct {\r\n    float4 constantMultiplier122,constantMultiplier1220,additionConstant000,additionConstant0000,offset1111,rotation44a,rotation44b;\r\n    float scaleA1,scale2,offsetA0,offsetB0;\r\n    int rotationEnabled,functionEnabledRFalse,startIterationsR,stopIterationsR,functionEnabledFalse;\r\n    int functionEnabledxFalse,functionEnabledyFalse,functionEnabledzFalse,functionEnabledwFalse;\r\n    int functionEnabledAxFalse,functionEnabledAyFalse,functionEnabledAzFalse,functionEnabledAwFalse;\r\n    MhPolynomialMatrix rotationMatrix;\r\n} MhPolynomialTransform;\r\ntypedef struct {float scale1,offset0;} MhPolynomialDE;\r\ntypedef struct {MhPolynomialTransform transformCommon;MhPolynomialDE analyticDE;} MhPolynomialFractalCl;";
		string[] array = new string[6] { "quaternion", "quaternion3d", "quaternion4d", "quaternion_cubic4d", "hypercomplex", "hypercomplex_v2" };
		foreach (string text2 in array)
		{
			using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Mandelhopper.Upstream." + text2 + ".cl");
			using StreamReader streamReader = new StreamReader(stream);
			text += streamReader.ReadToEnd().Replace("__constant sFractalCl *fractal", "__private MhPolynomialFractalCl *fractal");
		}
		return text + PolynomialDispatch;
	}

	public RenderFrame Render(MandelbulbField field, RayCamera camera, int width, int height, PreviewQuality? quality = null, BackgroundControls? background = null, FogControls? fog = null, MaterialControls? material = null, LightingControls? lighting = null, AmbientOcclusionControls? ambientOcclusion = null, EnvironmentControls? environment = null, SurfaceTextureControls? surfaceTextures = null, AuxiliaryLightingControls? auxiliaryLights = null, RenderEffectsControls? effects = null, CameraEffectsControls? cameraEffects = null, ColoringControls? coloring = null, CancellationToken cancellation = default(CancellationToken), int rowsPerDispatch = 8)
	{
		return RenderField(FieldGraphAdapter.FromLegacy(field), camera, width, height, quality, background, fog, material, lighting, ambientOcclusion, environment, surfaceTextures, auxiliaryLights, effects, cameraEffects, coloring, cancellation, rowsPerDispatch);
	}

	public RenderFrame RenderField(FieldGraph field, RayCamera camera, int width, int height, PreviewQuality? quality = null, BackgroundControls? background = null, FogControls? fog = null, MaterialControls? material = null, LightingControls? lighting = null, AmbientOcclusionControls? ambientOcclusion = null, EnvironmentControls? environment = null, SurfaceTextureControls? surfaceTextures = null, AuxiliaryLightingControls? auxiliaryLights = null, RenderEffectsControls? effects = null, CameraEffectsControls? cameraEffects = null, ColoringControls? coloring = null, CancellationToken cancellation = default(CancellationToken), int rowsPerDispatch = 8, Action<RenderFrame>? progress = null)
	{
        auxiliaryLights=ResolveRandomLights(field,auxiliaryLights,material,surfaceTextures,cancellation);
        TextureFractalizationControls.Ensure(field,material,surfaceTextures);
        FieldRepeatNode.EnsureRenderCompatibility(field,material,surfaceTextures);
        SceneMaterialControls.EnsureBindings(field,material,surfaceTextures);
        ProjectionLensControls.EnsureCompatibility(cameraEffects,material,lighting);MonteCarloControls.EnsureCompatibility(cameraEffects,material,lighting,quality?.PreviewSamplingBudget??0);MonteCarloControls.EnsureVolumeCompatibility(cameraEffects,fog,quality?.Interactive==true);
        if(cameraEffects?.Lens is{} nativeLens)quality=(quality??new PreviewQuality()) with{Lens=nativeLens};
        if(cameraEffects?.MonteCarlo is{Enabled:true,GlobalIllumination:{Enabled:true} officialGi})lighting=(lighting??new LightingControls()) with{GlobalIllumination=new GlobalIlluminationControls(true,1,officialGi.Bounces,1,officialGi.RadianceLimit){OfficialMonteCarlo=true,Volumetric=officialGi.Volumetric,UseReflectance=officialGi.UseReflectance}};
        bool wantGi=lighting?.GlobalIllumination is {Enabled:true}&&quality?.Interactive!=true;
        bool wantTransmission=MaterialControls.NeedsOptics(material);
        var officialIds=OfficialIds(field);
        bool wantVisible=WantsVisibleAuxiliary(auxiliaryLights);
        if(!wantTransmission&&!wantGi&&WantsAlignedLighting(officialIds,quality,fog,ambientOcclusion))return GetAlignedLighting(officialIds,HasExtendedExitPolicy(field),wantTransmission,wantGi,wantVisible,WantsHybridColor(coloring,material),field).RenderField(field,camera,width,height,quality,background,fog,material,lighting,ambientOcclusion,environment,surfaceTextures,auxiliaryLights,effects,cameraEffects,coloring,cancellation,rowsPerDispatch,progress);
        if(!hybridColorProgram&&NineHybridScene.Contains(field)&&WantsHybridColor(coloring,material))return GetHybridColorEngine(officialIds,HasExtendedExitPolicy(field),wantTransmission,wantGi,wantVisible).RenderField(field,camera,width,height,quality,background,fog,material,lighting,ambientOcclusion,environment,surfaceTextures,auxiliaryLights,effects,cameraEffects,coloring,cancellation,rowsPerDispatch,progress);
        if(wantVisible&&!visibleLightProgram)return GetVisibleEngine(officialIds,HasExtendedExitPolicy(field),wantTransmission,wantGi,NineHybridScene.Contains(field)).RenderField(field,camera,width,height,quality,background,fog,material,lighting,ambientOcclusion,environment,surfaceTextures,auxiliaryLights,effects,cameraEffects,coloring,cancellation,rowsPerDispatch,progress);
        if(officialIds.Length>0&&(!OfficialMatches(officialIds,HasExtendedExitPolicy(field))||transmissionProgram!=wantTransmission||giProgram!=wantGi))return GetOfficialEngine(officialIds,wantTransmission,wantGi,HasExtendedExitPolicy(field)).RenderField(field,camera,width,height,quality,background,fog,material,lighting,ambientOcclusion,environment,surfaceTextures,auxiliaryLights,effects,cameraEffects,coloring,cancellation,rowsPerDispatch,progress);
        if(!hybridColorProgram&&!visibleLightProgram&&!wantGi&&!wantTransmission&&TryNineAboxSource(field,out var fastSource,out int fastLayout))return NineAboxEngine(fastLayout).RenderField(fastSource,camera,width,height,quality,background,fog,material,lighting,ambientOcclusion,environment,surfaceTextures,auxiliaryLights,effects,cameraEffects,coloring,cancellation,rowsPerDispatch,progress);
        if(NineHybridScene.Contains(field)&&(!nineHybridProgram||transmissionProgram!=wantTransmission||giProgram!=wantGi))return GetNineEngine(wantTransmission,wantGi,field).RenderField(field,camera,width,height,quality,background,fog,material,lighting,ambientOcclusion,environment,surfaceTextures,auxiliaryLights,effects,cameraEffects,coloring,cancellation,rowsPerDispatch,progress);
        if(wantGi&&(!giProgram||transmissionProgram!=wantTransmission)) {
            lighting!.Validate();cancellation.ThrowIfCancellationRequested();
            var initialization=System.Diagnostics.Stopwatch.StartNew();bool created=giEngine is null||giEngine.TransmissionProgram!=wantTransmission;var gi=GetGiEngine(wantTransmission);double init=created?initialization.Elapsed.TotalMilliseconds:0;
            var rendered=gi.RenderField(field,camera,width,height,quality,background,fog,material,lighting,ambientOcclusion,environment,surfaceTextures,auxiliaryLights,effects,cameraEffects,coloring,cancellation,rowsPerDispatch,progress);
            return rendered with{GlobalIlluminationStatistics=rendered.GlobalIlluminationStatistics is{} g?g with{InitializationMilliseconds=init,ProgramBuildMilliseconds=gi.ProgramBuildMilliseconds,ProgramWaitMilliseconds=gi.ProgramWaitMilliseconds,ProgramCache=gi.ProgramCacheDescription}:null};
        }
        if(!transmissionProgram && MaterialControls.NeedsOptics(material)) {
            material.Validate(); cancellation.ThrowIfCancellationRequested();
            int layout=TransmissionLayout(field);
            if(transmissionEngine is not null&&transmissionEngine.AboxProgramLayout!=layout){transmissionEngine.Dispose();transmissionEngine=null;}
            transmissionEngine ??= CreateChild(()=>new OpenClMandelbulb(Device,initializationProgress,false,false,layout>=0,layout,true));
            return transmissionEngine.RenderField(field,camera,width,height,quality,background,fog,material,lighting,ambientOcclusion,environment,surfaceTextures,auxiliaryLights,effects,cameraEffects,coloring,cancellation,rowsPerDispatch,progress);
        }
        if(quality?.Interactive==true&&OpticalTextureControls.Active(material))material=OpticalTextureControls.ForMotion(material!);
        // Motion is an explicit low-cost approximation; saved material settings remain immutable.
        if(quality?.Interactive==true && MaterialControls.NeedsOptics(material) && material?.Transmission is {} movingTransmission){
            quality=quality with{HitRefinementSteps=Math.Min(quality.HitRefinementSteps,4),FastVolumetricFog=true};
            material=material.SceneMaterials?.Entries.Length>0?SceneMaterialControls.MotionReflections(material):material with{Transmission=InteriorMediumControls.ForMotion(movingTransmission) with{Quality=1,MaximumInterfaces=2,InteriorSteps=Math.Min(movingTransmission.InteriorSteps,256)}};
            lighting=(lighting??new LightingControls()) with{CastShadows=false};
            ambientOcclusion=(ambientOcclusion??new AmbientOcclusionControls()) with{Mode=AmbientOcclusionMode.Fast,Quality=3};
            auxiliaryLights=new AuxiliaryLightingControls((auxiliaryLights??new AuxiliaryLightingControls()).Lights.Select(l=>l with{CastShadows=false}).ToArray());
            cameraEffects=(cameraEffects??new CameraEffectsControls()) with{AntiAliasing=new AntiAliasingControls(),DepthOfField=new DepthOfFieldControls()};
        }
        ValidateProgramFamily(field);
		if ((object)quality == null)
		{
			quality = new PreviewQuality();
		}
		if ((object)background == null)
		{
			background = BackgroundControls.Default;
		}
		if ((object)fog == null)
		{
			fog = FogControls.Default;
		}
		if ((object)material == null)
		{
			material = new MaterialControls();
		}
		if ((object)lighting == null)
		{
			lighting = new LightingControls();
		}
		if ((object)ambientOcclusion == null)
		{
			ambientOcclusion = new AmbientOcclusionControls();
		}
		if ((object)environment == null)
		{
			environment = new EnvironmentControls();
		}
		if ((object)surfaceTextures == null)
		{
			surfaceTextures = new SurfaceTextureControls();
		}
		if (auxiliaryLights == null)
		{
			auxiliaryLights = new AuxiliaryLightingControls();
		}
		if ((object)effects == null)
		{
			effects = new RenderEffectsControls();
		}
		if ((object)cameraEffects == null)
		{
			cameraEffects = new CameraEffectsControls();
		}
		if (coloring == null)
		{
			coloring = new ColoringControls();
		}
		cameraEffects.Validate();
        quality=quality with{OfficialPixelOrigin=cameraEffects.OfficialPixelOrigin};
		coloring.Validate();
		StereoControls effectiveStereo = cameraEffects.EffectiveStereo;bool nativeStereo=effectiveStereo.Enabled&&effectiveStereo.OfficialRays;
        int workPasses=cameraEffects.EffectiveAntiAliasing.Enabled?OfficialAaOffsets(cameraEffects.EffectiveAntiAliasing.OpenClDepth).Count:1;
        if(MaterialControls.NeedsOptics(material)&&material.Transmission is{Quality:2} workTransmission&&workTransmission.EffectiveSampling.Enabled&&!quality.Interactive)workPasses=workTransmission.EffectiveSampling.EffectiveMaximumSamples;
        if(cameraEffects.MonteCarlo is{Enabled:true} primaryWork)workPasses=quality.Interactive?1:UnifiedSamplingPlan.Create(primaryWork,material,quality.PreviewSamplingBudget).Primary.MaximumSamples;
        using var renderWork=RenderWorkProgress.Begin(checked((long)width*height*workPasses*(effectiveStereo.Enabled&&!(effectiveStereo.UseViewportSplit&&(effectiveStereo.Mode==StereoMode.LeftRight||effectiveStereo.Mode==StereoMode.TopBottom))?2:1)));

		if (!effectiveStereo.Enabled)
		{
			return Eye(camera, width, height);
		}
        var stereoPlan=StereoRenderPlan.Create(camera,width,height,effectiveStereo);
        RenderFrame left=Eye(stereoPlan.Left.Camera,stereoPlan.Left.Width,stereoPlan.Left.Height,0);
        RenderFrame right=Eye(stereoPlan.Right.Camera,stereoPlan.Right.Width,stereoPlan.Right.Height,1);
		return ComposeStereo(left, right, effectiveStereo.Mode);
		RenderFrame Eye(RayCamera eyeCamera, int num8, int num9,int eyeIndex=-1)
		{
            var eyeQuality=nativeStereo?quality with{StereoEye=new StereoEyeSample(eyeIndex,effectiveStereo.EyeDistance,effectiveStereo.InfiniteCorrection,effectiveStereo.SwapEyes)}:quality;
			RenderFrame Orient(RenderFrame frame)=>cameraEffects.LegacyVerticalFlip?RenderFrameOrientation.FlipVertical(frame):frame;
            Action<RenderFrame>? eyeProgress=progress is null||nativeStereo?null:frame=>progress(Orient(frame));
            AntiAliasingControls effectiveAntiAliasing = cameraEffects.EffectiveAntiAliasing;
			RenderFrame renderFrame;
            if(cameraEffects.MonteCarlo is{Enabled:true}){renderFrame=eyeQuality.Interactive?RenderSingle(field,eyeCamera,num8,num9,eyeQuality with{MonteCarloRay=null},background,fog,material,lighting,ambientOcclusion,environment,surfaceTextures,auxiliaryLights,effects,coloring,cancellation,rowsPerDispatch):RenderPrimaryMonteCarlo(field,eyeCamera,num8,num9,eyeQuality,background,fog,material,lighting,ambientOcclusion,environment,surfaceTextures,auxiliaryLights,effects,coloring,cameraEffects,cancellation,rowsPerDispatch,eyeProgress);}
            else if(MaterialControls.NeedsOptics(material) && material.Transmission is {Quality:2} transmission && transmission.EffectiveSampling.Enabled && !eyeQuality.Interactive){
                renderFrame=RenderProgressive(field,eyeCamera,num8,num9,eyeQuality,background,fog,material,lighting,ambientOcclusion,environment,surfaceTextures,auxiliaryLights,effects,coloring,cancellation,rowsPerDispatch,transmission.EffectiveSampling,eyeProgress);
            }
            else if (!effectiveAntiAliasing.Enabled)
			{
				renderFrame = RenderSingle(field, eyeCamera, num8, num9, eyeQuality, background, fog, material, lighting, ambientOcclusion, environment, surfaceTextures, auxiliaryLights, effects, coloring, cancellation, rowsPerDispatch);
			}
			else
			{
				List<(double X, double Y)> list = OfficialAaOffsets(effectiveAntiAliasing.OpenClDepth);
				List<RenderFrame> list2 = new List<RenderFrame>(list.Count);
                bool[]? aaActivePixels=null;bool[]? aaActiveRows=null;
				foreach (var item in list)
				{
					cancellation.ThrowIfCancellationRequested();
					double num10 = (eyeCamera.RightExtent - eyeCamera.Left) / (double)num8 * item.X;
					double num11 = (eyeCamera.Top - eyeCamera.Bottom) / (double)num9 * item.Y;
					RayCamera camera3 = eyeCamera with
					{
						Left = eyeCamera.Left + num10,
						RightExtent = eyeCamera.RightExtent + num10,
						Bottom = eyeCamera.Bottom + num11,
						Top = eyeCamera.Top + num11
					};
					if(effectiveAntiAliasing.Adaptive&&list2.Count==5&&list.Count>5&&ambientOcclusion.Mode!=AmbientOcclusionMode.ScreenSpace&&!effects.EffectiveHdrBlur.Enabled&&!effects.EffectiveChromaticAberration.Enabled){aaActivePixels=AdaptiveAaActivePixels(list2,list.Count);aaActiveRows=Enumerable.Range(0,num9).Select(y=>Enumerable.Range(y*num8,num8).Any(i=>aaActivePixels[i])).ToArray();}
                    list2.Add(RenderSingle(field, camera3, num8, num9, eyeQuality, background, fog, material, lighting, ambientOcclusion, environment, surfaceTextures, auxiliaryLights, effects, coloring, cancellation, rowsPerDispatch,activeRows:aaActiveRows,activePixels:aaActivePixels));
                    if(progress is not null && list2.Count<list.Count && !cameraEffects.EffectiveDepthOfField.Enabled && !cameraEffects.EffectiveStereo.Enabled)
                        eyeProgress!(CombineAa(list2,effectiveAntiAliasing.Adaptive) with{ProgressStage=$"AA {list2.Count}/{list.Count}; refinement continues"});
				}
				renderFrame = CombineAa(list2, effectiveAntiAliasing.Adaptive);
			}
			DepthOfFieldControls effectiveDepthOfField = cameraEffects.EffectiveDepthOfField;
			if (!effectiveDepthOfField.Enabled||cameraEffects.MonteCarlo is{Enabled:true})
			{
				return Orient(renderFrame);
			}
			return Orient(ApplyDepthOfField(renderFrame, effectiveDepthOfField));
		}
	}

	private RenderFrame RenderSingle(FieldGraph field, RayCamera camera, int width, int height, PreviewQuality? quality = null, BackgroundControls? background = null, FogControls? fog = null, MaterialControls? material = null, LightingControls? lighting = null, AmbientOcclusionControls? ambientOcclusion = null, EnvironmentControls? environment = null, SurfaceTextureControls? surfaceTextures = null, AuxiliaryLightingControls? auxiliaryLights = null, RenderEffectsControls? effects = null, ColoringControls? coloring = null, CancellationToken cancellation = default(CancellationToken), int rowsPerDispatch = 8, bool[]? activeRows = null, bool[]? activePixels = null, int firstRow = 0, int rowCount = 0, bool captureAoSurface = false)
	{
        if(!stereoProgram&&quality?.StereoEye is not null){cancellation.ThrowIfCancellationRequested();return GetStereoEngine().RenderSingle(field,camera,width,height,quality,background,fog,material,lighting,ambientOcclusion,environment,surfaceTextures,auxiliaryLights,effects,coloring,cancellation,rowsPerDispatch,activeRows,activePixels,firstRow,rowCount,captureAoSurface);}
        if(!cameraDispersionProgram&&quality?.MonteCarloRay?.EffectiveCameraDispersion.Enabled==true){cancellation.ThrowIfCancellationRequested();return GetCameraDispersionEngine().RenderSingle(field,camera,width,height,quality,background,fog,material,lighting,ambientOcclusion,environment,surfaceTextures,auxiliaryLights,effects,coloring,cancellation,rowsPerDispatch,activeRows,activePixels,firstRow,rowCount,captureAoSurface);}
        if(!iridescenceProgram&&WantsIridescence(material)){cancellation.ThrowIfCancellationRequested();return GetIridescenceEngine().RenderSingle(field,camera,width,height,quality,background,fog,material,lighting,ambientOcclusion,environment,surfaceTextures,auxiliaryLights,effects,coloring,cancellation,rowsPerDispatch,activeRows,activePixels,firstRow,rowCount,captureAoSurface);}
        FieldDistanceModes.EnsureRenderCompatibility(field,material);
        if(quality?.Precision?.MinimumViewDistance is >1e-15)field=CameraDistanceFieldNode.Apply(field,camera.Eye,quality.Precision.MinimumViewDistance);
        SceneMaterialControls.EnsureBindings(field,material,surfaceTextures);
        FieldSeedRepeat.EnsureRenderCompatibility(field,new CapturePreset(Material:material,Texture:surfaceTextures));
        if(!volumeLightingProgram&&WantsVolumeLighting(fog,lighting,auxiliaryLights,quality.MonteCarloRay?.FogIllumination==true,quality.Interactive)){cancellation.ThrowIfCancellationRequested();return GetVolumeLightingEngine(quality.MonteCarloRay?.FogIllumination==true).RenderSingle(field,camera,width,height,quality,background,fog,material,lighting,ambientOcclusion,environment,surfaceTextures,auxiliaryLights,effects,coloring,cancellation,rowsPerDispatch,activeRows,activePixels,firstRow,rowCount,captureAoSurface);}
        if(!spatialControlsProgram&&(WantsSpatialControls(field)||quality?.Lens is not null||quality?.MonteCarloRay is not null||material?.SceneMaterials?.Entries.Length>0||HasOpticalPerlin(material)||HasOpticalReflectancePerlin(material)||InteriorMediumControls.IsActive(material)||TextureFractalizationControls.IsActive(material,surfaceTextures))){cancellation.ThrowIfCancellationRequested();return GetSpatialControlsEngine().RenderSingle(field,camera,width,height,quality,background,fog,material,lighting,ambientOcclusion,environment,surfaceTextures,auxiliaryLights,effects,coloring,cancellation,rowsPerDispatch,activeRows,activePixels,firstRow,rowCount,captureAoSurface);}
        if(!linearDeOffsetProgram&&WantsLinearDeOffset(field)){cancellation.ThrowIfCancellationRequested();return GetLinearDeOffsetEngine().RenderSingle(field,camera,width,height,quality,background,fog,material,lighting,ambientOcclusion,environment,surfaceTextures,auxiliaryLights,effects,coloring,cancellation,rowsPerDispatch,activeRows,activePixels,firstRow,rowCount,captureAoSurface);}
        if(!deltaPrecisionProgram&&WantsDeltaPrecision(field,quality?.PolynomialDistanceMethod??PolynomialDistanceMethod.OrbitJacobian)){cancellation.ThrowIfCancellationRequested();return GetDeltaPrecisionEngine().RenderSingle(field,camera,width,height,quality,background,fog,material,lighting,ambientOcclusion,environment,surfaceTextures,auxiliaryLights,effects,coloring,cancellation,rowsPerDispatch,activeRows,activePixels,firstRow,rowCount,captureAoSurface);}
        if(!coloredReflectionProgram&&WantsColoredReflection(material,coloring)){cancellation.ThrowIfCancellationRequested();return GetColoredReflectionEngine().RenderSingle(field,camera,width,height,quality,background,fog,material,lighting,ambientOcclusion,environment,surfaceTextures,auxiliaryLights,effects,coloring,cancellation,rowsPerDispatch,activeRows,activePixels,firstRow,rowCount,captureAoSurface);}
        if(!fieldLimitsProgram&&field.Root is FieldLimitNode){cancellation.ThrowIfCancellationRequested();return GetFieldLimitsEngine().RenderSingle(field,camera,width,height,quality,background,fog,material,lighting,ambientOcclusion,environment,surfaceTextures,auxiliaryLights,effects,coloring,cancellation,rowsPerDispatch,activeRows,activePixels,firstRow,rowCount,captureAoSurface);}
        if(!extendedVisibleProgram&&WantsExtendedVisible(auxiliaryLights)){
            cancellation.ThrowIfCancellationRequested();
            return GetExtendedVisibleEngine().RenderSingle(field,camera,width,height,quality,background,fog,material,lighting,ambientOcclusion,environment,surfaceTextures,auxiliaryLights,effects,coloring,cancellation,rowsPerDispatch,activeRows,activePixels,firstRow,rowCount,captureAoSurface);
        }
        if(!fogSamplingProgram&&fog is not null&&(fog.EffectiveIteration.Enabled&&fog.EffectiveIteration.HasCollapsedColorInterval||quality?.FastVolumetricFog!=true&&(fog.EffectiveIteration.Enabled||fog.LightingSampleStride>1&&(fog.Basic.Enabled||fog.Distance.Enabled||fog.EffectiveClouds.EffectiveField.Enabled)))){
            cancellation.ThrowIfCancellationRequested();
            return GetFogSamplingEngine().RenderSingle(field,camera,width,height,quality,background,fog,material,lighting,ambientOcclusion,environment,surfaceTextures,auxiliaryLights,effects,coloring,cancellation,rowsPerDispatch,activeRows,activePixels,firstRow,rowCount,captureAoSurface);
        }
        // Spatial optical/GI programs can omit unused displacement and texture-orbit evaluation.
        if((transmissionProgram||giProgram)&&spatialControlsProgram&&textureGeometry==CompositeTextureGeometry.General
            &&surfaceTextures?.DisplacementEnabled!=true
            &&!TextureFractalizationControls.IsActive(material,surfaceTextures)
            &&material?.SceneMaterials?.Entries.Any(e=>TextureFractalizationControls.IsActive(e.Material))!=true){
            var geometry=SceneMaterialControls.UsesObjectDisplacement(material)?CompositeTextureGeometry.ObjectDisplacement:
                material is null||!SceneMaterialControls.HasDisplacement(material)?CompositeTextureGeometry.NoDisplacement:CompositeTextureGeometry.General;
            if(geometry!=CompositeTextureGeometry.General){
                cancellation.ThrowIfCancellationRequested();
                return GetCompositeTextureEngine(geometry).RenderSingle(field,camera,width,height,quality,background,fog,material,lighting,ambientOcclusion,environment,surfaceTextures,auxiliaryLights,effects,coloring,cancellation,rowsPerDispatch,activeRows,activePixels,firstRow,rowCount,captureAoSurface);
            }
        }
        cancellation.ThrowIfCancellationRequested();EnsureGpuProgram();
        if(giProgram&&lighting?.GlobalIllumination is{Enabled:true}&&quality?.Interactive!=true)rowsPerDispatch=1;
        if(rowCount>0&&!captureAoSurface&&ambientOcclusion is {Enabled:true,Mode:AmbientOcclusionMode.ScreenSpace} screenAo)
        {
            return ScreenSpaceAoRegion(camera,screenAo,width,height,firstRow,rowCount,
                (row,count)=>RenderSingle(field,camera,width,height,quality,background,fog,material,lighting,ambientOcclusion,
                    environment,surfaceTextures,auxiliaryLights,effects,coloring,cancellation,rowsPerDispatch,
                    firstRow:row,rowCount:count,captureAoSurface:true),cancellation);
        }
        bool strip=rowCount>0;int outputHeight=strip?rowCount:height;
        if(firstRow<0||firstRow>height-outputHeight||outputHeight<1||(strip&&(activeRows is not null||activePixels is not null)))throw new ArgumentException("Invalid strip range/masks.");
		if ((object)quality == null)
		{
			quality = new PreviewQuality();
		}
		if ((object)background == null)
		{
			background = BackgroundControls.Default;
		}
		if ((object)fog == null)
		{
			fog = FogControls.Default;
		}
		if ((object)material == null)
		{
			material = new MaterialControls();
		}
		if ((object)lighting == null)
		{
			lighting = new LightingControls();
		}
		if ((object)ambientOcclusion == null)
		{
			ambientOcclusion = new AmbientOcclusionControls();
		}
		if ((object)environment == null)
		{
			environment = new EnvironmentControls();
		}
		if ((object)surfaceTextures == null)
		{
			surfaceTextures = new SurfaceTextureControls();
		}
		if (auxiliaryLights == null)
		{
			auxiliaryLights = new AuxiliaryLightingControls();
		}
		if ((object)effects == null)
		{
			effects = new RenderEffectsControls();
		}
		if (coloring == null)
		{
			coloring = new ColoringControls();
		}
		field.Validate();
		camera.Validate();
		quality.Validate();
		background.Validate();
		fog.Validate();
		material.Validate();
		lighting.Validate();
		ambientOcclusion.Validate();
		environment.Validate();
		surfaceTextures.Validate();
		auxiliaryLights.Validate();
		effects.Validate();
		coloring.Validate();
		SurfaceTextureControls surfaceTextureControls = surfaceTextures;
		surfaceTextures = ResolveTextures(surfaceTextureControls, material);
		if (width < 1 || height < 1 || (!strip && (long)width * height > 16777216) || (strip && ((long)width * outputHeight > 262144 || width>32768 || height>32768)))
		{
			throw new ArgumentOutOfRangeException("width", "Development renderer limit: 16M pixels.");
		}
		if ((rowsPerDispatch < 1 || rowsPerDispatch > 128) ? true : false)
		{
			throw new ArgumentOutOfRangeException("rowsPerDispatch");
		}
		bool opaqueWorldNormals=spatialControlsProgram&&!transmissionProgram&&!giProgram;int renderStride=(transmissionProgram?21:opaqueWorldNormals?14:11)+(giProgram?3:0)+(spatialControlsProgram&&giProgram&&!transmissionProgram?3:0);
        float[] array = new float[checked(width * outputHeight * renderStride)];
		Vector4d vector4d = lighting.ResolveDirection(camera);
		float[] array2 = PrepareAoVectors(ambientOcclusion);
		int width2;
		int height2;
		nint backgroundTexture = BackgroundTextureBuffer(background, out width2, out height2);
		int width3;
		int height3;
		nint environmentTexture = EnvironmentTextureBuffer(environment, out width3, out height3);
		int width4;
		int height4;
		nint colorTexture = ColorTextureBuffer(surfaceTextures, out width4, out height4);
		int width5;
		int height5;
		nint luminosityTexture = LuminosityTextureBuffer(surfaceTextures, out width5, out height5);
		int width6;
		int height6;
		nint diffusionTexture = DiffusionTextureBuffer(surfaceTextures, out width6, out height6);
		int width7;
		int height7;
		nint roughnessTexture = RoughnessTextureBuffer(surfaceTextures, out width7, out height7);
		int width8;
		int height8;
		nint normalMapTexture = NormalMapTextureBuffer(surfaceTextures, out width8, out height8);
		int width9;
		int height9;
		nint reflectanceTexture = ReflectanceTextureBuffer(surfaceTextures, out width9, out height9);
		int width10;
		int height10;
		nint displacementTexture = DisplacementTextureBuffer(surfaceTextures, out width10, out height10);
		(int, int, int)[] maps;
		nint auxiliaryTexture = AuxiliaryTextureBuffer(auxiliaryLights, out maps);
        SceneTextureMap[][]? opticalMaps=null;if(transmissionProgram){var opticalAtlas=OpticalTextureAtlas(material,surfaceTextureControls,out opticalMaps);if(opticalAtlas!=0)reflectanceTexture=opticalAtlas;}
        SurfaceTextureControls[]? sceneTextures=null;SceneTextureMap[][]? sceneMaps=null;
        var materialList=(material.SceneMaterials?.Entries.Select(e=>e.Material)??Enumerable.Empty<MaterialControls>()).Prepend(material).ToArray();
        bool textureOrbit=materialList.Any(m=>TextureFractalizationControls.IsActive(m,ReferenceEquals(m,material)?surfaceTextureControls:null));
        bool objectTextureContext=materialList.Length>1||textureOrbit&&field.Root.PostOrder().Any(n=>n is BooleanFieldNode or PrimitiveFieldNode);
        bool objectDisplacement=objectTextureContext&&(surfaceTextures.DisplacementEnabled||materialList.Any(SceneMaterialControls.HasDisplacement));
        if(objectTextureContext){
         sceneTextures=materialList.Select(m=>ResolveTextures(surfaceTextureControls,m)).ToArray();sceneMaps=new SceneTextureMap[7][];
         colorTexture=SceneTextureAtlas(0,sceneTextures,out sceneMaps[0]);luminosityTexture=SceneTextureAtlas(1,sceneTextures,out sceneMaps[1]);diffusionTexture=SceneTextureAtlas(2,sceneTextures,out sceneMaps[2]);roughnessTexture=SceneTextureAtlas(3,sceneTextures,out sceneMaps[3]);normalMapTexture=SceneTextureAtlas(4,sceneTextures,out sceneMaps[4]);var sceneReflectance=SceneTextureAtlas(5,sceneTextures,out sceneMaps[5]);if(opticalMaps is null)reflectanceTexture=sceneReflectance;displacementTexture=SceneTextureAtlas(6,sceneTextures,out sceneMaps[6]);
        }

		List<float> list = new List<float> { auxiliaryLights.Lights.Length };
		for (int i = 0; i < auxiliaryLights.Lights.Length; i++)
		{
			AuxiliaryLightControls auxiliaryLightControls = auxiliaryLights.Lights[i];
			(Vector4d, Vector4d, Vector4d, Vector4d, Vector4d) tuple = auxiliaryLightControls.Resolve(camera);
			(int, int, int) tuple2 = maps[i];
			list.AddRange(new _003C_003Ez__ReadOnlyArray<float>(new float[35]
			{
				auxiliaryLightControls.Enabled ? 1 : 0,
				(float)auxiliaryLightControls.Type,
				(float)tuple.Item1.X,
				(float)tuple.Item1.Y,
				(float)tuple.Item1.Z,
				(float)tuple.Item2.X,
				(float)tuple.Item2.Y,
				(float)tuple.Item2.Z,
				(float)tuple.Item3.X,
				(float)tuple.Item3.Y,
				(float)tuple.Item3.Z,
				(float)tuple.Item4.X,
				(float)tuple.Item4.Y,
				(float)tuple.Item4.Z,
				(float)tuple.Item5.X,
				(float)tuple.Item5.Y,
				(float)tuple.Item5.Z,
				(float)auxiliaryLightControls.EffectiveColor.X,
				(float)auxiliaryLightControls.EffectiveColor.Y,
				(float)auxiliaryLightControls.EffectiveColor.Z,
				(float)auxiliaryLightControls.Intensity,
				(float)auxiliaryLightControls.Decay,
				(float)Math.Sin(auxiliaryLightControls.ConeAngleDegrees * Math.PI / 180.0),
				(float)Math.Sin((auxiliaryLightControls.ConeAngleDegrees + auxiliaryLightControls.ConeSoftAngleDegrees) * Math.PI / 180.0),
				(float)auxiliaryLightControls.Size,
				auxiliaryLightControls.CastShadows ? 1 : 0,
				(float)(auxiliaryLightControls.SoftShadowConeDegrees * Math.PI / 180.0),
				tuple2.Item1,
				tuple2.Item2,
				tuple2.Item3,
				auxiliaryLightControls.RepeatTexture ? 1 : 0,
				(float)(Math.Tan(auxiliaryLightControls.ProjectionHorizontalAngleDegrees * Math.PI / 360.0) * 2.0),
				(float)(Math.Tan(auxiliaryLightControls.ProjectionVerticalAngleDegrees * Math.PI / 360.0) * 2.0),
				auxiliaryLightControls.Penetrating ? 1 : 0,
				auxiliaryLightControls.BeamSamples
			}));
		}
		float[] camera2 = new float[18]
		{
			(float)camera.Eye.X,
			(float)camera.Eye.Y,
			(float)camera.Eye.Z,
			(float)camera.Forward.X,
			(float)camera.Forward.Y,
			(float)camera.Forward.Z,
			(float)camera.Up.X,
			(float)camera.Up.Y,
			(float)camera.Up.Z,
			(float)camera.Right.X,
			(float)camera.Right.Y,
			(float)camera.Right.Z,
			(float)camera.Near,
			(float)camera.Left,
			(float)camera.RightExtent,
			(float)camera.Bottom,
			(float)camera.Top,
			camera.Perspective ? 1 : 0
		};
        // Read-only global camera payload: explicit march policy and lossless long
        // palettes. Keep legacy constant graph/config budgets and 131-word slots.
        if(quality.Lens is{} rayLens){var lensCamera=rayLens.PackCamera(camera,width,height);Array.Copy(lensCamera,0,camera2,12,6);}
        var precision = quality.Precision ?? new RayMarchPrecisionControls();
        var cameraPayload = new List<float>(camera2);
        cameraPayload.AddRange(new float[]{precision.ConstantThreshold?1:0,(float)precision.Threshold,precision.Advanced?1:0,(float)precision.DetailMinimum,(float)precision.DetailMaximum,(float)precision.AbsoluteMinimumStep,(float)precision.AbsoluteMaximumStep,(float)precision.RelativeMinimumStep,(float)precision.RelativeMaximumStep});
        if(visibleLightProgram||fogSamplingProgram||spatialControlsProgram)cameraPayload.Add(0);if(fogSamplingProgram||spatialControlsProgram)cameraPayload.Add(fogSamplingProgram?fog.LightingSampleStride:1);if(spatialControlsProgram){cameraPayload.Add(0);cameraPayload.Add(0);if(volumeLightingProgram||iridescenceProgram||stereoProgram)cameraPayload.Add(0);if(iridescenceProgram||stereoProgram)cameraPayload.Add(0);if(stereoProgram)cameraPayload.Add(0);} // word27 is a feature-local pointer; old payload stays exact.
        if(effects.EffectiveGlow.Enabled){while(cameraPayload.Count<=SimpleGlowShaderSource.CameraFlag)cameraPayload.Add(0);cameraPayload[SimpleGlowShaderSource.CameraFlag]=SimpleGlowShaderSource.UsesSimple(fog,lighting,auxiliaryLights)?1:0;}
        // Settled perspective .fract samples use the official raster origin. MC already offsets its sample lattice.
        while(cameraPayload.Count<=37)cameraPayload.Add(0);
        cameraPayload[36]=quality.OfficialPrimaryStepJitter&&!quality.Interactive?1:0;
        cameraPayload[37]=quality.OfficialPixelOrigin&&!quality.Interactive&&quality.MonteCarloRay is null&&quality.Lens is null&&camera.Perspective?0:0.5f;
        var packedColoring=PackColoring(coloring,material,environment,cameraPayload);if(!hybridColorProgram)for(int ci=0;ci<6;ci++)if(packedColoring[ci*131+76]<0)packedColoring[ci*131+76]=0;
        if(visibleLightProgram){cameraPayload[27]=cameraPayload.Count;cameraPayload.AddRange(auxiliaryLights.Lights.Select(l=>(float)l.Visibility));cameraPayload.AddRange(auxiliaryLights.Lights.Select(l=>(float)l.ContourSharpness));}
        if(spatialControlsProgram&&quality.MonteCarloRay is{} mcRay){cameraPayload[29]=cameraPayload.Count;cameraPayload.AddRange(new float[]{mcRay.Index,mcRay.Seed,mcRay.DepthOfField?1:0,(float)mcRay.Radius,(float)mcRay.Focus,mcRay.SoftShadows?1:0});if(cameraDispersionProgram){var ca=mcRay.EffectiveCameraDispersion;cameraPayload.AddRange(new[]{ca.Enabled?1f:0f,(float)ca.DispersionGain,(float)ca.CameraDispersion});}if(giProgram&&lighting.GlobalIllumination is{OfficialMonteCarlo:true,UseReflectance:true}){if(!cameraDispersionProgram)cameraPayload.AddRange(new float[3]);cameraPayload.Add(cameraPayload.Count+1);foreach(var m in (material.SceneMaterials?.Entries.Select(e=>e.Material)??Enumerable.Empty<MaterialControls>()).Prepend(material)){var tint=m.EffectiveReflectionColor;cameraPayload.AddRange(new[]{(float)tint.X,(float)tint.Y,(float)tint.Z});}}}
        if(stereoProgram&&quality.StereoEye is{} stereoEye){stereoEye.Validate();cameraPayload[33]=cameraPayload.Count;cameraPayload.AddRange(new[]{(float)stereoEye.Eye,(float)stereoEye.Distance,(float)stereoEye.Correction,stereoEye.SwapEyes?1f:0f});}
        var sceneTable=material.SceneMaterials;var sceneEntries=sceneTable?.Entries??Array.Empty<SceneMaterialEntry>();var sceneColors=new List<float[]>();
        if(sceneEntries.Length>0||spatialControlsProgram&&coloredReflectionProgram){if(!spatialControlsProgram)throw new InvalidOperationException("Object material table requires spatial renderer.");cameraPayload[30]=cameraPayload.Count;cameraPayload.Add(sceneEntries.Length);cameraPayload.Add(sceneTable?.BaseId??1);foreach(var entry in sceneEntries){cameraPayload.Add(entry.Id);cameraPayload.Add(0);}if(coloredReflectionProgram)foreach(var objectMaterial in sceneEntries.Select(e=>e.Material).Prepend(material)){var tint=objectMaterial.EffectiveReflectionColor;cameraPayload.AddRange(new[]{(float)tint.X,(float)tint.Y,(float)tint.Z});}foreach(var entry in sceneEntries){var pc=PackColoring(entry.Coloring??coloring,entry.Material,environment,cameraPayload);if(!hybridColorProgram)for(int ci=0;ci<6;ci++)if(pc[ci*131+76]<0)pc[ci*131+76]=0;sceneColors.Add(pc);}}
        bool hasOpticalPerlin=!quality.Interactive&&HasOpticalPerlin(material);
        bool hasTransparencyGradient=!quality.Interactive&&(TransparencyGradientPacking.Active(material,coloring)||sceneEntries.Any(e=>TransparencyGradientPacking.Active(e.Material,e.Coloring??coloring)));
        if(hasTransparencyGradient){var materials=sceneEntries.Select(e=>e.Material).Prepend(material).ToArray();if(materials.Any(m=>m.Transmission is{Transparency:>0,Quality:not 2}))throw new NotSupportedException("Transparency gradients require Q2 optical surface blending.");}
        var transparencyColors=hasTransparencyGradient?sceneEntries.Select(e=>(e.Material,e.Coloring??coloring)).Prepend((material,coloring)).Select(e=>PackColoringRange(e.Item2,e.Item1,environment,cameraPayload,6,1)).ToArray():Array.Empty<float[]>();
        if(!hybridColorProgram)foreach(var gradient in transparencyColors)if(gradient[76]<0)gradient[76]=0;

        if(volumeLightingProgram&&WantsVolumeLighting(fog,lighting,auxiliaryLights,quality.MonteCarloRay?.FogIllumination==true,quality.Interactive))PackVolumeLighting(cameraPayload,fog,lighting,auxiliaryLights,quality.MonteCarloRay?.FogIllumination==true);
        if(iridescenceProgram)PackIridescence(cameraPayload,material);
        camera2=cameraPayload.ToArray();
        int tileFrame=RenderTileProgress.BeginFrame();bool publishTiles=RenderTileProgress.WantsFrame(tileFrame)&&firstRow==0&&outputHeight==height;
        // GI starts from its single-row dispatch (CL_OUT_OF_RESOURCES guard above) and only grows while a batch stays under the budget.
        bool adaptiveRows=quality.AdaptiveDispatchMilliseconds>0&&!quality.Interactive;
        var pacer=new GpuPacer(Device);
        var rowSchedule=new DispatchRowSchedule(firstRow,outputHeight,rowsPerDispatch,publishTiles,adaptiveRows?quality.AdaptiveDispatchMilliseconds:0);
        foreach(var (j,num) in rowSchedule.Batches())
        {
			cancellation.ThrowIfCancellationRequested();
            var dispatchClock=Stopwatch.StartNew();
            int materialGraphStart=0;
            float[] BuildConstants(MaterialControls selectedMaterial,float[] selectedColoring,int materialIndex=0){var config=Pack(field).Concat(new float[132]
			{
				width,
				height,
				j,
				quality.MaximumSteps,
				(float)quality.MaximumDistance,
				(float)quality.DetailLevel,
				(float)quality.DeFactor,
				(float)quality.Smoothness,
				fog.Basic.CastShadows ? 1 : 0,
				fog.Distance.CastShadows ? 1 : 0,
				(float)fog.EffectiveIteration.BrightnessBoost,
				fog.EffectiveIteration.CastShadows ? 1 : 0,
				quality.FastVolumetricFog ? 1 : 0,
				(float)quality.NormalMethod,
				(float)quality.PolynomialDistanceMethod,
				quality.HitRefinementSteps,
				0f,
				0f,
				0f,
				0f,
				0f,
				0f,
				0f,
				0f,
				0f,
				0f,
				0f,
				fog.Basic.Enabled ? 1 : 0,
				(float)fog.Basic.Visibility,
				(float)fog.Basic.EffectiveColor.X,
				(float)fog.Basic.EffectiveColor.Y,
				(float)fog.Basic.EffectiveColor.Z,
				fog.Distance.Enabled ? 1 : 0,
				(float)fog.Distance.Density,
				(float)fog.Distance.EffectiveColor1.X,
				(float)fog.Distance.EffectiveColor1.Y,
				(float)fog.Distance.EffectiveColor1.Z,
				(float)fog.Distance.EffectiveColor2.X,
				(float)fog.Distance.EffectiveColor2.Y,
				(float)fog.Distance.EffectiveColor2.Z,
				(float)fog.Distance.EffectiveColor3.X,
				(float)fog.Distance.EffectiveColor3.Y,
				(float)fog.Distance.EffectiveColor3.Z,
				(float)fog.Distance.Color1Distance,
				(float)fog.Distance.Color2Distance,
				(float)fog.Distance.DistanceFactor,
				(float)fog.Distance.DistanceFromSurface,
				fog.EffectiveIteration.Enabled ? 1 : 0,
				(float)fog.EffectiveIteration.Opacity,
				(float)fog.EffectiveIteration.Trim,
				(float)fog.EffectiveIteration.TrimHigh,
				(float)fog.EffectiveIteration.Color1MaxIterations,
				(float)fog.EffectiveIteration.Color2MaxIterations,
				(float)fog.EffectiveIteration.EffectiveColor1.X,
				(float)fog.EffectiveIteration.EffectiveColor1.Y,
				(float)fog.EffectiveIteration.EffectiveColor1.Z,
				(float)fog.EffectiveIteration.EffectiveColor2.X,
				(float)fog.EffectiveIteration.EffectiveColor2.Y,
				(float)fog.EffectiveIteration.EffectiveColor2.Z,
				(float)fog.EffectiveIteration.EffectiveColor3.X,
				(float)fog.EffectiveIteration.EffectiveColor3.Y,
				(float)fog.EffectiveIteration.EffectiveColor3.Z,
				(float)selectedMaterial.EffectiveSurfaceColor.X,
				(float)selectedMaterial.EffectiveSurfaceColor.Y,
				(float)selectedMaterial.EffectiveSurfaceColor.Z,
				(float)selectedMaterial.Shading,
				selectedMaterial.PlasticSpecular ? 1 : 0,
				(float)selectedMaterial.Specular,
				(float)selectedMaterial.SpecularWidth,
				(float)selectedMaterial.EffectiveSpecularColor.X,
				(float)selectedMaterial.EffectiveSpecularColor.Y,
				(float)selectedMaterial.EffectiveSpecularColor.Z,
				selectedMaterial.Metallic ? 1 : 0,
				(float)selectedMaterial.MetallicSpecular,
				(float)selectedMaterial.MetallicWidth,
				lighting.Enabled ? 1 : 0,
				(float)vector4d.X,
				(float)vector4d.Y,
				(float)vector4d.Z,
				(float)lighting.EffectiveColor.X,
				(float)lighting.EffectiveColor.Y,
				(float)lighting.EffectiveColor.Z,
				(float)lighting.Intensity,
				(float)lighting.EffectiveFillColor.X,
				(float)lighting.EffectiveFillColor.Y,
				(float)lighting.EffectiveFillColor.Z,
				background.ThreeColors ? 1 : 0,
				(float)background.EffectiveColor1.X,
				(float)background.EffectiveColor1.Y,
				(float)background.EffectiveColor1.Z,
				(float)background.EffectiveColor2.X,
				(float)background.EffectiveColor2.Y,
				(float)background.EffectiveColor2.Z,
				(float)background.EffectiveColor3.X,
				(float)background.EffectiveColor3.Y,
				(float)background.EffectiveColor3.Z,
				(float)background.Brightness,
				(float)background.Gamma,
				(float)background.Alpha,
				(float)selectedMaterial.Luminosity,
				(float)selectedMaterial.EffectiveLuminosityColor.X,
				(float)selectedMaterial.EffectiveLuminosityColor.Y,
				(float)selectedMaterial.EffectiveLuminosityColor.Z,
				(float)lighting.Visibility,
				(float)lighting.Size,
				(float)lighting.ContourSharpness,
				lighting.CastShadows ? 1 : 0,
				lighting.Penetrating ? 1 : 0,
				(float)lighting.SoftShadowConeDegrees,
				selectedMaterial.RoughSurface ? 1 : 0,
				(float)selectedMaterial.SurfaceRoughness,
				(float)selectedMaterial.MetallicRoughness,
				ambientOcclusion.Enabled ? 1 : 0,
				(float)ambientOcclusion.Mode,
				(float)ambientOcclusion.Intensity,
				ambientOcclusion.Quality,
				(float)ambientOcclusion.FastTune,
				(float)ambientOcclusion.EffectiveColor.X,
				(float)ambientOcclusion.EffectiveColor.Y,
				(float)ambientOcclusion.EffectiveColor.Z,
				background.Textured ? 1 : 0,
				(float)background.Mapping,
				(float)(background.EffectiveRotationDegrees.X * Math.PI / 180.0),
				(float)(background.EffectiveRotationDegrees.Y * Math.PI / 180.0),
				(float)(background.EffectiveRotationDegrees.Z * Math.PI / 180.0),
				(float)background.HorizontalScale,
				(float)background.VerticalScale,
				(float)background.OffsetX,
				(float)background.OffsetY,
				width2,
				height2,
				array2.Length / 6
			}).Concat(array2).Concat(new float[6]
			{
				environment.Enabled ? 1 : 0,
				width3,
				height3,
				(float)selectedMaterial.Reflectance,
				selectedMaterial.FresnelReflectance ? 1 : 0,
				(float)selectedMaterial.IndexOfRefraction
			})
				.ToArray();
			SurfaceTextureControls surfaceTextureControls2 = sceneTextures?[materialIndex]??surfaceTextures;
			Vector4d effectiveCenter = surfaceTextureControls2.EffectiveCenter;
			Vector4d effectiveScale = surfaceTextureControls2.EffectiveScale;
			Vector4d vector4d2 = surfaceTextureControls2.EffectiveRotationDegrees * (Math.PI / 180.0);
			ImageAdjustmentsControls effectiveImage = effects.EffectiveImage;
			GlowControls effectiveGlow = effects.EffectiveGlow;
			config = config.Concat(new float[53]
			{
				surfaceTextureControls2.ColorEnabled ? 1 : 0,
				(sceneMaps?[0][materialIndex].Width??width4),
				(sceneMaps?[0][materialIndex].Height??height4),
				(float)surfaceTextureControls2.ColorIntensity,
				surfaceTextureControls2.LuminosityEnabled ? 1 : 0,
				(sceneMaps?[1][materialIndex].Width??width5),
				(sceneMaps?[1][materialIndex].Height??height5),
				(float)surfaceTextureControls2.LuminosityIntensity,
				(float)surfaceTextureControls2.Mapping,
				(float)effectiveCenter.X,
				(float)effectiveCenter.Y,
				(float)effectiveCenter.Z,
				(float)effectiveScale.X,
				(float)effectiveScale.Y,
				(float)effectiveScale.Z,
				(float)vector4d2.X,
				(float)vector4d2.Y,
				(float)vector4d2.Z,
				surfaceTextureControls2.DiffusionEnabled ? 1 : 0,
				(sceneMaps?[2][materialIndex].Width??width6),
				(sceneMaps?[2][materialIndex].Height??height6),
				(float)surfaceTextureControls2.DiffusionIntensity,
				surfaceTextureControls2.RoughnessEnabled ? 1 : 0,
				(sceneMaps?[3][materialIndex].Width??width7),
				(sceneMaps?[3][materialIndex].Height??height7),
				(float)surfaceTextureControls2.RoughnessIntensity,
				surfaceTextureControls2.NormalMapEnabled ? 1 : 0,
				(sceneMaps?[4][materialIndex].Width??width8),
				(sceneMaps?[4][materialIndex].Height??height8),
				(float)surfaceTextureControls2.NormalMapHeight,
				surfaceTextureControls2.NormalMapFromBumpmap ? 1 : 0,
				surfaceTextureControls2.NormalMapInvertGreen ? 1 : 0,
				surfaceTextureControls2.ReflectanceEnabled ? 1 : 0,
				(sceneMaps?[5][materialIndex].Width??width9),
				(sceneMaps?[5][materialIndex].Height??height9),
				(float)surfaceTextureControls2.ReflectanceIntensity,
				surfaceTextureControls2.DisplacementEnabled ? 1 : 0,
				(sceneMaps?[6][materialIndex].Width??width10),
				(sceneMaps?[6][materialIndex].Height??height10),
				(float)surfaceTextureControls2.DisplacementHeight,
				(float)effectiveImage.Brightness,
				(float)effectiveImage.Contrast,
				(float)effectiveImage.Gamma,
				effectiveImage.Hdr ? 1 : 0,
				(float)effectiveImage.Saturation,
				effectiveGlow.Enabled ? 1 : 0,
				(float)effectiveGlow.Intensity,
				(float)effectiveGlow.EffectiveColor1.X,
				(float)effectiveGlow.EffectiveColor1.Y,
				(float)effectiveGlow.EffectiveColor1.Z,
				(float)effectiveGlow.EffectiveColor2.X,
				(float)effectiveGlow.EffectiveColor2.Y,
				(float)effectiveGlow.EffectiveColor2.Z
			}).Concat(list).Concat(selectedColoring)
				.Concat(PackPerlin(selectedMaterial.EffectivePerlinNoise, selectedMaterial.EffectivePerlinLayers))
				.Concat(PackTextureTransforms(surfaceTextureControls, selectedMaterial.EffectiveTextureLayers))
				.Concat(PackClouds(fog))
				.Concat(new float[]{(float)lighting.ShadowDistance})
                .Concat(transmissionProgram ? OpticalMaterial(selectedMaterial).Pack(quality.Interactive,quality.SampleIndex) : Array.Empty<float>())
				.Concat(giProgram?(lighting.GlobalIllumination??new GlobalIlluminationControls()).Pack(quality.Interactive):Array.Empty<float>())
                .ToArray();materialGraphStart=config.Length;var block=config.Concat(PackDeviceFieldGraph(field,config.Length,objectTextureContext||hasTransparencyGradient||hasOpticalPerlin||opticalMaps is not null||selectedMaterial.Transmission?.EffectiveInteriorMedium.Active==true?material:null,textureOrbit?(TextureFractalizationControls.IsActive(selectedMaterial,materialIndex==0?surfaceTextureControls:null)?selectedMaterial.EffectiveTextureFractalization:new TextureFractalizationControls()):null,selectedMaterial.Transmission?.EffectiveInteriorMedium,objectDisplacement)).ToArray();if(sceneMaps is not null)BindSceneTextureOffsets(block,materialGraphStart,sceneMaps.Select(m=>m[materialIndex].Offset).ToArray());if(opticalMaps is not null)BindOpticalTextures(block,materialGraphStart,selectedMaterial,opticalMaps,materialIndex);if(hasTransparencyGradient)block=TransparencyGradientPacking.Append(block,materialGraphStart,transparencyColors[materialIndex]);if(hasOpticalPerlin)block=AppendOpticalPerlin(block,materialGraphStart,selectedMaterial.Transmission);return block;}
            float[] first=BuildConstants(material,packedColoring);if(iridescenceProgram)camera2[(int)camera2[32]]=first.Length;
            if(sceneEntries.Length>0)
            {
                int table=(int)camera2[30],blockLength=first.Length;
                var blockRanges=officialPayloadRanges;
                // Embedded official formula parameters contain float4 members.
                // Material copies must preserve the base block's 16-byte alignment.
                int stride=blockRanges.Length>0?checked((blockLength+3)&~3):blockLength;
                int padding=stride-blockLength;
                var all=new List<float>(first);
                all.AddRange(new float[padding]);
                for(int mi=0;mi<sceneEntries.Length;mi++)
                {
                    var extra=BuildConstants(sceneEntries[mi].Material,sceneColors[mi],mi+1);
                    if(extra.Length!=blockLength)throw new InvalidOperationException("Scene material constant layouts must be identical.");
                    if((long)all.Count+stride>16777215)throw new ArgumentException("Scene material constant offsets exceed exact FP32 address range; reduce simultaneous material/light storage.");
                    camera2[table+3+mi*2]=all.Count;
                    all.AddRange(extra);
                    all.AddRange(new float[padding]);
                }
                first=all.ToArray();
                ObjectDisplacementPacking.BindBlocks(first,stride,sceneEntries.Length+1,materialGraphStart);
                officialPayloadRanges=RepeatOfficialPayloadRanges(blockRanges,stride,sceneEntries.Length+1);
            }
            if(objectTextureContext&&sceneEntries.Length==0)ObjectDisplacementPacking.BindBlocks(first,first.Length,1,materialGraphStart);
            if(objectTextureContext&&sceneDisplacementPixels.Length>0){int stride=first.Length/(sceneEntries.Length+1),pixelsAt=first.Length;if((long)first.Length+sceneDisplacementPixels.Length>16777215)throw new ArgumentException("Displacement atlas exceeds exact FP32 constant addressing.");for(int block=0;block<=sceneEntries.Length;block++){int graph=block*stride+materialGraphStart,count=(int)Math.Abs(first[graph]),root=graph+1+(count-1)*96;first[root+60]=pixelsAt;}first=first.Concat(sceneDisplacementPixels).ToArray();}
            if(activeRows is not null && !Enumerable.Range(j,num).Any(row=>activeRows[row])){RenderWorkProgress.Advance((long)width*num);continue;}
            byte[]? pixelMask=null;
            if(activePixels is not null||transmissionProgram&&material.Transmission is {Quality:2} mt&&mt.EffectiveSampling.Enabled&&!quality.Interactive){
                if(activePixels is not null&&activePixels.Length!=width*height)throw new ArgumentException("Sampling pixel dimensions differ");
                pixelMask=new byte[width*num];if(activePixels is null)Array.Fill(pixelMask,(byte)1);else for(int pi=0;pi<pixelMask.Length;pi++)pixelMask[pi]=activePixels[j*width+pi]?(byte)1:(byte)0;
            }
            initializationProgress?.Invoke($"GPU render rows {j+1}-{j+num}/{height}");
			float[] array3 = ExecuteRender(camera2, first, width * num, width * num * renderStride, backgroundTexture, environmentTexture, colorTexture, luminosityTexture, diffusionTexture, roughnessTexture, normalMapTexture, reflectanceTexture, displacementTexture, auxiliaryTexture,pixelMask);
			Array.Copy(array3, 0, array, (j-firstRow) * width * renderStride, array3.Length);
            RenderWorkProgress.Advance((long)width*num);
            if(publishTiles){var tilePixels=new float[width*num*8];for(int pixel=0;pixel<width*num;pixel++)Array.Copy(array3,pixel*renderStride,tilePixels,pixel*8,8);RenderTileProgress.Publish(new(width,height,j,num,tilePixels));}
            rowSchedule.Report(num,dispatchClock.Elapsed.TotalMilliseconds);
            pacer.Pace(cancellation);
		}
        float[]? giSurfaceNormals=null;if(spatialControlsProgram&&giProgram&&!transmissionProgram){giSurfaceNormals=new float[width*outputHeight*3];for(int i=0;i<width*outputHeight;i++)Array.Copy(array,i*renderStride+14,giSurfaceNormals,i*3,3);}
        GlobalIlluminationStatistics? giStats=null;
        if(giProgram){long rays=0,hits=0;int limited=0,invalid=0,depthLimited=0,traceLimited=0,baseStride=transmissionProgram?21:11;for(int i=0;i<width*outputHeight;i++){int k=i*renderStride+baseStride;rays+=(long)array[k];hits+=(long)array[k+1];int flags=(int)array[k+2];if((flags&3)!=0)limited++;if((flags&1)!=0)depthLimited++;if((flags&2)!=0)traceLimited++;if((flags&4)!=0)invalid++;}giStats=new(rays,hits,limited,invalid,DepthLimitedEvaluations:depthLimited,TraceLimitedEvaluations:traceLimited);if(!transmissionProgram){var compact=new float[width*outputHeight*11];for(int i=0;i<width*outputHeight;i++)Array.Copy(array,i*renderStride,compact,i*11,11);array=compact;}}
        TransmissionStatistics? transmissionStats=null;TransmissionDiagnosticMap? transmissionMap=null;float[]? surfaceNormals=giSurfaceNormals;
        if(opaqueWorldNormals){surfaceNormals=new float[width*outputHeight*3];var compact=new float[width*outputHeight*11];for(int i=0;i<width*outputHeight;i++){Array.Copy(array,i*14,compact,i*11,11);Array.Copy(array,i*14+11,surfaceNormals,i*3,3);}array=compact;}
        if(transmissionProgram){
          int interfaces=0,interior=0,exterior=0,distance=0,rays=0,terminated=0,immediate=0,invalid=0,strong=0,shadow=0,shadowSide=0,mediumLimited=0;long events=0,steps=0;double ld=0,lr=0,ls=0,li=0;surfaceNormals=new float[width*outputHeight*3];var compact=new float[width*outputHeight*11];var map=quality.CaptureTransmissionDiagnostics?new float[width*outputHeight*4]:null;
          for(int i=0;i<width*outputHeight;i++){int k=i*renderStride,flags=(int)array[k+11];if((flags&1)!=0)interfaces++;if((flags&2)!=0)interior++;if((flags&4)!=0)exterior++;if((flags&8)!=0)distance++;if((flags&16)!=0)rays++;if((flags&32)!=0)immediate++;if((flags&64)!=0)invalid++;if((flags&128)!=0)shadow++;if((flags&256)!=0)shadowSide++;if((flags&512)!=0)mediumLimited++;if((flags&95)!=0)terminated++;if(array[k+14]>.05f)strong++;ld+=array[k+14];lr+=array[k+15];ls+=array[k+16];li+=array[k+17];events+=(long)array[k+12];steps+=(long)array[k+13];Array.Copy(array,k,compact,i*11,11);if(map!=null)Array.Copy(array,k+14,map,i*4,4);Array.Copy(array,k+18,surfaceNormals,i*3,3);}
          transmissionStats=new(interfaces,interior,exterior,distance,events,steps,rays,terminated,immediate,invalid,strong,ld,lr,ls,li,shadow,shadowSide,mediumLimited);if(map!=null)transmissionMap=new(width,outputHeight,map);array=compact;
        }
		if (!captureAoSurface && ambientOcclusion.Enabled && ambientOcclusion.Mode == AmbientOcclusionMode.ScreenSpace)
		{
			int num2 = Math.Max(3, ambientOcclusion.Quality * ambientOcclusion.Quality);
			float num3 = (float)((camera.Top - camera.Bottom) / camera.Near);
			array = Execute("mh_ssao", array, new float[9]
			{
				width,
				outputHeight,
				num3,
				num2,
				ambientOcclusion.ScreenSpaceRandom ? 1 : 0,
				(float)ambientOcclusion.Intensity,
				(float)ambientOcclusion.EffectiveColor.X,
				(float)ambientOcclusion.EffectiveColor.Y,
				(float)ambientOcclusion.EffectiveColor.Z
			}, width * outputHeight, array.Length);
		}
		HdrBlurControls effectiveHdrBlur = effects.EffectiveHdrBlur;
		if (effectiveHdrBlur.Enabled)
		{
			array = Execute("mh_hdr_blur", array, new float[4]
			{
				width,
				outputHeight,
				(float)effectiveHdrBlur.Radius,
				(float)effectiveHdrBlur.Intensity
			}, width * outputHeight, array.Length);
		}
		ChromaticAberrationControls effectiveChromaticAberration = effects.EffectiveChromaticAberration;
		if (effectiveChromaticAberration.Enabled)
		{
			array = Execute("mh_chromatic", array, new float[5]
			{
				width,
				outputHeight,
				(float)effectiveChromaticAberration.Radius,
				(float)effectiveChromaticAberration.Intensity,
				effectiveChromaticAberration.Reverse ? 1 : 0
			}, width * outputHeight, array.Length);
		}
        float[]? aoSurface = captureAoSurface ? new float[checked(width * outputHeight * 3)] : null;
		float[] array4 = new float[checked(width * outputHeight * 8)];
		for (int k = 0; k < width * outputHeight; k++)
		{
			Array.Copy(array, k * 11, array4, k * 8, 8);
            if(aoSurface is not null)Array.Copy(array,k*11+8,aoSurface,k*3,3);
		}
		return new RenderFrame(width, outputHeight, array4){GlobalIlluminationStatistics=giStats,TransmissionStatistics=transmissionStats,TransmissionDiagnostics=transmissionMap,SurfaceNormals=surfaceNormals,ScreenSpaceSurface=aoSurface};
	}

	private static List<(double X, double Y)> OfficialAaOffsets(int openClDepth)
	{
		List<(double, double)> list = new List<(double, double)> { (0.0, 0.0) };
		for (int i = 1; i <= openClDepth + 1; i++)
		{
			int num = (int)Math.Pow(3.0, (i - 1) / 2);
			int num2 = num * num * 4;
			for (int j = 0; j < num2; j++)
			{
				int num3 = j / 4;
				int num4 = num3 % num;
				int num5 = num3 / num;
				double num6 = (double)(num4 - num / 2) / (double)num;
				double num7 = (double)(num5 - num / 2) / (double)num;
				double num8 = 1.0 / (double)num / 3.0;
				double num9 = 0.0;
				double num10 = 0.0;
				if (i % 2 == 0)
				{
					switch (j % 4)
					{
					case 0:
						num9 = 0.0 - num8;
						break;
					case 1:
						num9 = num8;
						break;
					case 2:
						num10 = 0.0 - num8;
						break;
					default:
						num10 = num8;
						break;
					}
				}
				else
				{
					switch (j % 4)
					{
					case 0:
						num9 = 0.0 - num8;
						num10 = 0.0 - num8;
						break;
					case 1:
						num9 = num8;
						num10 = 0.0 - num8;
						break;
					case 2:
						num9 = 0.0 - num8;
						num10 = num8;
						break;
					default:
						num9 = num8;
						num10 = num8;
						break;
					}
				}
				list.Add((num6 + num9, num7 + num10));
			}
		}
		return list;
	}

	private static SurfaceTextureControls ResolveTextures(SurfaceTextureControls t, MaterialControls material)
	{
		TextureLayerControls[] effectiveTextureLayers = material.EffectiveTextureLayers;
		foreach (TextureLayerControls textureLayerControls in effectiveTextureLayers)
		{
			switch (textureLayerControls.Type)
			{
			case TextureLayerType.Color:
				t = t with
				{
					ColorEnabled = textureLayerControls.Enabled,
					ColorIntensity = textureLayerControls.Amount,
					ColorPath = textureLayerControls.Path
				};
				break;
			case TextureLayerType.Luminosity:
				t = t with
				{
					LuminosityEnabled = textureLayerControls.Enabled,
					LuminosityIntensity = textureLayerControls.Amount,
					LuminosityPath = textureLayerControls.Path
				};
				break;
			case TextureLayerType.Diffusion:
				t = t with
				{
					DiffusionEnabled = textureLayerControls.Enabled,
					DiffusionIntensity = textureLayerControls.Amount,
					DiffusionPath = textureLayerControls.Path
				};
				break;
			case TextureLayerType.Roughness:
				t = t with
				{
					RoughnessEnabled = textureLayerControls.Enabled,
					RoughnessIntensity = textureLayerControls.Amount,
					RoughnessPath = textureLayerControls.Path
				};
				break;
			case TextureLayerType.NormalMap:
				t = t with
				{
					NormalMapEnabled = textureLayerControls.Enabled,
					NormalMapHeight = textureLayerControls.Amount,
					NormalMapPath = textureLayerControls.Path,
					NormalMapFromBumpmap = textureLayerControls.FromBumpmap,
					NormalMapInvertGreen = textureLayerControls.InvertGreen
				};
				break;
			case TextureLayerType.Reflectance:
				t = t with
				{
					ReflectanceEnabled = textureLayerControls.Enabled,
					ReflectanceIntensity = textureLayerControls.Amount,
					ReflectancePath = textureLayerControls.Path
				};
				break;
			case TextureLayerType.Displacement:
				t = t with
				{
					DisplacementEnabled = textureLayerControls.Enabled,
					DisplacementHeight = textureLayerControls.Amount,
					DisplacementPath = textureLayerControls.Path
				};
				break;
			}
		}
		return t;
	}

	private static float[] PackTextureTransforms(SurfaceTextureControls legacy, IReadOnlyList<TextureLayerControls> layers)
	{
		List<float> list = new List<float>(70);
		int channel;
		for (channel = 0; channel < 7; channel++)
		{
			TextureLayerControls? textureLayerControls = layers.FirstOrDefault((TextureLayerControls x) => x.Type == (TextureLayerType)channel);
			MaterialTextureMapping materialTextureMapping = textureLayerControls?.Mapping ?? legacy.Mapping;
			Vector4d vector4d = textureLayerControls?.EffectiveCenter ?? legacy.EffectiveCenter;
			Vector4d vector4d2 = textureLayerControls?.EffectiveScale ?? legacy.EffectiveScale;
			Vector4d vector4d3 = (textureLayerControls?.EffectiveRotationDegrees ?? legacy.EffectiveRotationDegrees) * (Math.PI / 180.0);
			list.AddRange(new _003C_003Ez__ReadOnlyArray<float>(new float[10]
			{
				(float)materialTextureMapping,
				(float)vector4d.X,
				(float)vector4d.Y,
				(float)vector4d.Z,
				(float)vector4d2.X,
				(float)vector4d2.Y,
				(float)vector4d2.Z,
				(float)vector4d3.X,
				(float)vector4d3.Y,
				(float)vector4d3.Z
			}));
		}
		return list.ToArray();
	}

	private static float[] PackColoring(ColoringControls coloring, MaterialControls material, EnvironmentControls environment, List<float> cameraPayload)
        => PackColoringRange(coloring,material,environment,cameraPayload,0,6);

	private static float[] PackColoringRange(ColoringControls coloring, MaterialControls material, EnvironmentControls environment, List<float> cameraPayload,int firstChannel,int channelCount)
	{
		List<float> list = new List<float>(786);
		for (int i = firstChannel; i < firstChannel+channelCount; i++)
		{
			MaterialGradientChannel target = (MaterialGradientChannel)i;
			GradientLayerControls? gradientLayerControls = material.EffectiveGradientLayers.FirstOrDefault((GradientLayerControls x) => x.Type == target);
			MaterialGradientControls materialGradientControls = gradientLayerControls?.EffectiveGradient ?? coloring.Gradient(target);
			FractalColoringSourceControls fractalColoringSourceControls = gradientLayerControls?.EffectiveSource ?? coloring.Source;
			double num = gradientLayerControls?.Speed ?? coloring.Speed;
			double num2 = gradientLayerControls?.PaletteOffset ?? coloring.PaletteOffset;
			ExtraColoringControls extraColoringControls = gradientLayerControls?.EffectiveExtra ?? coloring.Extra;
			bool flag = (gradientLayerControls?.Enabled ?? coloring.Enabled) && Effective(materialGradientControls);
            // A single constant knot uses the existing RGB reflection-gradient channel.
            // Preserve authored gradient priority; white leaves old packing exact.
            bool reflectancePerlin=target==MaterialGradientChannel.Reflectance&&material.HasReflectancePerlin&&MaterialControls.NeedsOwnOptics(material);
            if(reflectancePerlin)flag=materialGradientControls.Enabled;
            bool reflectionTint=!reflectancePerlin&&target==MaterialGradientChannel.Reflectance&&material.HasReflectionTint&&material.Reflectance>0&&(environment.Enabled||MaterialControls.NeedsOptics(material));
            if(reflectionTint){bool gradientOverride=(gradientLayerControls?.Enabled??coloring.Enabled)&&materialGradientControls.Enabled;
                if(!gradientOverride)materialGradientControls=new MaterialGradientControls(target,true,new[]{material.EffectiveReflectionColor},new[]{0d});
                flag=true;
            }
			list.AddRange(new _003C_003Ez__ReadOnlyArray<float>(new float[10]
			{
				flag ? 1 : 0,
				(float)num,
				(float)num2,
				(float)fractalColoringSourceControls.Algorithm,
				fractalColoringSourceControls.Color4D ? 1 : 0,
				(float)fractalColoringSourceControls.SphereRadius,
				(float)fractalColoringSourceControls.EffectiveLineDirection.X,
				(float)fractalColoringSourceControls.EffectiveLineDirection.Y,
				(float)fractalColoringSourceControls.EffectiveLineDirection.Z,
				(float)fractalColoringSourceControls.EffectiveLineDirection.W
			}));
			list.Add(reflectionTint||reflectancePerlin&&materialGradientControls.Enabled||Effective(materialGradientControls) ? 1 : 0);
			if(materialGradientControls.Colors.Length>16){
                list.Add(-cameraPayload.Count);
                cameraPayload.Add(materialGradientControls.Colors.Length);
                for(int knot=0;knot<materialGradientControls.Colors.Length;knot++){
                    var rgb=materialGradientControls.Colors[knot];cameraPayload.AddRange(new[]{(float)rgb.X,(float)rgb.Y,(float)rgb.Z,(float)materialGradientControls.Positions[knot]});
                }
            } else list.Add(materialGradientControls.Colors.Length);
			for (int num3 = 0; num3 < 16; num3++)
			{
				if (num3 < materialGradientControls.Colors.Length)
				{
					Vector4d vector4d = materialGradientControls.Colors[num3];
					list.Add((float)vector4d.X);
					list.Add((float)vector4d.Y);
					list.Add((float)vector4d.Z);
					list.Add((float)materialGradientControls.Positions[num3]);
				}
				else
				{
					list.AddRange(new _003C_003Ez__ReadOnlyArray<float>(new float[4]));
				}
			}
			ExtraColorInitialControls effectiveInitial = extraColoringControls.EffectiveInitial;
			ExtraColorOrbitControls effectiveOrbit = extraColoringControls.EffectiveOrbit;
			ExtraColorXyzControls effectiveXyz = extraColoringControls.EffectiveXyz;
			ExtraColorIterationControls effectiveIteration = extraColoringControls.EffectiveIteration;
			ExtraColorCurveControls effectiveCurves = extraColoringControls.EffectiveCurves;
			list.AddRange(new _003C_003Ez__ReadOnlyArray<float>(new float[55]
			{
				extraColoringControls.Enabled ? 1 : extraColoringControls.HybridWeights is not null ? -1 : 0,
				!extraColoringControls.Enabled&&extraColoringControls.HybridWeights is not null ? (extraColoringControls.HybridWeights.Enabled?(float)extraColoringControls.HybridWeights.OrbitTrap:1f) : effectiveInitial.Enabled ? ((float)effectiveInitial.InitialValue) : 0f,
				!extraColoringControls.Enabled&&extraColoringControls.HybridWeights is not null ? (extraColoringControls.HybridWeights.Enabled?(float)extraColoringControls.HybridWeights.Auxiliary:1f) : (effectiveInitial.Enabled && effectiveInitial.InitialCondition) ? 1 : 0,
				!extraColoringControls.Enabled&&extraColoringControls.HybridWeights is not null ? (extraColoringControls.HybridWeights.Enabled?(float)extraColoringControls.HybridWeights.RadiusDivDe:1f) : (effectiveInitial.Enabled && effectiveInitial.Radius) ? 1 : 0,
				(float)effectiveInitial.RadiusWeight,
				(effectiveInitial.Enabled && effectiveInitial.Xyz) ? 1 : 0,
				effectiveInitial.SignedXyz ? 1 : 0,
				(float)effectiveInitial.EffectiveXyzWeights.X,
				(float)effectiveInitial.EffectiveXyzWeights.Y,
				(float)effectiveInitial.EffectiveXyzWeights.Z,
				effectiveOrbit.OrbitTrap ? 1 : 0,
				(float)effectiveOrbit.OrbitTrapWeight,
				effectiveOrbit.AuxiliaryColor ? 1 : 0,
				(float)effectiveOrbit.AuxiliaryColorWeight,
				(float)effectiveOrbit.HybridAuxiliaryColorWeight,
				effectiveOrbit.Radius ? 1 : 0,
				(float)effectiveOrbit.RadiusWeight,
				effectiveOrbit.RadiusSquared ? 1 : 0,
				effectiveOrbit.RadiusDivide1e13 ? 1 : 0,
				effectiveOrbit.RadiusDivDe ? 1 : 0,
				(float)effectiveOrbit.RadiusDivDeWeight,
				effectiveOrbit.RadiusDivDeSquared ? 1 : 0,
				effectiveOrbit.RadiusDivDeDivide1e13 ? 1 : 0,
				effectiveXyz.Enabled ? 1 : 0,
				(float)effectiveXyz.EffectiveAxisWeights.X,
				(float)effectiveXyz.EffectiveAxisWeights.Y,
				(float)effectiveXyz.EffectiveAxisWeights.Z,
				effectiveXyz.Signed ? 1 : 0,
				effectiveXyz.Divide1e13 ? 1 : 0,
				effectiveXyz.SquareX ? 1 : 0,
				effectiveXyz.SquareY ? 1 : 0,
				effectiveXyz.SquareZ ? 1 : 0,
				(float)effectiveXyz.IterationScale,
				effectiveIteration.Enabled ? 1 : 0,
				effectiveIteration.StartIteration,
				effectiveIteration.AddEnabled ? 1 : 0,
				(float)effectiveIteration.AddScale,
				effectiveIteration.MultiplyEnabled ? 1 : 0,
				(float)effectiveIteration.MultiplyScale,
				effectiveCurves.Enabled ? 1 : 0,
				effectiveCurves.AddCurve ? 1 : 0,
				(float)effectiveCurves.AddMaximum,
				(float)effectiveCurves.AddSpread,
				(float)effectiveCurves.AddStart,
				effectiveCurves.Parabola ? 1 : 0,
				(float)effectiveCurves.ParabolaScale,
				(float)effectiveCurves.ParabolaStart,
				effectiveCurves.Cosine ? 1 : 0,
				(float)effectiveCurves.CosinePeriod,
				(float)effectiveCurves.CosineAdd,
				(float)effectiveCurves.CosineStart,
				effectiveCurves.Round ? 1 : 0,
				(float)effectiveCurves.RoundScale,
				(float)effectiveCurves.Minimum,
				(float)effectiveCurves.Maximum
			}));
		}
		return list.ToArray();
		bool Effective(MaterialGradientControls gradient)
		{
			bool flag2 = gradient.Enabled;
			if (flag2)
			{
				bool flag3;
				switch (gradient.Channel)
				{
				case MaterialGradientChannel.Surface:
					flag3 = true;
					break;
				case MaterialGradientChannel.Diffuse:
					flag3 = material.PlasticSpecular || material.Metallic || material.Transmission?.EffectiveInteriorMedium.InsideColoring==true || MaterialControls.NeedsOptics(material)&&material.Reflectance>0;
					break;
				case MaterialGradientChannel.Specular:
					flag3 = material.PlasticSpecular || material.Metallic;
					break;
				case MaterialGradientChannel.Luminosity:
					flag3 = material.Luminosity > 0.0;
					break;
				case MaterialGradientChannel.Roughness:
					flag3 = material.RoughSurface;
					break;
				case MaterialGradientChannel.Transparency:
					flag3 = material.Transmission is {Transparency:>0,Quality:2};
					break;
				case MaterialGradientChannel.Reflectance:
					flag3 = (environment.Enabled || MaterialControls.NeedsOptics(material)&&!material.HasReflectancePerlin) && material.Reflectance > 0.0;
					break;
				default:
					flag3 = false;
					break;
				}
				flag2 = flag3;
			}
			return flag2;
		}
	}

	private static float[] PackPerlin(PerlinNoiseControls legacy, IReadOnlyList<PerlinLayerControls> layers)
	{
		legacy.Validate();
		List<float> list = new List<float>(2112);
		int channelIndex;
		uint[] mt;
		int mtIndex;
		for (channelIndex = 0; channelIndex < 4; channelIndex++)
		{
			PerlinLayerControls? perlinLayerControls = layers.FirstOrDefault((PerlinLayerControls x) => x.Type == (PerlinLayerType)channelIndex);
			PerlinNoiseFieldControls perlinNoiseFieldControls = perlinLayerControls?.Field ?? legacy.EffectiveField;
			PerlinNoiseChannelControls perlinNoiseChannelControls = perlinLayerControls?.Channel;
			if ((object)perlinNoiseChannelControls == null)
			{
				perlinNoiseChannelControls = channelIndex switch
				{
					0 => legacy.EffectiveColor, 
					1 => legacy.EffectiveLuminosity, 
					2 => legacy.EffectiveDisplacement, 
					_ => legacy.EffectiveReflectance, 
				};
			}
			PerlinNoiseChannelControls perlinNoiseChannelControls2 = perlinNoiseChannelControls;
			Vector4d effectivePeriod = perlinNoiseFieldControls.EffectivePeriod;
			Vector4d effectivePositionOffset = perlinNoiseFieldControls.EffectivePositionOffset;
			Vector4d vector4d = perlinNoiseFieldControls.EffectiveRotationDegrees * (Math.PI / 180.0);
			list.AddRange(new _003C_003Ez__ReadOnlyArray<float>(new float[16]
			{
				perlinNoiseFieldControls.Enabled ? 1 : 0,
				perlinNoiseFieldControls.Octaves,
				(float)effectivePeriod.X,
				(float)effectivePeriod.Y,
				(float)effectivePeriod.Z,
				(float)effectivePositionOffset.X,
				(float)effectivePositionOffset.Y,
				(float)effectivePositionOffset.Z,
				(float)vector4d.X,
				(float)vector4d.Y,
				(float)vector4d.Z,
				(float)perlinNoiseFieldControls.ValueOffset,
				perlinNoiseFieldControls.Absolute ? 1 : 0,
				perlinNoiseChannelControls2.Enabled ? 1 : 0,
				(float)perlinNoiseChannelControls2.Intensity,
				perlinNoiseChannelControls2.Invert ? 1 : 0
			}));
			int[] array = Enumerable.Range(0, 256).ToArray();
			mt = new uint[624];
			mtIndex = 624;
			mt[0] = (uint)perlinNoiseFieldControls.Seed;
			for (uint num = 1u; num < 624; num++)
			{
				mt[num] = 1812433253 * (mt[num - 1] ^ (mt[num - 1] >> 30)) + num;
			}
			for (int num2 = 1; num2 < 256; num2++)
			{
				int num3 = Uniform(num2 + 1);
				if (num3 != num2)
				{
					ref int reference = ref array[num2];
					ref int reference2 = ref array[num3];
					int num4 = array[num3];
					int num5 = array[num2];
					reference = num4;
					reference2 = num5;
				}
			}
			for (int num6 = 0; num6 < 512; num6++)
			{
				list.Add(array[num6 & 0xFF]);
			}
			int Uniform(int range)
			{
				uint num7 = uint.MaxValue % (uint)range;
				if (num7 == (uint)(range - 1))
				{
					return (int)(Next() % (uint)range);
				}
				uint num8 = uint.MaxValue - num7;
				uint num9;
				do
				{
					num9 = Next();
				}
				while (num9 >= num8);
				return (int)(num9 % (uint)range);
			}
		}
		return list.ToArray();
		uint Next()
		{
			if (mtIndex >= 624)
			{
				for (int i = 0; i < 624; i++)
				{
					uint num7 = (mt[i] & 0x80000000u) | (mt[(i + 1) % 624] & 0x7FFFFFFF);
					mt[i] = mt[(i + 397) % 624] ^ (num7 >> 1) ^ (uint)(((num7 & 1) != 0) ? (-1727483681) : 0);
				}
				mtIndex = 0;
			}
			uint num8 = mt[mtIndex++];
			uint num9 = num8 ^ (num8 >> 11);
			uint num10 = num9 ^ ((num9 << 7) & 0x9D2C5680u);
			uint num11 = num10 ^ ((num10 << 15) & 0xEFC60000u);
			return num11 ^ (num11 >> 18);
		}
	}

	private static float[] PackClouds(FogControls fog)
	{
		fog.Validate();
		CloudsControls effectiveClouds = fog.EffectiveClouds;
		VolumetricScatteringControls effectiveScattering = fog.EffectiveScattering;
		CloudFieldControls effectiveField = effectiveClouds.EffectiveField;
		CloudVolumeControls effectiveVolume = effectiveClouds.EffectiveVolume;
		CloudLightingControls effectiveLighting = effectiveClouds.EffectiveLighting;
		Vector4d vector4d = effectiveVolume.EffectiveRotationDegrees * (Math.PI / 180.0);
		List<float> list = new List<float>(542)
		{
			effectiveField.Enabled ? 1 : 0,
			effectiveField.Octaves,
			(float)effectiveField.Opacity,
			(float)effectiveField.Density,
			(float)effectiveField.Period,
			(float)effectiveVolume.Height,
			(float)effectiveVolume.EffectiveCenter.X,
			(float)effectiveVolume.EffectiveCenter.Y,
			(float)effectiveVolume.EffectiveCenter.Z,
			(float)vector4d.X,
			(float)vector4d.Y,
			(float)vector4d.Z,
			(float)effectiveLighting.EffectiveColor.X,
			(float)effectiveLighting.EffectiveColor.Y,
			(float)effectiveLighting.EffectiveColor.Z,
			(float)effectiveLighting.AmbientLight,
			effectiveLighting.CastShadows ? 1 : 0,
			effectiveVolume.PlaneShape ? 1 : 0,
			effectiveVolume.DistanceMode ? 1 : 0,
			(float)effectiveVolume.Distance,
			(float)effectiveVolume.DistanceLayer,
			(float)effectiveVolume.DetailAccuracy,
			(float)effectiveVolume.DEApproaching,
			(float)effectiveVolume.DEMultiplier,
			(float)effectiveField.EffectiveSpeed.X,
			(float)effectiveField.EffectiveSpeed.Y,
			(float)effectiveField.EffectiveSpeed.Z,
			effectiveField.SharpEdges ? 1 : 0,
			(float)effectiveField.Sharpness,
			effectiveField.Frame,
			0f,
			0f
		};
		int[] array = Enumerable.Range(0, 256).ToArray();
		uint[] mt = new uint[624];
		int mtIndex = 624;
		mt[0] = (uint)effectiveField.Seed;
		for (uint num = 1u; num < 624; num++)
		{
			mt[num] = 1812433253 * (mt[num - 1] ^ (mt[num - 1] >> 30)) + num;
		}
		for (int i = 1; i < 256; i++)
		{
			int num2 = Uniform(i + 1);
			if (num2 != i)
			{
				ref int reference = ref array[i];
				ref int reference2 = ref array[num2];
				int num3 = array[num2];
				int num4 = array[i];
				reference = num3;
				reference2 = num4;
			}
		}
		for (int j = 0; j < 512; j++)
		{
			list.Add(array[j & 0xFF]);
		}
		list.Add((float)effectiveScattering.Blue);
		list.Add((float)effectiveScattering.Red);
		list.Add((float)fog.ShadowStepScale);
		list.Add(fog.ShadowMaxSteps);
		list.Add((float)effectiveLighting.ShadowStepScale);
		list.Add(effectiveLighting.ShadowMaxSteps);
		return list.ToArray();
		uint Next()
		{
			if (mtIndex >= 624)
			{
				for (int k = 0; k < 624; k++)
				{
					uint num5 = (mt[k] & 0x80000000u) | (mt[(k + 1) % 624] & 0x7FFFFFFF);
					mt[k] = mt[(k + 397) % 624] ^ (num5 >> 1) ^ (uint)(((num5 & 1) != 0) ? (-1727483681) : 0);
				}
				mtIndex = 0;
			}
			uint num6 = mt[mtIndex++];
			uint num7 = num6 ^ (num6 >> 11);
			uint num8 = num7 ^ ((num7 << 7) & 0x9D2C5680u);
			uint num9 = num8 ^ ((num8 << 15) & 0xEFC60000u);
			return num9 ^ (num9 >> 18);
		}
		int Uniform(int range)
		{
			uint num5 = uint.MaxValue % (uint)range;
			if (num5 == (uint)(range - 1))
			{
				return (int)(Next() % (uint)range);
			}
			uint num6 = uint.MaxValue - num5;
			uint num7;
			do
			{
				num7 = Next();
			}
			while (num7 >= num6);
			return (int)(num7 % (uint)range);
		}
	}

	private static RenderFrame CombineAa(IReadOnlyList<RenderFrame> samples, bool adaptive)
	{
		RenderFrame renderFrame = samples[0];
		float[] array = (float[])renderFrame.Pixels.Clone();
		int num = renderFrame.Width * renderFrame.Height;
		for (int i = 0; i < num; i++)
		{
			int num2 = samples.Count;
			if (adaptive && samples.Count > 5)
			{
				float num3 = 0f;
				for (int j = 0; j < 3; j++)
				{
					float num4 = 1E+30f;
					float num5 = -1E+30f;
					for (int k = 0; k < 5; k++)
					{
						float val = samples[k].Pixels[i * 8 + j];
						num4 = Math.Min(num4, val);
						num5 = Math.Max(num5, val);
					}
					num3 = Math.Max(num3, num5 - num4);
				}
				if (num3 < 1f / (float)samples.Count)
				{
					num2 = 5;
				}
			}
			for (int l = 0; l < 4; l++)
			{
				double num6 = 0.0;
				for (int m = 0; m < num2; m++)
				{
					num6 += (double)samples[m].Pixels[i * 8 + l];
				}
				array[i * 8 + l] = (float)(num6 / (double)num2);
			}
		}
		return new RenderFrame(renderFrame.Width, renderFrame.Height, array){GlobalIlluminationStatistics=GlobalIlluminationStatistics.Sum(samples.Select(x=>x.GlobalIlluminationStatistics)),TransmissionStatistics=renderFrame.TransmissionStatistics,TransmissionDiagnostics=renderFrame.TransmissionDiagnostics,SurfaceNormals=renderFrame.SurfaceNormals,SamplingStatistics=renderFrame.SamplingStatistics,SamplingDiagnostics=renderFrame.SamplingDiagnostics};
	}

	internal static RayCamera StereoCamera(RayCamera camera, double eyeOffset, double correction, int eyeSign)
	{
		Vector4d eye = camera.Eye + camera.Right * eyeOffset;
		if (correction <= 0.0)
		{
			return camera with
			{
				Eye = eye
			};
		}
		double num = (double)eyeSign * correction / 10.0 / Math.PI;
		double num2 = Math.Cos(num);
		double num3 = Math.Sin(num);
		Vector4d unit = (camera.Forward * num2 + camera.Right * num3).Unit;
		Vector4d unit2 = (camera.Right * num2 - camera.Forward * num3).Unit;
		return camera with
		{
			Eye = eye,
			Forward = unit,
			Right = unit2
		};
	}

	internal static RenderFrame ComposeStereo(RenderFrame left, RenderFrame right, StereoMode mode)
	{
		if (mode == StereoMode.RedCyan)
		{
			float[] array = (float[])left.Pixels.Clone();
			for (int i = 0; i < left.Width * left.Height; i++)
			{
				array[i * 8] = right.Pixels[i * 8];
			}
			return new RenderFrame(left.Width, left.Height, array){GlobalIlluminationStatistics=GlobalIlluminationStatistics.Sum(new[]{left.GlobalIlluminationStatistics,right.GlobalIlluminationStatistics}),TransmissionStatistics=left.TransmissionStatistics,TransmissionDiagnostics=left.TransmissionDiagnostics,SamplingStatistics=left.SamplingStatistics,SamplingDiagnostics=left.SamplingDiagnostics};
		}
		int width = ((mode == StereoMode.LeftRight) ? (left.Width + right.Width) : Math.Max(left.Width, right.Width));
		int num = ((mode == StereoMode.TopBottom) ? (left.Height + right.Height) : Math.Max(left.Height, right.Height));
		float[] output = new float[checked(width * num * 8)];
		Copy(left, 0, 0);
		Copy(right, (mode == StereoMode.LeftRight) ? left.Width : 0, (mode == StereoMode.TopBottom) ? left.Height : 0);
		return new RenderFrame(width, num, output){GlobalIlluminationStatistics=GlobalIlluminationStatistics.Sum(new[]{left.GlobalIlluminationStatistics,right.GlobalIlluminationStatistics}),TransmissionStatistics=left.TransmissionStatistics,TransmissionDiagnostics=left.TransmissionDiagnostics,SamplingStatistics=left.SamplingStatistics,SamplingDiagnostics=left.SamplingDiagnostics};
		void Copy(RenderFrame source, int ox, int oy)
		{
			for (int j = 0; j < source.Height; j++)
			{
				for (int k = 0; k < source.Width; k++)
				{
					Array.Copy(source.Pixels, (j * source.Width + k) * 8, output, ((j + oy) * width + k + ox) * 8, 8);
				}
			}
		}
	}

	private RenderFrame ApplyDepthOfField(RenderFrame frame, DepthOfFieldControls dof)
	{
		float[] array = new float[frame.Width * frame.Height * 11];
		for (int i = 0; i < frame.Width * frame.Height; i++)
		{
			Array.Copy(frame.Pixels, i * 8, array, i * 11, 8);
		}
		for (int j = 0; j < dof.Passes; j++)
		{
			array = ExecutePost("mh_dof", array, new float[7]
			{
				frame.Width,
				frame.Height,
				(float)dof.Radius,
				(float)dof.Focus,
				(float)dof.MaximumRadius,
				(float)dof.BlurOpacity,
				dof.Hdr ? 1 : 0
			}, frame.Width * frame.Height);
		}
		float[] array2 = new float[frame.Width * frame.Height * 8];
		for (int k = 0; k < frame.Width * frame.Height; k++)
		{
			Array.Copy(array, k * 11, array2, k * 8, 8);
		}
		return new RenderFrame(frame.Width, frame.Height, array2){GlobalIlluminationStatistics=frame.GlobalIlluminationStatistics,TransmissionStatistics=frame.TransmissionStatistics,TransmissionDiagnostics=frame.TransmissionDiagnostics,SurfaceNormals=frame.SurfaceNormals,SamplingStatistics=frame.SamplingStatistics,SamplingDiagnostics=frame.SamplingDiagnostics};
	}

	private static float[] PrepareAoVectors(AmbientOcclusionControls ao)
	{
		if (!ao.Enabled || ao.Mode != AmbientOcclusionMode.MultipleRays)
		{
			return Array.Empty<float>();
		}
		ImageAsset imageAsset = ImageAssets.LightMap(ao.LightMapPath);
		int width = imageAsset.Width;
		int height = imageAsset.Height;
		byte[] rgb = imageAsset.Rgb;
		List<float> list = new List<float>();
		Vector4d vector4d = ao.EffectiveLightMapRotationDegrees * (Math.PI / 180.0);
		for (double num = Math.PI * -49.0 / 100.0; num < Math.PI * 49.0 / 100.0; num += 1.0 / (double)ao.Quality)
		{
			for (double num2 = 0.0; num2 < Math.PI * 2.0; num2 += 2.0 / (double)ao.Quality / Math.Cos(num))
			{
				Vector4d v = new Vector4d(Math.Cos(num2 + num) * Math.Cos(num), Math.Sin(num2 + num) * Math.Cos(num), Math.Sin(num));
				v = RotateY(v, vector4d.Z);
				v = RotateX(v, vector4d.Y);
				v = RotateZ(v, vector4d.X);
				int num3 = (int)((num2 + num) / (Math.PI * 2.0) * (double)width + (double)width * 8.5) % width;
				int num4 = (int)(num / Math.PI * (double)height + (double)height * 8.5) % height;
				int num5 = (num3 + num4 * width) * 3;
				float num6 = (float)(int)rgb[num5] / 256f;
				float num7 = (float)(int)rgb[num5 + 1] / 256f;
				float num8 = (float)(int)rgb[num5 + 2] / 256f;
				if (num6 > 0.001f || num7 > 0.001f || num8 > 0.001f)
				{
					list.Add((float)v.X);
					list.Add((float)v.Y);
					list.Add((float)v.Z);
					list.Add(num6);
					list.Add(num7);
					list.Add(num8);
				}
				if (list.Count / 6 >= 10000)
				{
					break;
				}
			}
			if (list.Count / 6 >= 10000)
			{
				break;
			}
		}
		if (list.Count == 0)
		{
			list.AddRange(new _003C_003Ez__ReadOnlyArray<float>(new float[6]));
		}
		return list.ToArray();
	}

	private static Vector4d RotateX(Vector4d v, double a)
	{
		return new Vector4d(v.X, v.Y * Math.Cos(a) - v.Z * Math.Sin(a), v.Y * Math.Sin(a) + v.Z * Math.Cos(a));
	}

	private static Vector4d RotateY(Vector4d v, double a)
	{
		return new Vector4d(v.X * Math.Cos(a) + v.Z * Math.Sin(a), v.Y, (0.0 - v.X) * Math.Sin(a) + v.Z * Math.Cos(a));
	}

	private static Vector4d RotateZ(Vector4d v, double a)
	{
		return new Vector4d(v.X * Math.Cos(a) - v.Y * Math.Sin(a), v.X * Math.Sin(a) + v.Y * Math.Cos(a), v.Z);
	}
}




