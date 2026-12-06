using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Grasshopper.Kernel;
using Mandelhopper.Backends.OpenCl;
using Mandelhopper.Core;
using Rhino;
using Rhino.Display;

namespace Mandelhopper.Grasshopper;

/// <summary>Preset Capture（RayMarchPresetCapture）的共用基底；0.3.77-beta.20 起不再單獨註冊成元件。</summary>
public abstract partial class RayMarchCapture : MandelhopperComponent
{
    protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;
 public override GH_Exposure Exposure=>GH_Exposure.hidden;
 readonly JobInputSnapshot inputSnapshot=new();bool changedWhileBusy;
 internal JobIcon StatusIcon=>busy?JobIcon.Working:failure.Length>0||RuntimeMessageLevel==GH_RuntimeMessageLevel.Error?JobIcon.Failed:status.Contains("Saved PNG",StringComparison.Ordinal)||status.Contains("Captured render data",StringComparison.Ordinal)?JobIcon.Complete:status=="Cancelled"?JobIcon.Cancelled:JobIcon.Idle;
 public override void CreateAttributes()=>m_attributes=new JobStatusAttributes(this,()=>StatusIcon);
 protected override void BeforeSolveInstance(){base.BeforeSolveInstance();if(inputSnapshot.Changed(this)){if(busy)changedWhileBusy=true;else{failure="";status="Ready; inputs changed, press Capture";Message="Ready";}}}

	private bool armed;

	private bool busy;

	private volatile bool removed;

	private CancellationTokenSource? cancellation;

	private string savedPath = "";
 private RenderDataPacket? lastData;

	private string status = "Idle";

	private string failure = "";

	public override Guid ComponentGuid => new Guid("c6e53215-c52d-4148-b6ec-86662708a591");

	public RayMarchCapture() : this(false) { }

	protected RayMarchCapture(bool presetInputs)
		: base(presetInputs ? "Preset Capture" : "Ray March Capture", presetInputs ? "Preset Capture" : "Capture", "Capture the active Rhino viewport with OpenCL to PNG or render data.", "Mandelhopper", "05 Render")
	{
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		if (this is RayMarchPresetCapture)
		{
			p.AddParameter(new FieldParameter(), "Field", "F", "Field to capture.", GH_ParamAccess.item);
			p.AddIntegerParameter("Width", "W", "PNG width.", GH_ParamAccess.item, 1920);
			p.AddIntegerParameter("Height", "H", "PNG height.", GH_ParamAccess.item, 1080);
			p.AddTextParameter("Path", "P", "PNG path (absolute, or relative: next to a saved .gh file, otherwise in Documents\\Mandelhopper; the folder is created only when it saves). Blank with RD enables data-only capture.", GH_ParamAccess.item, "");
			p.AddBooleanParameter("Capture", "C", "Momentary Button; opening a saved True does not capture.", GH_ParamAccess.item, false);
			p.AddIntegerParameter("GPU", "G", "0 = Auto (discrete GPU → integrated GPU); -2 discrete GPU, -3 integrated GPU; 1, 2… pick a device by OpenCL Devices index.", GH_ParamAccess.item, 0);
			p.AddBooleanParameter("Cancel", "X", "Cancel pending capture.", GH_ParamAccess.item, false);
			p.AddBooleanParameter("Keep Render Data", "RD", "Retain captured Render Data for export.", GH_ParamAccess.item, false);
			p.AddParameter(new CapturePresetParameter(), "Capture Preset", "S", "Shared render settings; optional.", GH_ParamAccess.item);
			p[8].Optional = true;
			p.AddParameter(RayMarchPreview.EngineInput(), "Engine", "EN", RayMarchPreview.EngineInput().Description, GH_ParamAccess.item);
			return;
		}
		p.AddParameter(new FieldParameter(), "Field", "F", "Mandelbulb field, optionally extended through Field Scene Settings with analytic CSG.", GH_ParamAccess.item);
		p.AddIntegerParameter("Width", "W", "PNG width; development limit 16 million total pixels.", GH_ParamAccess.item, 1920);
		p.AddIntegerParameter("Height", "H", "PNG height.", GH_ParamAccess.item, 1080);
		p.AddTextParameter("Path", "P", "PNG path (absolute, or relative: next to a saved .gh file, otherwise in Documents\\Mandelhopper; the folder is created only when it saves). Blank is allowed with RD enabled for data-only Capture. Existing PNGs get a numbered suffix.", GH_ParamAccess.item, "");
		p.AddBooleanParameter("Capture", "C", "False then True; a Button is recommended. Opening a definition with True does not write a file.", GH_ParamAccess.item, @default: false);
		p.AddIntegerParameter("GPU", "G", "0 = Auto (discrete GPU → integrated GPU); -2 discrete GPU, -3 integrated GPU; 1, 2… pick a device by OpenCL Devices index.", GH_ParamAccess.item, 0);
		p.AddBooleanParameter("Cancel", "X", "Cancel pending capture between GPU strips.", GH_ParamAccess.item, @default: false);
		p.AddParameter(new RenderControlsParameter(), "Settings", "S", "Shared Ray March Settings; optional.", GH_ParamAccess.item);
		p[7].Optional = true;
		p.AddParameter(new BackgroundParameter(), "Background", "B", "Official environment background settings; optional.", GH_ParamAccess.item);
		p[8].Optional = true;
		p.AddParameter(new FogParameter(), "Fog", "V", "Official Basic and Distance Volumetric Fog settings; optional.", GH_ParamAccess.item);
		p[9].Optional = true;
		p.AddParameter(new MaterialParameter(), "Material", "M", "Official surface and specular material settings; optional.", GH_ParamAccess.item);
		p[10].Optional = true;
		p.AddParameter(new LightingParameter(), "Lighting", "L", "Official directional and fill light settings; optional.", GH_ParamAccess.item);
		p[11].Optional = true;
		p.AddParameter(new AmbientOcclusionParameter(), "Ambient Occlusion", "AO", "Official ambient occlusion settings; optional.", GH_ParamAccess.item);
		p[12].Optional = true;
		p.AddBooleanParameter("Match Display Mode", "DM", "Apply the active Rhino viewport display mode's public texture gamma, color-fade, transparency, and framebuffer-gamma effects to the PNG. The mode is captured when Capture is triggered.", GH_ParamAccess.item, @default: true);
		p.AddParameter(new EnvironmentParameter(), "Environment Mapping", "EM", "Official environment-map settings; optional.", GH_ParamAccess.item);
		p[14].Optional = true;
		int index = p.AddParameter(new AuxiliaryLightsParameter(), "Auxiliary Lights", "AL", "Official directional/point/spot/projection/beam light collection; optional.", GH_ParamAccess.item);
		p[index].Optional = true;
		int index2 = p.AddParameter(new RenderEffectsParameter(), "Render Effects", "FX", "Official Image Adjustments and Glow settings; optional.", GH_ParamAccess.item);
		p[index2].Optional = true;
		int index3 = p.AddParameter(new CameraEffectsParameter(), "Camera Effects", "CFX", "Official Anti-Aliasing, Depth of Field and Stereo settings; optional.", GH_ParamAccess.item);
		p[index3].Optional = true;
        p.AddBooleanParameter("Keep Render Data","RD","Enable before pressing Capture. Retains completed Capture data, not the existing Preview. Blank Path supports data-only Capture. Extra memory; false clears retained data. No extra rays or changed quality.",GH_ParamAccess.item,false);
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddTextParameter("File", "F", "Last completed PNG path.", GH_ParamAccess.item);
		p.AddTextParameter("Status", "S", "Capture progress or error.", GH_ParamAccess.item);
        p.AddParameter(new RenderDataParameter(),"Render Data","RD","Last successfully completed Capture with Keep Data enabled. Volatile; export a bundle to retain across sessions.",GH_ParamAccess.item);
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		if (da.Iteration > 0)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, "One field per Capture; batch rendering is not yet supported.");
			return;
		}
		FieldGoo destination = new FieldGoo();
		int w = 1920;
		int h = 1080;
		int g = 0;
		string path = "";
		bool destination2 = false;
		bool destination3 = false;
		bool destination4 = true;
        bool keepData=false;da.GetData(this is RayMarchPresetCapture ? 7 : 18,ref keepData);if(!keepData)lastData=null;
		try
		{
			GpuValueListBinder.Populate(base.Params.Input[5]);
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, "Could not populate GPU Value List: " + ex.Message);
		}
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref w) || !da.GetData(2, ref h) || !PathInput.Get(this, da, 3, ref path) || !da.GetData(4, ref destination2) || !da.GetData(5, ref g) || !da.GetData(6, ref destination3))
		{
			return;
		}
		if (destination3)
		{
			cancellation?.Cancel();
		}
		if (!destination2)
		{
			armed = true;
		}
		if (destination2 && armed)
		{
			armed = false;
			if (busy)
			{
				AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, "Capture already running.");
			}
			else if (!destination3)
			{
				try
				{
					if (w < 1 || h < 1 || (long)w * (long)h > 16777216 || g < -3)
					{
						throw new ArgumentException("Invalid size or GPU index.");
					}
                    CaptureOutput.ValidateDestination(path,keepData);
					RhinoDoc rhinoDoc = RhinoDoc.ActiveDoc ?? throw new InvalidOperationException("No active Rhino document.");
					RhinoViewport viewport = rhinoDoc.Views.ActiveView?.ActiveViewport ?? throw new InvalidOperationException("No active Rhino viewport.");
					RenderControlsGoo destination5 = new RenderControlsGoo();
					BackgroundGoo backgroundGoo = new BackgroundGoo();
					FogGoo fogGoo = new FogGoo();
					MaterialGoo materialGoo = new MaterialGoo();
					LightingGoo lightingGoo = new LightingGoo();
					AmbientOcclusionGoo ambientOcclusionGoo = new AmbientOcclusionGoo();
					EnvironmentGoo environmentGoo = new EnvironmentGoo();
					SurfaceTextureGoo textureGoo = new SurfaceTextureGoo();
					AuxiliaryLightsGoo auxiliaryGoo = new AuxiliaryLightsGoo();
					RenderEffectsGoo effectsGoo = new RenderEffectsGoo();
					CameraEffectsGoo cameraEffectsGoo = new CameraEffectsGoo();
					ColoringGoo coloringGoo = new ColoringGoo();
					RenderControls value;
					CapturePreset? officialPreset = null; int engine = 0;
					if (this is RayMarchPresetCapture && Params.Input.Count > 9)
					{
						EnumValueListBinder.Populate(Params.Input[9], new[] { ("Mandelhopper", 0), ("Auto", 1) });
						da.GetData(9, ref engine);
					}
					if (this is RayMarchPresetCapture)
					{
						var presetGoo = new CapturePresetGoo();
						bool hasPreset = da.GetData(8, ref presetGoo);
						var preset = hasPreset ? presetGoo.Value : new CapturePreset();
						CapturePresetLibrary.Validate(preset);
						if (engine == 1) officialPreset = preset;
						value = FieldMarchProfile.Resolve(destination.Value, preset.March);
						backgroundGoo = new BackgroundGoo(preset.Background ?? backgroundGoo.Value);
						fogGoo = new FogGoo(preset.Fog ?? fogGoo.Value);
						materialGoo = new MaterialGoo(preset.Material ?? materialGoo.Value);
						lightingGoo = new LightingGoo(preset.Lighting ?? lightingGoo.Value);
						ambientOcclusionGoo = new AmbientOcclusionGoo(preset.AmbientOcclusion ?? ambientOcclusionGoo.Value);
						destination4 = preset.MatchDisplayMode;
						environmentGoo = new EnvironmentGoo(preset.Environment ?? environmentGoo.Value);
						auxiliaryGoo = new AuxiliaryLightsGoo(preset.AuxiliaryLights ?? auxiliaryGoo.Value);
						effectsGoo = new RenderEffectsGoo(preset.Effects ?? effectsGoo.Value);
						cameraEffectsGoo = new CameraEffectsGoo(preset.CameraEffects ?? cameraEffectsGoo.Value);
						textureGoo = new SurfaceTextureGoo(preset.Texture ?? textureGoo.Value);
						coloringGoo = new ColoringGoo(preset.Coloring ?? coloringGoo.Value);
					}
					else
					{
						da.GetData(7, ref destination5);
						da.GetData(8, ref backgroundGoo);
						da.GetData(9, ref fogGoo);
						da.GetData(10, ref materialGoo);
						da.GetData(11, ref lightingGoo);
						da.GetData(12, ref ambientOcclusionGoo);
						da.GetData(13, ref destination4);
						da.GetData(14, ref environmentGoo);
						da.GetData(15, ref auxiliaryGoo);
						da.GetData(16, ref effectsGoo);
						da.GetData(17, ref cameraEffectsGoo);
						value = FieldMarchProfile.Resolve(destination.Value, Params.Input[7].SourceCount > 0 ? destination5.Value : null);
					}
					value.Validate();
					backgroundGoo.Value.Validate();
					fogGoo.Value.Validate();
					materialGoo.Value.Validate();
					lightingGoo.Value.Validate();
					environmentGoo.Value.Validate();
					effectsGoo.Value.Validate();
					cameraEffectsGoo.Value.Validate();
					if (textureGoo.Value.RoughnessEnabled && !materialGoo.Value.RoughSurface)
					{
						AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, "Roughness Texture is enabled but Material Settings Rough Surface is False, so the texture has no effect.");
					}
					if (coloringGoo.Value.Enabled)
					{
						HashSet<MaterialGradientChannel> hashSet = (from x in coloringGoo.Value.Gradients
							where x.Enabled
							select x.Channel).ToHashSet();
						if (hashSet.Contains(MaterialGradientChannel.Specular) && !materialGoo.Value.PlasticSpecular && !materialGoo.Value.Metallic)
						{
							AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, "Specular Gradient needs Plastic Specular or Metallic Specular enabled.");
						}
						if (hashSet.Contains(MaterialGradientChannel.Diffuse) && !materialGoo.Value.PlasticSpecular && !materialGoo.Value.Metallic)
						{
							AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, "Diffuse Gradient follows Mandelbulber's specular-width path and needs Plastic or Metallic Specular enabled.");
						}
						if (hashSet.Contains(MaterialGradientChannel.Luminosity) && materialGoo.Value.Luminosity <= 0.0)
						{
							AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, "Luminosity Gradient needs Material Luminosity Strength greater than zero.");
						}
						if (hashSet.Contains(MaterialGradientChannel.Roughness) && !materialGoo.Value.RoughSurface)
						{
							AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, "Roughness Gradient needs Material Rough Surface enabled.");
						}
						if (hashSet.Contains(MaterialGradientChannel.Reflectance) && (!environmentGoo.Value.Enabled || materialGoo.Value.Reflectance <= 0.0))
						{
							AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, "Reflectance Gradient needs Environment Mapping enabled and Material Reflectance greater than zero.");
						}
					}
					ViewportDisplayProfile displayProfile = ViewportDisplayProfile.Read(viewport, rhinoDoc, destination4);
					RayCamera camera = ViewportCamera.Read(viewport, w, h);
					PreviewQuality quality = value.Resolve(ViewportCamera.ReadMaximumDistance(viewport)) with{CaptureTransmissionDiagnostics=keepData};
                    string units=rhinoDoc.ModelUnitSystem.ToString();
					FieldGraph field = destination.Value;
					// Engine=Auto：與 Preview 相同的前處理與合成；可表達時用原版 2.34 kernel 出圖（含原版 Monte Carlo 取樣），否則 Mandelhopper 引擎並註明原因
					OfficialParameterTable? officialTable = null; string officialNote = ""; double officialOpacity = 1;
					if (engine == 1)
					{
						officialOpacity = OfficialKernelPreset.BackgroundOpacity(officialPreset);
						var prepared = OfficialKernelPreset.Prepare(field, officialPreset ?? new CapturePreset(), ViewportCamera.ReadMaximumDistance(viewport), out var notes);
						officialTable = OfficialKernelRenderer.ComposeParameters(field, prepared, out string? why);
						officialNote = officialTable is null ? Mandelhopper.Core.Bilingual.T("Mandelhopper engine (official kernel cannot express: " + why + ")", "Mandelhopper 引擎（原版 kernel 無法表達：" + why + "）") : notes.Count > 0 ? "⟦Not applied by the official kernel‖原版 kernel 不使用⟧: " + string.Join("; ", notes) : "";
					}
					cancellation?.Dispose();
					cancellation = new CancellationTokenSource();
					CancellationToken token = cancellation.Token;
					busy = true;
                    workProgress=new();var requestWork=workProgress;
                    changedWhileBusy=false;
					status = "Rendering on OpenCL";
					failure = "";
					base.Message = "Rendering";
					Task.Run(delegate
					{
                        using var workObserver=RenderWorkProgress.Observe(requestWork.Observe);
						string completed = "";
						string result = "";
                        RenderDataPacket? captured=null;
						string error = "";
						try
						{
							if (officialTable is not null)
							{
								var mapped = OfficialKernelCamera.FromRayCamera(camera, officialTable, out string? cameraWhy) ?? throw new InvalidOperationException("⟦Official camera cannot express the current view‖原版相機無法表達目前視角⟧: " + cameraWhy);
								var renderer = OfficialViewportSession.Renderer(g, out string deviceName);
								using var scene = OfficialKernelRenderer.Prepare(officialTable, w, h, mapped.ForCapture());
								var clock = System.Diagnostics.Stopwatch.StartNew();
								var (frame, stats) = renderer.Render(scene, new OfficialKernelRenderOptions { Work = (done, total, phase) => requestWork.Report(done, total, phase) }, token);
								token.ThrowIfCancellationRequested();
								frame = OfficialViewportSession.WithWorldFromDepth(frame, camera);
								if (officialOpacity < 1)
								{
									// 與原版視窗預覽相同：背景 Viewport Alpha 由原版 alpha 合成（a ＋（1 − a）× 背景 Alpha）
									var px = frame.Pixels;
									for (int i = 3; i < px.Length; i += 8) { float a = float.IsFinite(px[i]) ? Math.Clamp(px[i], 0, 1) : 1; px[i] = (float)(a + (1 - a) * officialOpacity); }
								}
								else for (int i = 3; i < frame.Pixels.Length; i += 8) frame.Pixels[i] = 1;
								// 與 Preview 相同：Rhino 顯示模式的色調（Match Display Mode）在出圖後套用，不屬於原版場景參數
								frame = displayProfile.Apply(frame);
								var officialOutput = CaptureOutput.Write(frame, camera, units, path, keepData, token);
								completed = officialOutput.PngPath; captured = officialOutput.Data;
								result = Mandelhopper.Core.Bilingual.T("Official 2.34 kernel (Engine=Auto) • " + (completed.Length > 0 ? "Saved PNG • " + displayProfile.Description : "Captured render data (no PNG)") + $" • {deviceName}; {w}x{h}; {clock.Elapsed.TotalSeconds:0.0} s; samples {stats.Samples}" + (stats.ProgramCacheHit ? "" : $"; compile {stats.BuildMilliseconds / 1000:0.0} s"), "原版 2.34 kernel（Engine=Auto）• " + (completed.Length > 0 ? "已存 PNG • " + displayProfile.Description : "已擷取渲染資料（沒有 PNG）") + $" • {deviceName}；{w}x{h}；{clock.Elapsed.TotalSeconds:0.0} 秒；取樣 {stats.Samples}" + (stats.ProgramCacheHit ? "" : $"；編譯 {stats.BuildMilliseconds / 1000:0.0} 秒")) + (officialNote.Length > 0 ? "\n" + officialNote : "");
							}
							else
							{
							IReadOnlyList<GpuDevice> readOnlyList = OpenClMandelbulb.EnumerateGpuDevices();
							g = OpenClMandelbulb.ResolveDeviceIndex(g, readOnlyList);
							if (g < 0 || g >= readOnlyList.Count)
							{
								throw new InvalidOperationException("Requested OpenCL GPU not available.");
							}
							bool kleinianOnly=OpenClMandelbulb.CanUseKleinian4DProgram(field);
							using OpenClMandelbulb openClMandelbulb = OpenClMandelbulb.CreateDeferred(readOnlyList[g],null,false,MaterialControls.NeedsOptics(materialGoo.Value)?false:kleinianOnly,MaterialControls.NeedsOptics(materialGoo.Value)?OpenClMandelbulb.TransmissionLayout(field)>=0:OpenClMandelbulb.CanUseAboxContinuationProgram(field),MaterialControls.NeedsOptics(materialGoo.Value)?OpenClMandelbulb.TransmissionLayout(field):OpenClMandelbulb.GetAboxProgramLayout(field),MaterialControls.NeedsOptics(materialGoo.Value));
							RenderFrame source = openClMandelbulb.RenderField(field, camera, w, h, quality, backgroundGoo.Value, fogGoo.Value, materialGoo.Value, lightingGoo.Value, ambientOcclusionGoo.Value, environmentGoo.Value, textureGoo.Value, auxiliaryGoo.Value, effectsGoo.Value, cameraEffectsGoo.Value, coloringGoo.Value, token,kleinianOnly?64:8);
							token.ThrowIfCancellationRequested();
							source = displayProfile.Apply(source);
                            var output=CaptureOutput.Write(source,camera,units,path,keepData,token);
                            completed=output.PngPath;captured=output.Data;
                            result=(engine==1?officialNote+" • ":"")+(completed.Length>0?"Saved PNG • "+displayProfile.Description:"Captured render data (no PNG)");
							}
						}
						catch (OperationCanceledException)
						{
							result = "Cancelled";
						}
						catch (Exception ex5)
						{
							error = ex5.Message;
							result = "Capture failed";
						}
						RhinoApp.InvokeOnUiThread((Action)delegate
						{
							busy = false;
							if (!removed)
							{
								if (error.Length==0&&(completed.Length>0||captured is not null))
								{
									savedPath = completed;
                                    lastData=captured;
								}
								status = changedWhileBusy?"Ready; inputs changed since the previous capture":result;
                                failure = changedWhileBusy?"":error;
                                base.Message = changedWhileBusy?"Ready":result;
								OnPingDocument()?.ScheduleSolution(1, delegate
								{
									ExpireSolution(recompute: false);
								});
							}
						});
					});
				}
				catch (Exception ex2)
				{
					failure = ex2.Message;
					status = "Capture failed";
				}
			}
		}
		if (failure.Length > 0)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, failure);
		}
		da.SetData(0, savedPath);
		da.SetData(1, status+(keepData?(lastData is null?(busy?"; RD rendering":"; RD waiting: press Capture False then True to produce data (Preview is separate)"):"; RD ready "+lastData.Frame.Width+"x"+lastData.Frame.Height):"; RD off"));
        if(lastData is not null&&keepData)da.SetData(2,new RenderDataGoo(lastData));
	}

	public override void AddedToDocument(GH_Document document)
	{
		removed = false;
        inputSnapshot.Reset();
		base.AddedToDocument(document);
	}

	public override void RemovedFromDocument(GH_Document document)
	{
		removed = true;
        lastData=null;
		cancellation?.Cancel();
		base.RemovedFromDocument(document);
	}
}
