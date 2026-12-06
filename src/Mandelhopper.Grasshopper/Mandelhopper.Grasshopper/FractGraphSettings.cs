// SPDX-License-Identifier: GPL-3.0-or-later
using System;using System.Collections;using System.Collections.Generic;using System.Linq;using System.Reflection;
using Grasshopper.Kernel;using Grasshopper.Kernel.Parameters;
using Mandelhopper.Core;
namespace Mandelhopper.Grasshopper;

internal sealed partial class FractGraphBuilder
{
 static string Key(string n)=>new(n.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
 static readonly Dictionary<string,string> Aliases=new(StringComparer.Ordinal){
  ["rotation"]="RotationDegrees",["random"]="ScreenSpaceRandom",["relativetocamera"]="RelativeToCamera",["normalsmoothness"]="Smoothness",["defactor"]="DeFactor",["distancemethod"]="PolynomialDistanceMethod",["surface"]="Surface",["basicfog"]="Basic",["distancefog"]="Distance",["iterationfog"]="Iteration",["volumevisibility"]="VolumetricVisibility",["volumestepfactor"]="VolumetricStepFactor",["cloudlightboost"]="CloudsLightsBoost",["softshadowcone"]="SoftShadowConeDegrees",["ior"]="IndexOfRefraction",["sizeorradius"]="Dimensions",["officialdistance rules"]="OfficialEvaluation",
  ["coloringalgorithm"]="Algorithm",["color4d"]="Color4D",["noiseseed"]="Seed",["randomseed"]="Seed",["noiseiterations"]="Iterations",["color4denabled"]="Color4D",["scattering"]="Scattering",["maxsamples"]="MaximumSamples",["noisepersent"]="NoisePercent",["viewportalpha"]="Alpha",["tuberadius"]="TorusTubeRadius",["ringlpow"]="TorusRadiusLPow",["tubelitpow"]="TorusTubeRadiusLPow",["tubelp ow"]="TorusTubeRadiusLPow",["tubelpow"]="TorusTubeRadiusLPow",["prismangle"]="PrismAngleDegrees",["triangleheight"]="PrismTriangleHeight",["seedsperpixel"]="SamplesPerPixel",["colormixing"]="ColorMix",["caps"]="CylinderCaps",["imageadjustments"]="Image",["orbitweight"]="OrbitTrapWeight",["auxiliaryweight"]="AuxiliaryColorWeight",["hybridauxiliaryweight"]="HybridAuxiliaryColorWeight",["radius1e13"]="RadiusDivide1e13",["radiusde"]="RadiusDivDe",["radiusde1e13"]="RadiusDivDeDivide1e13",["radiusdesquared"]="RadiusDivDeSquared",["radiusdeweight"]="RadiusDivDeWeight",["auxiliarycolorweight"]="Auxiliary",["enablehybridweights"]="Enabled",["orbittrapweight"]="OrbitTrap",["filllight"]="FillColor",["random"]="ScreenSpaceRandom",["lightmaprotation"]="LightMapRotationDegrees",["tune"]="FastTune",["colorone"]="Color1",["colortwo"]="Color2",["surfacedistance"]="MaximumSurfaceDistance",["coneangle"]="ConeAngleDegrees",["conesoftangle"]="ConeSoftAngleDegrees",["horizontalangle"]="ProjectionHorizontalAngleDegrees",["verticalangle"]="ProjectionVerticalAngleDegrees",["position"]="Center",["officialsurfacecolor"]="OfficialSurfaceColoring",["noiseiterations"]="Octaves",["environmentmappath"]="EnvironmentPath",["lightingsamplestride"]="Stride",["color1maxiter"]="Color1MaxIterations",["color2maxiter"]="Color2MaxIterations",["interiorcolor"]="Color",["interiortransparency"]="Transparency",["noisetargetpercent"]="NoisePercent",["samplingseed"]="Seed",["samplingtimelimit"]="TimeLimitSeconds",["materialdispersiongain"]="DispersionGain",["spectralsampling"]="SpectralMode",["rayleighblue"]="Blue",["miered"]="Red",["pathdepth"]="Depth",["maximumrays"]="Rays",["reflectioncolor"]="Color",["reflectionior"]="Ior",["constantdethreshold"]="ConstantThreshold",["dethreshold"]="Threshold",["advancedquality"]="Advanced",["absolutestepminimum"]="AbsoluteMinimumStep",["absolutestepmaximum"]="AbsoluteMaximumStep",["relativestepminimum"]="RelativeMinimumStep",["relativestepmaximum"]="RelativeMaximumStep",["sampling"]="Sampling",["interiormedium"]="InteriorMedium",["transparencygradient"]="ColorGradient",["transparencycolortexture"]="ColorTexture",["transparencyalphatexture"]="AlphaTexture",["transparencycolorperlin"]="ColorPerlin",["transparencyalphaperlin"]="AlphaPerlin"
 };
 static (bool Found,object? Value) Get(object target,string name,int depth=0)
 {
  if(depth>3)return(false,null);string key=Key(name);var exact=target.GetType().GetProperties().FirstOrDefault(p=>Key(p.Name)==key);if(exact is not null){var value=exact.GetValue(target);if(value is not null)return(true,value);}if(Aliases.TryGetValue(key,out var alias))key=Key(alias);
  var props=target.GetType().GetProperties(BindingFlags.Public|BindingFlags.Instance);
  var p=props.FirstOrDefault(p=>Key(p.Name)==key)??props.FirstOrDefault(p=>Key(p.Name)=="effective"+key);
  if(p is not null){var v=p.GetValue(target);if(v is null){var effective=props.FirstOrDefault(x=>Key(x.Name)=="effective"+key);v=effective?.GetValue(target);}return(true,v);}
  foreach(string wrapper in new[]{"Controls","Gradient","Source","Field","Channel","RandomDistribution"}){
   var parent=props.FirstOrDefault(p=>p.Name==wrapper)?.GetValue(target);if(parent is not null){var result=Get(parent,name,depth+1);if(result.Found)return result;}
  }
  return(false,null);
 }
 static Type? ModelType(IGH_Param param)
 {
  for(Type? t=param.GetType();t is not null;t=t.BaseType)if(t.IsGenericType&&t.GetGenericTypeDefinition()==typeof(GH_PersistentParam<>))return t.GetGenericArguments()[0].GetProperty("Value")?.PropertyType;
  return null;
 }
 static readonly Dictionary<Type,Type> Preferred=new(){
  [typeof(CapturePreset)]=typeof(CapturePresetSettings),[typeof(MaterialControls)]=typeof(MaterialSettings),[typeof(RenderControls)]=typeof(RayMarchSettings),[typeof(FogControls)]=typeof(FogSettings),[typeof(CameraEffectsControls)]=typeof(CameraEffectsSettings),[typeof(SceneLightingSetting)]=typeof(LightingSettings),[typeof(GradientLayerControls)]=typeof(GradientLayerSettings)
 };
 static readonly Dictionary<Type,Type> ComponentCache=new();
 static Type ComponentFor(Type model)
 {
  if(ComponentCache.TryGetValue(model,out var cached))return cached;
  if(Preferred.TryGetValue(model,out var chosen))return chosen;
  var choices=typeof(MaterialSettings).Assembly.GetExportedTypes().Where(t=>!t.IsAbstract&&typeof(GH_Component).IsAssignableFrom(t)&&t.Name.EndsWith("Settings",StringComparison.Ordinal)&&t.GetConstructor(Type.EmptyTypes)!=null).Where(t=>{
   var c=(GH_Component)Activator.CreateInstance(t)!;return c.Exposure!=GH_Exposure.hidden&&!c.Name.StartsWith("Fract ",StringComparison.Ordinal)&&!c.Name.Contains("Capture",StringComparison.Ordinal)&&c.Params.Output.Count==1&&ModelType(c.Params.Output[0])==model;
  }).ToArray();
  if(choices.Length!=1)throw new NotSupportedException("Settings binding requires an explicit component for "+model.Name+": "+string.Join(",",choices.Select(t=>t.Name)));
  ComponentCache[model]=choices[0];return choices[0];
 }
 static Type ComponentForValue(object value)=>value switch{
  LightingControls=>typeof(DirectionalLightSettings),
  AuxiliaryLightingControls a=>a.RandomDistribution is not null&&a.Lights.Length==0?typeof(RandomLightsSettings):typeof(AuxiliaryLightsSettings),
  AmbientOcclusionControls a=>a.Mode switch{AmbientOcclusionMode.Fast=>typeof(FastAmbientOcclusionSettings),AmbientOcclusionMode.ScreenSpace=>typeof(ScreenSpaceAmbientOcclusionSettings),_=>typeof(MultipleRaysAmbientOcclusionSettings)},
  AuxiliaryLightControls a=>a.Type switch{AuxiliaryLightType.Directional=>typeof(AuxiliaryDirectionalLightSettings),AuxiliaryLightType.Projection=>typeof(ProjectionLightSettings),AuxiliaryLightType.Beam=>typeof(BeamLightSettings),AuxiliaryLightType.Spot=>typeof(SpotLightSettings),_=>typeof(PointLightSettings)},
  _=>ComponentFor(value.GetType())};
 internal string[] MappingGaps(){var gaps=new HashSet<string>();var seen=new HashSet<string>();
  void Visit(object? value,string path){if(value is null)return;if(value is IEnumerable list&&value is not string){foreach(var item in list)Visit(item,path+"[]");return;}
   if(value is bool or int or long or float or double or string or Vector4d||value.GetType().IsEnum)return;
   string identity=value.GetType().Name+"/"+path;if(!seen.Add(identity))return;
   GH_Component component;try{component=(GH_Component)Activator.CreateInstance(ComponentForValue(value))!;}catch(NotSupportedException e){gaps.Add(e.Message);return;}
   if(value is MaterialControls m){var inputs=MaterialInputs(m,scene.Preset!.Coloring??new());for(int i=0;i<inputs.Length;i++)Visit(inputs[i],component.Name+"."+component.Params.Input[i].Name);return;}
   foreach(var input in component.Params.Input){var result=Resolve(value,input.Name);if(!result.Found&&!input.Optional)gaps.Add(value.GetType().Name+" => "+component.Name+"."+input.Name);if(result.Found)Visit(result.Value,component.Name+"."+input.Name);}
  }
  Visit(scene.Preset,"Preset");return gaps.OrderBy(x=>x,StringComparer.Ordinal).ToArray();
 }
 readonly Dictionary<object,IGH_Param> settingReferences=new(ReferenceEqualityComparer.Instance);
 internal IGH_Param Settings(object value,string path)
 {
  if(settingReferences.TryGetValue(value,out var shared))return shared;
  if(value is MaterialControls material)return Material(material,MaterialColoring(material),path);
  var type=ComponentForValue(value);var c=canvas.Component(type,path);BindProperties(c,value,path);settingReferences[value]=c.Params.Output[0];return c.Params.Output[0];
 }
 void BindProperties(GH_Component c,object value,string path)
 {
  for(int i=0;i<c.Params.Input.Count;i++){
   var input=c.Params.Input[i];var result=Resolve(value,input.Name);if(!result.Found){if(input.Optional)continue;throw new NotSupportedException(path+" / "+c.Name+"."+input.Name+" has no canonical property binding ("+value.GetType().Name+").");}
   if(result.Value is null)continue;BindValue(c,i,result.Value,path+"."+input.Name);
  }
 }
 void BindValue(GH_Component c,int index,object value,string path)
 {
  var input=c.Params.Input[index];
  if(value is int selected&&input is Param_Integer){
   (string,int)[]? choices=null;
   foreach(var f in c.GetType().GetFields(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static))if(f.FieldType==typeof((string,int)[])&&(Key(f.Name)==Key(input.Name)||Key(f.Name)==Key(input.Name)+"s"||Key(input.Name)=="type"&&f.Name=="Types"||Key(input.Name)=="mode"&&f.Name=="Modes"||Key(input.Name)=="mapping"&&f.Name=="Mappings"))choices=((string,int)[]?)f.GetValue(null);
   if(c is NativeLensAuthoringSettings&&input.Name=="Mode")choices=new[]{("Viewport / Perspective",0),("Fisheye",1),("Equirectangular",2),("Cut Fisheye",3)};
   if(c is PrimaryMcAuthoringSettings&&input.Name=="Denoiser Strength")choices=new[]{("Light",0),("Medium",1),("Strong",2),("Extreme",3)};
   if(c is NineSlotHybridComponent&&index==5)choices=new[]{("Inherit D",-1),("Preferred",0),("Force Delta",1),("Force Analytic",2)};
   if(c is NineSlotHybridComponent&&index==6)choices=new[]{("Preferred",0),("Linear",1),("Logarithmic",2),("Pseudo Kleinian",3),("Jos Kleinian",4),("Custom",5),("Max Axis",6)};
   if(choices is not null&&choices.Any(x=>x.Item2==selected)){canvas.Wire(c,index,canvas.Choices(path,choices.Select(x=>(x.Item1,x.Item2.ToString(System.Globalization.CultureInfo.InvariantCulture))),selected.ToString(System.Globalization.CultureInfo.InvariantCulture)),path);return;}
  }
  if(input is Param_Colour&&value is Vector4d rgb&&!canvas.AllowRgb8){var precise=c.Params.Input.FirstOrDefault(p=>p.Name==input.Name+" RGB");if(precise is null)throw new NotSupportedException(path+": precise RGB binding unavailable.");canvas.Wire(c,index,canvas.Colour(path,rgb,false),path);canvas.Wire(c,c.Params.Input.IndexOf(precise),canvas.Vector(path+" RGB",rgb with{W=0}),path+".RGB");return;}
  if(value is IEnumerable values&&value is not string){foreach(var item in values)if(item is not null)BindValue(c,index,item,path+"[]");return;}
  var type=ModelType(input);
  if(type==typeof(MaterialGradientControls)&&value is MaterialGradientControls gradient){canvas.Wire(c,index,Settings(new GradientLayerControls(gradient.Channel,gradient.Enabled,gradient),path),path);return;}
  if(input is Param_Boolean or Param_Integer or Param_Number or Param_String or Param_Colour or Param_Vector or Param_Point or Param_GenericObject){canvas.Wire(c,index,canvas.Atom(path,value,input),path);return;}
  if(type is not null&&type!=value.GetType())throw new NotSupportedException(path+": expected "+type.Name+", found "+value.GetType().Name);
  canvas.Wire(c,index,Settings(value,path),path);
 }
 // 色標多（舊版 256 色調色盤等）時改用一個「位置 色碼」文字 Panel，內容與 .fract 原文相同，逐值無損
 static bool UseGradientText(GradientLayerControls p)=>GradientLayerSettings.GradientKnots(p.EffectiveGradient)>GradientLayerSettings.GradientTextThreshold;
 (bool Found,object? Value) Resolve(object value,string input)
 {
  switch(value){
   case HybridColorWeights p:return input switch{"Radius DE Weight"=>(true,p.RadiusDivDe),_=>Get(value,input)};
   case ExtraColoringControls p:return input switch{"Initial Condition"=>(true,p.Initial),"Orbit / Radius"=>(true,p.Orbit),"XYZ Bias"=>(true,p.Xyz),"Palette Curves"=>(true,p.Curves),"Hybrid Colors"=>(true,p.HybridWeights),_=>Get(value,input)};
   case CapturePreset p:return input switch{"Settings"=>(true,p.March),"Lighting"=>(true,new SceneLightingSetting(p.Lighting,p.AuxiliaryLights)),"Render Effects"=>(true,p.Effects),"Surface Texture"=>(true,p.Texture),"Coloring"=>(true,null),_=>Get(value,input)};
   case AmbientOcclusionControls ao when input=="Light Map Rotation":return (true,ao.EffectiveLightMapRotationDegrees.Z);
   case TransmissionMaterialControls tm when input=="Ray Depth":return (true,tm.MaximumInterfaces-1);
   case SceneLightingSetting p:return input switch{"Directional Light"=>(true,p.Directional),"Auxiliary Lights"=>(true,p.Auxiliary),"GI"=>(true,p.Directional?.GlobalIllumination is{} gi?new GiSetting(gi):null),"Orbit Trap Lights"=>(true,p.Directional?.OrbitTrapLights),_=>Get(value,input)};
   case RenderControls p:return input switch{"Precision"=>(true,p.Precision is null?null:new MarchPrecisionSetting(true,p.Precision)),"Near Clip"=>(true,p.Precision?.MinimumViewDistance>0?new NearClipSetting(true,p.Precision.MinimumViewDistance):null),"Official Primary Step Jitter"=>(true,p.OfficialPrimaryStepJitter),_=>Get(value,input)};
   case FogControls p:return input switch{"Sampling"=>(true,new FogSamplingSetting(p.LightingSampleStride)),_=>Get(value,input)};
   case CameraEffectsControls p:return input switch{"Native Lens"=>(true,p.Lens is null?null:new NativeLensSetting(true,p.Lens)),"Primary MC"=>(true,p.MonteCarlo is null?null:new PrimaryMcSetting(true,p.MonteCarlo)),"Orientation"=>(true,new ImageOrientationSetting(p.LegacyVerticalFlip)),"Official Pixel Origin"=>(true,p.OfficialPixelOrigin),_=>Get(value,input)};
   case MarchPrecisionSetting p:return input=="Enabled"?(true,p.Apply):Get(value,input);
   case NearClipSetting p:return input=="Enabled"?(true,p.Apply):Get(value,input);
   case NativeLensSetting p:return input switch{"Apply"=>(true,p.Apply),"Enabled"=>(true,p.Lens is not null),"Mode"=>(true,p.Lens?.Projection??0),"FOV Degrees"=>(true,p.Lens?.FovDegrees??53.13),_=>Get(value,input)};
   case PrimaryMcSetting p:return input switch{"Apply"=>(true,p.Apply),"Monte Carlo"=>(true,p.Controls?.Enabled??false),"Denoiser"=>(true,p.Controls?.EffectiveDenoising.Enabled??false),"Denoiser Strength"=>(true,p.Controls?.EffectiveDenoising.Strength??1),"Preserve Geometry"=>(true,p.Controls?.EffectiveDenoising.PreserveGeometry??true),"Official Global Illumination"=>(true,p.Controls?.GlobalIllumination?.Enabled??false),"GI Depth"=>Get(p.Controls?.GlobalIllumination??new(),"Bounces"),"GI Radiance Limit"=>Get(p.Controls?.GlobalIllumination??new(),"RadianceLimit"),"GI Reflectance"=>Get(p.Controls?.GlobalIllumination??new(),"UseReflectance"),"GI Volumes"=>Get(p.Controls?.GlobalIllumination??new(),"Volumetric"),"Fog GI"=>Get(p.Controls?.GlobalIllumination??new(),"FogIllumination"),_=>Get(value,input)};
   case AuxiliaryLightControls p:return input=="Visible Source"?(true,p.Visibility>0):Get(value,input);
   case AuxiliaryLightingControls p:return input=="Random Distribution"?(true,p.RandomDistribution is null?null:new AuxiliaryLightingControls([]){RandomDistribution=p.RandomDistribution}):Get(value,input);
   case CloudVolumeControls p:return input switch{"Shape"=>(true,p.PlaneShape?1:0),"Placement"=>(true,p.DistanceMode?1:0),_=>Get(value,input)};
   case GradientLayerControls p:return input switch{"Colors"=>(true,UseGradientText(p)?null:p.EffectiveGradient.Colors),"Positions"=>(true,UseGradientText(p)?null:p.EffectiveGradient.Positions),GradientLayerSettings.GradientTextName=>(true,UseGradientText(p)?GradientLayerSettings.GradientText(p.EffectiveGradient):null),"Coloring Algorithm"=>(true,p.EffectiveSource.Algorithm),"Color 4D"=>(true,p.EffectiveSource.Color4D),"Sphere Radius"=>(true,p.EffectiveSource.SphereRadius),"Line Direction"=>(true,p.EffectiveSource.EffectiveLineDirection),"Extra Coloring"=>(true,p.EffectiveExtra),_=>Get(value,input)};
   case SceneMaterialsSetting p:return input switch{"Additional IDs"=>(true,p.Table?.Entries.Select(e=>e.Id).ToArray()),"Materials"=>(true,p.Table?.Entries.Select(e=>e.Material).ToArray()),"Colorings"=>(true,null),"Base Material ID"=>(true,p.Table?.BaseId??1),_=>Get(value,input)};
   case ScenePrimitive p:return input switch{"Shape"=>(true,p.Kind),"Size / Radius"=>(true,p.Dimensions),_=>Get(value,input)};
   default:return Get(value,input);
  }
 }
 object?[] MaterialInputs(MaterialControls m,ColoringControls color)
 {
  TextureLayerControls? Texture(TextureLayerType type)=>m.EffectiveTextureLayers.FirstOrDefault(x=>x.Type==type)??MissingTexture(m,type);
  PerlinLayerControls? Perlin(PerlinLayerType type){var layer=m.EffectivePerlinLayers.FirstOrDefault(x=>x.Type==type);if(layer is not null)return layer;var f=m.EffectivePerlinNoise.EffectiveField;var channel=type switch{PerlinLayerType.Surface=>m.EffectivePerlinNoise.EffectiveColor,PerlinLayerType.Luminosity=>m.EffectivePerlinNoise.EffectiveLuminosity,PerlinLayerType.Reflectance=>m.EffectivePerlinNoise.EffectiveReflectance,_=>m.EffectivePerlinNoise.EffectiveDisplacement};return new(type,f.Enabled,f.Seed,f.Octaves,f.Period,f.PositionOffset,f.RotationDegrees,f.ValueOffset,f.Absolute,channel.Intensity,channel.Invert){ChannelEnabled=channel.Enabled};}
  GradientLayerControls Gradient(MaterialGradientChannel channel)=>m.EffectiveGradientLayers.FirstOrDefault(g=>g.Type==channel)??new GradientLayerControls(channel,color.Enabled,color.Gradient(channel),color.Speed,color.PaletteOffset,color.Source,color.Extra){ChannelEnabled=color.Gradient(channel).Enabled};
  object?[] inputs=[new SurfaceMaterialControls(m.EffectiveSurfaceColor,m.Shading,Texture(TextureLayerType.Color),Perlin(PerlinLayerType.Surface),Gradient(MaterialGradientChannel.Surface)),new PlasticSpecularControls(m.PlasticSpecular,m.Specular,m.SpecularWidth,m.EffectiveSpecularColor),new MetallicSpecularControls(m.Metallic,m.MetallicSpecular,m.MetallicWidth),new LuminosityMaterialControls(m.Luminosity,m.EffectiveLuminosityColor,Texture(TextureLayerType.Luminosity),Perlin(PerlinLayerType.Luminosity),Gradient(MaterialGradientChannel.Luminosity)),new RoughSurfaceControls(m.RoughSurface,m.SurfaceRoughness,m.MetallicRoughness,Texture(TextureLayerType.Roughness),Gradient(MaterialGradientChannel.Roughness)),new ReflectionMaterialControls(m.Reflectance,m.FresnelReflectance,m.IndexOfRefraction,Texture(TextureLayerType.Reflectance),Perlin(PerlinLayerType.Reflectance),Gradient(MaterialGradientChannel.Reflectance)),Texture(TextureLayerType.Diffusion),Texture(TextureLayerType.NormalMap),Texture(TextureLayerType.Displacement),Perlin(PerlinLayerType.Displacement),Gradient(MaterialGradientChannel.Specular),Gradient(MaterialGradientChannel.Diffuse),(m.Transmission??new TransmissionMaterialControls()) with{ColorGradient=Gradient(MaterialGradientChannel.Transparency),ColorTexture=Texture(TextureLayerType.Transparency),AlphaTexture=Texture(TextureLayerType.TransparencyAlpha)},new SceneReflectionSetting(m.Transmission?.SceneReflections??false,m.Reflectance,m.FresnelReflectance,m.IndexOfRefraction,m.Transmission?.MaximumInterfaces??8,m.Transmission?.MaximumRays??256,m.EffectiveReflectionColor),m.SceneMaterials is null?null:new SceneMaterialsSetting(true,m.SceneMaterials),m.Iridescence,m.TextureFractalization];
  return inputs;
 }
 IGH_Param Material(MaterialControls m,ColoringControls color,string path){var c=Node<MaterialSettings>(path);var inputs=MaterialInputs(m,color);for(int i=0;i<inputs.Length;i++)if(inputs[i] is{} v)BindValue(c,i,v,path+"."+c.Params.Input[i].Name);return c.Params.Output[0];
 }
}
