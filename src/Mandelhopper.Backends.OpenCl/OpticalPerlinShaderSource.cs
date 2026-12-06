// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Text.RegularExpressions;
namespace Mandelhopper.Backends.OpenCl;

internal static class OpticalPerlinShaderSource
{
    internal static string Build(string source)
    {
        if(!source.Contains("float3 transWeight=",StringComparison.Ordinal))return source;
        string storage=source.Contains("MhSample mh_eval_graph(float3 point,__global",StringComparison.Ordinal)
            ?"__global const float":"__constant float";
        const string helpers="""
int mh_optical_noise_start(MH_C_STORAGE*c,int ts,int channel){
 int root=mh_optical_root(c,ts);
 if(root<0||c[root+63]<=0)return -1;
 int start=(int)c[root+63]+channel*532;
 return c[start]!=0.0f&&c[start+13]!=0.0f?start:-1;
}
float3 mh_optical_noise_color(float3 point,MH_C_STORAGE*c,__global const float*cam,int ts,float3 color,int volume){
 int start=mh_optical_noise_start(c,ts,0);
 if(start<0)return color;
 float value=mh_fractal_perlin(point,c,start);
 if(c[start+15]!=0.0f)value=1.0f-value;
 float3 modulation=(float3)(value);
 int root=mh_optical_root(c,ts),gradient=(int)c[root+62];
 if(gradient>0&&c[gradient]!=0.0f)modulation=mh_gradient_value(value,c,cam,gradient,modulation);
 float intensity=c[start+(volume?528:14)];
 return color*(modulation*intensity+(1.0f-intensity));
}
float mh_optical_noise_surface_alpha(float3 point,MH_C_STORAGE*c,int ts,float transparency){
 int start=mh_optical_noise_start(c,ts,1);
 if(start<0)return transparency;
 float value=mh_fractal_perlin(point,c,start);
 if(c[start+15]!=0.0f)value=1.0f-value;
 return transparency*(1.0f-clamp(value*c[start+14],0.0f,1.0f));
}
float mh_optical_noise_interior_alpha(float3 point,float3 endpoint,MH_C_STORAGE*c,int ts,float transparency){
 int start=mh_optical_noise_start(c,ts,1);
 if(start<0)return transparency;
 int root=mh_optical_root(c,ts),colorStart=(int)c[root+63];
 // Pinned ray_recursion.cl uses the saved surface noise in the inverted branch.
 // AuxShadow uses its local sample instead, so these two laws remain separate.
 float value=c[colorStart+15]!=0.0f?1.0f-mh_fractal_perlin(endpoint,c,start):mh_fractal_perlin(point,c,start);
 float alpha=1.0f-clamp(value*c[start+528],0.0f,1.0f);
 return transparency*(1.0f-alpha)+alpha+1e-6f;
}
float mh_optical_noise_volume_alpha(float3 point,MH_C_STORAGE*c,int ts,float transparency){
 int start=mh_optical_noise_start(c,ts,1);
 if(start<0)return transparency;
 float value=mh_fractal_perlin(point,c,start);
 // Pinned 2.34 ray_recursion.cl/AuxShadow use the color inversion flag here.
 int root=mh_optical_root(c,ts),colorStart=(int)c[root+63];
 if(c[colorStart+15]!=0.0f)value=1.0f-value;
 float alpha=1.0f-clamp(value*c[start+528],0.0f,1.0f);
 return transparency*(1.0f-alpha)+alpha+1e-6f;
}
""";
        string body=helpers.Replace("MH_C_STORAGE",storage,StringComparison.Ordinal);
        int kernel=source.IndexOf("__kernel void render_fast(",StringComparison.Ordinal);
        if(kernel<0)throw new InvalidOperationException("Optical Perlin kernel boundary missing.");
        source=source.Insert(kernel,body+"\n");
        var scene=Regex.Match(source,@"int mh_scene_start\([^\r\n]+\}");
        if(!scene.Success)throw new InvalidOperationException("Optical Perlin declarations boundary missing.");
        string declarations="\nfloat3 mh_optical_noise_color(float3 point,"+storage+"*c,__global const float*cam,int ts,float3 color,int volume);"
            +"\nfloat mh_optical_noise_surface_alpha(float3 point,"+storage+"*c,int ts,float transparency);"
            +"\nfloat mh_optical_noise_interior_alpha(float3 point,float3 endpoint,"+storage+"*c,int ts,float transparency);"
            +"\nfloat mh_optical_noise_volume_alpha(float3 point,"+storage+"*c,int ts,float transparency);\n";
        source=source.Insert(scene.Index+scene.Length,declarations);
        const string surface="float tw=surfaceTransmission*reflectanceN";
        source=Replace(source,surface,
            "transparencyColor=mh_optical_noise_color(point,c,cam,textureStart,transparencyColor,0);"
            +"surfaceTransmission=mh_optical_noise_surface_alpha(point,c,textureStart,surfaceTransmission);\n        "+surface);
        const string interior="float opacity=fmin((-1.0f+1.0f/transparency)*step,1.0f);*emission=";
        source=Replace(source,interior,
            "color=mh_optical_noise_color(point,c,cam,ts,color,1);"
            +"transparency=mh_optical_noise_interior_alpha(point,endpoint,c,ts,transparency);\n  "+interior);
        source=Replace(source,"float transparency=gradient*(lightVolume?",
            "gradient=mh_optical_noise_volume_alpha(samplePoint,owner,ts,gradient);float transparency=gradient*(lightVolume?");
        return OfficialSurfaceSubsurfaceShaderSource.Build(OfficialOpticalTraversalShaderSource.Build(ReflectancePerlinShaderSource.Build(source)));
    }

    static string Replace(string source,string anchor,string replacement)
    {
        if(!source.Contains(anchor,StringComparison.Ordinal))
            throw new InvalidOperationException("Optical Perlin boundary missing: "+anchor);
        return source.Replace(anchor,replacement,StringComparison.Ordinal);
    }
}
