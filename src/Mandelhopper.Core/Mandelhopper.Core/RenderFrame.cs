using System.Linq;

namespace Mandelhopper.Core;

public sealed record RenderFrame(int Width, int Height, float[] Pixels)
{
    public string? ProgressStage {get;init;}
    public GlobalIlluminationStatistics? GlobalIlluminationStatistics { get; init; }
	public TransmissionStatistics? TransmissionStatistics { get; init; }
 public float[]? SurfaceNormals { get; init; }
 public SamplingStatistics? SamplingStatistics { get; init; }
 public SamplingDiagnosticMap? SamplingDiagnostics { get; init; }
 public SamplingFilmState? SamplingFilm {get;init;}
 public TransmissionDiagnosticMap? TransmissionDiagnostics { get; init; }
 /// <summary>Surface contribution exported for a pending screen-space AO pass.</summary>
 [System.Text.Json.Serialization.JsonIgnore]
 public float[]? ScreenSpaceSurface { get; init; }
	public int HitCount => Enumerable.Range(0, checked(Width * Height)).Count((int i) => Pixels[8 * i + 3] > 0f);
}

/// <summary>Unfiltered linear film scratch for bounded large-image processing.</summary>
public sealed record SamplingFilmState(float[] Variance,float[] FilterVariance,bool[] Capped,float[]? InverseDepth,float[]? NormalMean);

public sealed record TransmissionStatistics(int InterfaceLimitPixels,int InteriorStepLimitPixels,int ExteriorStepLimitPixels,int InteriorDistanceLimitPixels,long InterfaceEvents,long MarchSteps,int RayBudgetPixels=0,int? TerminatedPixels=null,int ImmediateHitPixels=0,int InterfaceFailurePixels=0,int StrongDepthLimitPixels=0,double DepthThroughputSum=0,double RayThroughputSum=0,double StepThroughputSum=0,double InterfaceThroughputSum=0,int ShadowLimitPixels=0,int ShadowInterfaceFailurePixels=0,int MediumLimitPixels=0){public int UnresolvedPixels=>TerminatedPixels??(InterfaceLimitPixels+InteriorStepLimitPixels+ExteriorStepLimitPixels+InteriorDistanceLimitPixels+RayBudgetPixels);}

public sealed record TransmissionDiagnosticMap(int Width,int Height,float[] Throughput);
