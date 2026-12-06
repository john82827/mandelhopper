// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Core;
public sealed record GlobalIlluminationControls(bool Enabled=false,int Samples=8,int Bounces=3,double Intensity=1,double RadianceLimit=10,int Seed=0)
{
 public bool OfficialMonteCarlo {get;init;}
 public bool Volumetric {get;init;}
 public bool UseReflectance {get;init;}
 /// <summary>原版 MC_fog_illumination（GI Settings 的 Fog GI）；只寫入原版參數表，Mandelhopper 引擎沿用 Monte Carlo 設定。</summary>
 public bool FogIllumination {get;init;}
 public void Validate(){if(Samples<1||Samples>1024||Bounces<(OfficialMonteCarlo?0:1)||Bounces>16||!double.IsFinite(Intensity)||Intensity<0||Intensity>100||!double.IsFinite(RadianceLimit)||RadianceLimit<=0||RadianceLimit>(OfficialMonteCarlo?1e10:1e6))throw new ArgumentException("GI requires samples1..1024, bounces1..16, intensity0..100 and positive radiance limit<=1e6.");}
 public float[] Pack(bool interactive){Validate();if(UseReflectance&&!OfficialMonteCarlo)throw new ArgumentException("GI reflectance follows the official Monte Carlo estimator.");return new float[]{Enabled&&!interactive?1:0,Samples,Bounces,(float)Intensity,(float)RadianceLimit,Seed,OfficialMonteCarlo?(UseReflectance?3:1):0,Volumetric?1:0};}
}
public sealed record GlobalIlluminationStatistics(long SecondaryRays,long SurfaceBounces,int LimitedEvaluations,int InvalidEvaluations,double InitializationMilliseconds=0,double ProgramBuildMilliseconds=0,double ProgramWaitMilliseconds=0,string ProgramCache="",int DepthLimitedEvaluations=0,int TraceLimitedEvaluations=0)
{
 public static GlobalIlluminationStatistics? Sum(System.Collections.Generic.IEnumerable<GlobalIlluminationStatistics?> input){long rays=0,hits=0;int limited=0,invalid=0,depth=0,trace=0;bool any=false;foreach(var x in input){if(x is null)continue;any=true;rays+=x.SecondaryRays;hits+=x.SurfaceBounces;limited+=x.LimitedEvaluations;invalid+=x.InvalidEvaluations;depth+=x.DepthLimitedEvaluations;trace+=x.TraceLimitedEvaluations;}return any?new(rays,hits,limited,invalid,DepthLimitedEvaluations:depth,TraceLimitedEvaluations:trace):null;}
}
