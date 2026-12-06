// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Text.RegularExpressions;

namespace Mandelhopper.Backends.OpenCl;

internal static class ShadowMediaShaderSource
{
    internal static string LimitCompositeInlining(string source)
    {
        // These paths call the same field evaluator from the main kernel, GI
        // and volume shadows. Keep that code shared across the call sites.
        const string definitions = @"(?m)^(?:float[234]? |__(?:global const|constant) float\*)(?:mh_trans_distance|mh_trans_normal|mh_object_material_at|mh_object_image_bump|mh_optical_image|mh_material_uv)\([^;{}]*\)\s*\{";
        return Regex.Replace(source,definitions,m=>"__attribute__((noinline)) "+m.Value);
    }

    // The same shader_aux_shadow.cl media terms are used for fog, surface and
    // interior light rays. Opacity is accumulated in native per-medium order.
    internal const string SampleSignature="float mh_shadow_media_sample(float total,float3 point,float distance,int iters,float detail,float step,float fade,__constant float*c,int cs,int mask,__constant float*g,float*cloudDistance)";
    internal const string MaskSignature="int mh_shadow_media_mask(__constant float*c,int cs)";
    internal const string Helpers=MaskSignature+"""
{
 return (c[62]!=0?1:0)|(c[47]!=0&&c[24]!=0?2:0)|(c[42]!=0&&c[23]!=0?4:0)|(c[cs]!=0?8:0);
}

"""+SampleSignature+"""
{
 float opacity;
 if(mask&1){
  float q=fmax(((float)iters-c[64])/c[3],0.0f);if(iters>c[65])q*=fmax(c[65]+1.0f-iters,0.0f);
  opacity=clamp(q*q*step*c[63],0.0f,1.0f);
  if(opacity>0.0f&&mh_has_iteration_fog_mask(g)&&!mh_iteration_fog_mask_allows(point,g,detail))opacity=0.0f;
  opacity=fmin(opacity*fade,1.0f);total=opacity+(1.0f-opacity)*total;
 }
 if(mask&2){
  float shifted=fabs(distance-c[61])+.1f*c[61],density=step*c[60]/(shifted*shifted+c[60]*c[60]);
  opacity=clamp(.3f*c[48]*density/(1.0f+c[48]*density)-.001f,0.0f,1.0f);
  opacity=fmin(opacity*fade,1.0f);total=opacity+(1.0f-opacity)*total;
 }
 if(mask&4){opacity=fmin(step/c[43]*fade,1.0f);total=opacity+(1.0f-opacity)*total;}
 if(mask&8){mh_cloud_opacity(point,distance,detail,c,cs,&opacity,cloudDistance);opacity=fmin(opacity*step*fade,1.0f);total=opacity+(1.0f-opacity)*total;}
 return total;
}
""";

    internal static string Attach(string source,bool transmission)
    {
        source=Replace(source,"c[cloudStart]!=0.0f?fmin(dist,lastCloudDistance):dist","(cam[31]==0.0f&&c[cloudStart]!=0.0f)?fmin(dist,lastCloudDistance):dist");
        // Apply the same cloud gate wherever a generated marcher retains
        // cloud-dependent step jitter. Some variants eliminate that branch.
        source=source.Replace("||c[cloudStart]!=0.0f)step*=",
            "||(cam[31]==0.0f&&c[cloudStart]!=0.0f))step*=",StringComparison.Ordinal);
        if(transmission && source.Contains("void mh_gi_ray(",StringComparison.Ordinal))
        {
            // This variant calls the full orbit evaluator from primary, optical
            // and both GI paths. Retain a single shared DE function in its IR.
            source=Replace(source,"float mh_base_distance_iters(","__attribute__((noinline)) float mh_base_distance_iters(");
            source=Replace(source,"void mh_gi_ray(","__attribute__((noinline)) void mh_gi_ray(");
        }
        return transmission?AttachOptical(source):AttachOpaque(source);
    }

    private static string AttachOpaque(string source)
    {
        // The MC direction has already been sampled by the existing light
        // builder. Keep that draw and reuse the media marcher for fog shadows.
        const string pattern=@"float3 sp=point\+(?<direction>light|auxLight|shadowLight)\*si\+\(pkSurface\?normal\*\(2\.0f\*threshold\):\(float3\)\(0\)\);(?<loop>for\(int sj=0;.*?)(?<finish>shadow=softRange>0\.0f\?1\.0f-maxSoft:shadowTemp;|if\(softRange>0\.0f\)auxShadow=1\.0f-maxSoft;)";
        int main=source.IndexOf("__kernel void render_fast(",StringComparison.Ordinal);
        if(main<0||Regex.Matches(source[main..],pattern).Count!=2)throw new InvalidOperationException("Surface media shadow anchors drifted.");
        return Regex.Replace(source,pattern,m=>{
            bool aux=m.Groups["finish"].Value.StartsWith("if(",StringComparison.Ordinal);
            string direction=m.Groups["direction"].Value;
            string target=aux?"auxShadow":"shadow",limit=aux?"lightDistance":"maxDistance",penetration=aux?"c[lk+33]":"c[122]";
            return $"float3 sp=point+{direction}*si+(pkSurface?normal*(2.0f*threshold):(float3)(0));"
                +$"if(cam[31]>0&&mh_shadow_media_mask(c,cloudStart)){{{target}=mh_official_media_shadow(sp-{direction}*si,{direction},{limit},threshold,softRange,(int){penetration},1.0f,0,c,textureStart,displacementTexture,cam,0);}}else{{"
                +m.Groups["loop"].Value+m.Groups["finish"].Value+"}";
        });
    }

    private static string AttachOptical(string source)
    {
        int start=source.IndexOf("float3 mh_trans_shadow(",StringComparison.Ordinal);
        int end=start<0?-1:source.IndexOf("float3 mh_trans_normal(",start,StringComparison.Ordinal);
        if(start<0||end<0)throw new InvalidOperationException("Optical media shadow boundary drifted.");
        // Surface and GI both call the same marcher. Keep its nested DE and
        // texture work out of each call site's NVIDIA optimization pass.
        string body="__attribute__((noinline)) "+source[start..end];
        body=Replace(body,"__private int* failures) {","__private int* failures,__global const float*cam) {\n int cs=ts+54+(int)c[ts+53]*35+786+2112+70,mediaMask=cam[31]>0?mh_shadow_media_mask(c,cs):0;float mediaOpacity=0.0f,lastCloudDistance=1e6f;");
        body=Replace(body,"if(!mh_object_material_context(c,ts)&&c[tr]>=1.0f", "if(mediaMask==0&&!mh_object_material_context(c,ts)&&c[tr]>=1.0f");
        body=Replace(body,"float d=mh_trans_distance(p,c,ts,tex,threshold,inside);","int iters=0;float d=mediaMask&&!inside?mh_distance_iters(p,c,&iters,ts,tex,threshold,0):mh_trans_distance(p,c,ts,tex,threshold,inside);");
        body=Replace(body,"if(nextInside)weight*=exp(","if(mediaMask){int oi=iters;float od=inside?mh_distance_iters(p,c,&oi,ts,tex,threshold,0):d;mediaOpacity=mh_shadow_media_sample(mediaOpacity,p,od,oi,threshold,fmin(offset,limit-travelled),(limit-travelled)/limit,c,cs,mediaMask,c+mh_scene_start(c,ts),&lastCloudDistance);}\n   if(nextInside)weight*=exp(");
        body=Replace(body,"  if(inside)weight*=exp(","  if(mediaMask){int oi=iters;float od=inside?mh_distance_iters(p,c,&oi,ts,tex,threshold,0):d;mediaOpacity=mh_shadow_media_sample(mediaOpacity,p,od,oi,threshold,step,(limit-travelled)/limit,c,cs,mediaMask,c+mh_scene_start(c,ts),&lastCloudDistance);if(mediaOpacity>=1.0f)return (float3)(0);}\n  if(inside)weight*=exp(");
        body=body.Replace("?weight:(float3)(0)","?weight*(1.0f-mediaOpacity):(float3)(0)",StringComparison.Ordinal);
        string calls=source[end..];
        if(!calls.Contains("tr,&shadowFailures);",StringComparison.Ordinal))throw new InvalidOperationException("Optical media shadow call boundary drifted.");
        calls=calls.Replace("tr,&shadowFailures);","tr,&shadowFailures,cam);",StringComparison.Ordinal);
        return source[..start]+MaskSignature+";\n"+SampleSignature+";\n"+body+calls;
    }

    private static string Replace(string source,string anchor,string replacement)
    {
        if(!source.Contains(anchor,StringComparison.Ordinal))throw new InvalidOperationException("Shadow media anchor drifted: "+anchor);
        return source.Replace(anchor,replacement,StringComparison.Ordinal);
    }
}

public sealed partial class OpenClMandelbulb
{
    private enum CompositeTextureGeometry { General, NoDisplacement, ObjectDisplacement }
    private readonly CompositeTextureGeometry textureGeometry;
    private OpenClMandelbulb? compositeRegularTextureEngine,compositeDisplacedTextureEngine;

    private static string OmitInactiveTextureGeometry(string source)
    {
        source=ReplaceOfficialBody(source,"float mh_apply_displacement(","return fmax(distance,0.0f);");
        // Start at the cube-orbit definitions, after the coordinate prototypes.
        int definitions=source.IndexOf("// compute_fractal.cl calcModeCubeOrbitTrap",StringComparison.Ordinal);
        if(definitions<0)throw new InvalidOperationException("Texture Fractalization definitions missing.");
        string textureSource=ReplaceOfficialBody(source[definitions..],"int mh_texture_binding(","return -1;");
        textureSource=ReplaceOfficialBody(textureSource,"float4 mh_texture_fractal(","return (float4)(point,1);");
        return source[..definitions]+textureSource;
    }

    private OpenClMandelbulb GetCompositeTextureEngine(CompositeTextureGeometry geometry)
    {
        ref var engine=ref (geometry==CompositeTextureGeometry.ObjectDisplacement?ref compositeDisplacedTextureEngine:ref compositeRegularTextureEngine);
        return engine??=CreateChild(()=>new OpenClMandelbulb(
            Device,initializationProgress,BoxProgramsOnly,Kleinian4DProgramsOnly,AboxProgramsOnly,AboxProgramLayout,
            transmissionProgram,giProgram,nineHybridProgram,fogFixedProgram,fogFixedIterations,officialFormulaIds,
            extendedOfficialExitPolicy,visibleLightProgram,hybridColorProgram,alignedLightingProgram,fogSamplingProgram,
            extendedVisibleProgram,fieldLimitsProgram,coloredReflectionProgram,deltaPrecisionProgram,linearDeOffsetProgram,
            spatialControlsProgram,volumeLightingProgram,iridescenceProgram,cameraDispersionProgram,stereoProgram,
            volumeFogGiProgram,textureGeometry:geometry));
    }
}
