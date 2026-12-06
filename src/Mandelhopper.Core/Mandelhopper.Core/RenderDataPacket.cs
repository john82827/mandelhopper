// SPDX-License-Identifier: GPL-3.0-or-later
using System;
namespace Mandelhopper.Core;
public sealed record RenderDataPacket(RenderFrame Frame,RayCamera Camera,string Units="Model units",string GeometryConvention="Primary representative geometry; first sample/left eye for composed effects"){
 public void Validate(){Camera.Validate();int n=checked(Frame.Width*Frame.Height);if(Frame.Width<1||Frame.Height<1||n>16777216||Frame.Pixels.Length!=checked(n*8))throw new ArgumentException("Invalid render data dimensions.");if(Frame.SurfaceNormals is {} normals&&normals.Length!=n*3)throw new ArgumentException("Invalid normal data.");if(Frame.TransmissionDiagnostics is {} t&&(t.Width!=Frame.Width||t.Height!=Frame.Height||t.Throughput.Length!=n*4))throw new ArgumentException("Mismatched transmission diagnostic map.");if(Frame.SamplingDiagnostics is {} s&&(s.NoisePercent.Length!=n||s.Converged.Length!=n||s.PathRisk.Length!=n))throw new ArgumentException("Mismatched sampling map.");}
 public static RenderDataPacket Capture(RenderFrame frame,RayCamera camera,string units){
  // Stereo compositions currently retain only representative optical maps; never mislabel them as full-size data.
  int n=frame.Width*frame.Height;
  var clean=frame with{SurfaceNormals=frame.SurfaceNormals?.Length==n*3?frame.SurfaceNormals:null,TransmissionDiagnostics=frame.TransmissionDiagnostics is {} d&&d.Width==frame.Width&&d.Height==frame.Height?d:null,SamplingDiagnostics=frame.SamplingDiagnostics?.NoisePercent.Length==n?frame.SamplingDiagnostics:null};
  var packet=new RenderDataPacket(clean,camera,units);packet.Validate();return packet;
 }
 public bool IsHit(int i){int k=i*8;return float.IsFinite(Frame.Pixels[k+4])&&Frame.Pixels[k+4]>=0&&float.IsFinite(Frame.Pixels[k+5])&&float.IsFinite(Frame.Pixels[k+6])&&float.IsFinite(Frame.Pixels[k+7]);}
 public Vector4d Position(int i){int k=i*8;return new(Frame.Pixels[k+5],Frame.Pixels[k+6],Frame.Pixels[k+7]);}
 public bool TryNormal(int i,out Vector4d normal){normal=default;if(!IsHit(i))return false;if(Frame.SurfaceNormals is {} ns){normal=new(ns[i*3],ns[i*3+1],ns[i*3+2]);if(normal.IsFinite&&normal.Length>1e-10){normal=normal.Unit;return true;}}
  int x=i%Frame.Width,y=i/Frame.Width;var p=Position(i);double depth=Frame.Pixels[i*8+4];
  bool Neighbour(int xx,int yy,out Vector4d q){q=default;if(xx<0||xx>=Frame.Width||yy<0||yy>=Frame.Height)return false;int j=yy*Frame.Width+xx;if(!IsHit(j)||Math.Abs(Frame.Pixels[j*8+4]-depth)>Math.Max(.05,Math.Abs(depth)*.05))return false;q=Position(j);return true;}
  Vector4d dx,dy;if(Neighbour(x+1,y,out var right))dx=right-p;else if(Neighbour(x-1,y,out var left))dx=p-left;else return false;
  if(Neighbour(x,y+1,out var down))dy=down-p;else if(Neighbour(x,y-1,out var up))dy=p-up;else return false;
  normal=Vector4d.Cross(dx,dy);if(!normal.IsFinite||normal.Length<1e-10)return false;normal=normal.Unit;if(Vector4d.Dot(normal,p-Camera.Eye)>0)normal=normal*-1;return true;
 }
 public RenderPixelSample Sample(double u,double v){Validate();if(!double.IsFinite(u)||!double.IsFinite(v)||u<0||u>1||v<0||v>1)throw new ArgumentException("U,V must be finite values in0..1 (top-left origin).");int x=Math.Min(Frame.Width-1,(int)(u*Frame.Width)),y=Math.Min(Frame.Height-1,(int)(v*Frame.Height)),i=y*Frame.Width+x,k=i*8;bool hit=IsHit(i),hasNormal=TryNormal(i,out var normal);var point=hit?Position(i):default;var map=Frame.TransmissionDiagnostics;return new(hit,x,y,point,normal,hasNormal,hit?Frame.Pixels[k+4]:double.NaN,hit?(point-Camera.Eye).Length:double.NaN,new(Frame.Pixels[k],Frame.Pixels[k+1],Frame.Pixels[k+2],Frame.Pixels[k+3]),map is null?null:new double[]{map.Throughput[i*4],map.Throughput[i*4+1],map.Throughput[i*4+2],map.Throughput[i*4+3]},Frame.SamplingDiagnostics is {} s?s.NoisePercent[i]:null,Frame.SamplingDiagnostics is {} t?t.PathRisk[i]:null);}
 public RenderDataMeasurement Measure(double ua,double va,double ub,double vb){var a=Sample(ua,va);var b=Sample(ub,vb);if(!a.Hit||!b.Hit)throw new ArgumentException("Both selected pixels must hit a surface.");return new(a,b,(b.Position-a.Position).Length,b.RayDepth-a.RayDepth,a.HasNormal&&b.HasNormal?Math.Acos(Math.Clamp(Vector4d.Dot(a.Normal,b.Normal),-1,1))*180/Math.PI:null);}
}
public sealed record RenderPixelSample(bool Hit,int X,int Y,Vector4d Position,Vector4d Normal,bool HasNormal,double RayDepth,double EyeDistance,Vector4d Color,double[]? ResidualThroughput,double? NoisePercent,bool? PathRisk);
public sealed record RenderDataMeasurement(RenderPixelSample A,RenderPixelSample B,double Distance,double DepthDifference,double? NormalAngleDegrees);
public sealed record SamplingDiagnosticMap(float[] NoisePercent,bool[] Converged,bool[] PathRisk);
