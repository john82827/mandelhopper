// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Threading;
namespace Mandelhopper.Backends.OpenCl;
public sealed partial class OpenClMandelbulb{
 [ThreadStatic]static int deferredConstructionDepth;
 readonly object initializationGate=new();Action? pendingInitialization;Func<string>? programSourceFactory;bool initializationDisposed;
 OpenClMandelbulb? initializationOwner,postOnlyEngine;
 static OpenClMandelbulb DeferConstruction(Func<OpenClMandelbulb> create){deferredConstructionDepth++;try{return create();}finally{deferredConstructionDepth--;}}
 OpenClMandelbulb CreateChild(Func<OpenClMandelbulb> create){ObjectDisposedException.ThrowIf(initializationDisposed,this);var child=DeferConstruction(create);child.initializationOwner=this;return child;}
 /// <summary>Preserves constructor family validation without creating an OpenCL context.
 /// Existing render/probe routing decides the final program before first execution.</summary>
 public static OpenClMandelbulb CreateDeferred(GpuDevice device,Action<string>? progress=null,bool boxProgramsOnly=false,bool kleinian4DProgramsOnly=false,bool aboxProgramsOnly=false,int aboxProgramLayout=-1,bool transmissionProgram=false)=>DeferConstruction(()=>new OpenClMandelbulb(device,progress,boxProgramsOnly,kleinian4DProgramsOnly,aboxProgramsOnly,aboxProgramLayout,transmissionProgram));
 public int ProgramInitializationCount{get;private set;}
 public double ProgramInitializationTotalMilliseconds{get;private set;}
 void EnsureGpuProgram(){lock(initializationGate){ObjectDisposedException.ThrowIf(initializationDisposed,this);var initialize=pendingInitialization;if(initialize is not null){pendingInitialization=null;var timer=System.Diagnostics.Stopwatch.StartNew();try{initialize();double elapsed=timer.Elapsed.TotalMilliseconds;for(var owner=this;owner is not null;owner=owner.initializationOwner){owner.ProgramInitializationCount++;owner.ProgramInitializationTotalMilliseconds+=elapsed;}}catch{Dispose();throw;}}for(var owner=initializationOwner;owner is not null;owner=owner.initializationOwner){owner.ProgramCacheHit=ProgramCacheHit;owner.ProgramBinaryFormat=ProgramBinaryFormat;owner.ProgramBuildMilliseconds=ProgramBuildMilliseconds;owner.ProgramWaitMilliseconds=ProgramWaitMilliseconds;owner.ProgramBuildLog=ProgramBuildLog;}}}
 void ReleaseDeferredInitialization(){lock(initializationGate){initializationDisposed=true;pendingInitialization=null;programSourceFactory=null;}postOnlyEngine?.Dispose();postOnlyEngine=null;}
}
