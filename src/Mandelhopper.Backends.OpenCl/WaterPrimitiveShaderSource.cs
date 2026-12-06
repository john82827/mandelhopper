// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Backends.OpenCl;
internal static class WaterPrimitiveShaderSource{
 internal static string Build(string source){const string anchor="    else if(kind==3){distance=length(p)";if(source.Split(anchor,StringSplitOptions.None).Length!=2)throw new InvalidOperationException("Water primitive shader anchor drifted.");const string branch="""
    else if(kind==2){float len=s[k+36],amp=len*s[k+37];distance=p.z;if(distance<amp*10.0f){float phase=-s[k+39]*s[k+41]*0.1f,waveX=0.0f,waveY=0.0f,freq=1.0f,p2=0.05f;p.x+=phase*0.05f*(s[k+40]*3.0f-3.0f);for(int i=1;i<=(int)s[k+38];i++){float p3=freq*p2,shift=phase/(i/2.697f+1.0f);float wx=sin(i+0.4f*waveX*p3+sin(0.23f*p.y/len*p3+shift*0.134f*p3)+p.x/len*p3+shift*p3)/freq;float wy=cos(i+0.4f*waveY*p3+sin(p.x/len*p3+shift*0.0179f*p3)+0.23f*p.y/len*p3+shift*0.023f*p3)/freq;waveX+=wx;waveY+=wy;p2+=(1.0f-p2+0.5f*sin(shift*0.0323f))*0.7f;freq*=1.872f;}distance+=(waveX+waveY)*amp;}if(s[k+15]!=0.0f)distance=fabs(distance);distance-=s[k+16];}
""";
 return source.Replace(anchor,branch+"\n"+anchor,StringComparison.Ordinal).Replace("(kind==3 || kind==4 || kind==7","(kind==2 || kind==3 || kind==4 || kind==7",StringComparison.Ordinal);
 }
}
