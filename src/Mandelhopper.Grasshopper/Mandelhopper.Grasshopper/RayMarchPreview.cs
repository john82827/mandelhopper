using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Grasshopper.GUI.Canvas;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Attributes;
using Mandelhopper.Backends.OpenCl;
using Mandelhopper.Core;
using Rhino;
using Rhino.Display;
using Rhino.Geometry;

namespace Mandelhopper.Grasshopper;

/// <summary>Preset Preview（RayMarchPresetPreview）的共用基底；0.3.77-beta.20 起不再單獨註冊成元件。</summary>
public abstract partial class RayMarchPreview : MandelhopperComponent
{
    protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;
	// Settled renders grow GPU row batches while each dispatch stays under this
	// budget (backend cap 128 rows). Moving renders keep their fixed small tiles.
	// Measured on RTX 3080 Ti 1321x725: ~3x faster settled frames, bit-identical pixels.
	private const double SettledDispatchBudgetMilliseconds = 400;
	public override GH_Exposure Exposure => GH_Exposure.hidden;
	private sealed class PreviewConduit(RayMarchPreview owner) : DisplayConduit()
	{
        protected override void PreDrawObjects(DrawEventArgs e){base.PreDrawObjects(e);if(!owner.officialActive)owner.DrawDepth(e);else if(owner.PreviewDocumentEnabled&&!owner.Hidden&&owner.enabled)owner.officialSession?.DrawDepth(e);}
        protected override void CalculateBoundingBox(CalculateBoundingBoxEventArgs e){base.CalculateBoundingBox(e);if(owner.officialActive&&owner.PreviewDocumentEnabled&&!owner.Hidden&&owner.enabled&&owner.officialSession?.DepthBounds is { IsValid: true } ob)e.IncludeBoundingBox(ob);if(owner.PreviewDocumentEnabled&&owner.DepthEligible&&!owner.Hidden&&owner.enabled&&owner.field is not null&&owner.states.TryGetValue(e.Viewport.Id,out var state)&&state.DepthLayer?.Data.Bounds.IsValid==true)e.IncludeBoundingBox(state.DepthLayer.Data.Bounds);}
		protected override void DrawForeground(DrawEventArgs e)
		{
			base.DrawForeground(e);
			// 非作用中的 GH 文件（切到另一個分頁）不畫，與 Mandelhopper 引擎路徑一致（0.3.77-beta.21）
			if (owner.officialActive) { if (owner.PreviewDocumentEnabled && owner.enabled && !owner.Hidden && !owner.Locked) owner.OfficialSession.Draw(e); return; }
			owner.UpdateViewport(e.Viewport);
			owner.DrawTexture(e);
		}
	}

	private enum IndicatorState
	{
		None,
		Loading,
		Complete
	}

	private sealed class PreviewAttributes(RayMarchPreview owner) : GH_ComponentAttributes(owner)
	{
		protected override void Render(GH_Canvas canvas, Graphics graphics, GH_CanvasChannel channel)
		{
			base.Render(canvas, graphics, channel);
			if (channel != GH_CanvasChannel.Objects || owner.indicator == IndicatorState.None)
			{
				return;
			}
			RectangleF rect = new RectangleF(Bounds.Right - 17f, Bounds.Bottom - 17f, 12f, 12f);
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			if (owner.indicator == IndicatorState.Loading)
			{
				using (Pen pen = new Pen(Color.FromArgb(245, 145, 35), 2.2f))
				{
					graphics.DrawArc(pen, rect, -70f, 285f);
					using SolidBrush brush = new SolidBrush(Color.FromArgb(245, 145, 35));
					graphics.FillEllipse(brush, rect.Right - 2.5f, rect.Top + 1f, 3.5f, 3.5f);
					return;
				}
			}
			using SolidBrush brush2 = new SolidBrush(Color.FromArgb(46, 180, 80));
			graphics.FillEllipse(brush2, rect);
			using Pen pen2 = new Pen(Color.White, 2f)
			{
				StartCap = LineCap.Round,
				EndCap = LineCap.Round
			};
			graphics.DrawLines(pen2, new PointF[3]
			{
				new PointF(rect.Left + 2.5f, rect.Top + 6.5f),
				new PointF(rect.Left + 5f, rect.Top + 9f),
				new PointF(rect.Left + 10f, rect.Top + 3.5f)
			});
		}
	}

	private sealed record FrameKey(FieldGraph Field, RayCamera Camera, int Width, int Height, int Device, PreviewQuality Quality, BackgroundControls Background, FogControls Fog, MaterialControls Material, LightingControls Lighting, AmbientOcclusionControls AmbientOcclusion, EnvironmentControls Environment, SurfaceTextureControls SurfaceTextures, AuxiliaryLightingControls AuxiliaryLights, RenderEffectsControls Effects, CameraEffectsControls CameraEffects, ColoringControls Coloring, bool CameraMotion=false, bool AdaptiveMotion=false);

	private sealed record ViewportStamp(Vector4d Eye, Vector4d Forward, Vector4d Up, Vector4d Right, double Near, double Left, double RightExtent, double Bottom, double Top, bool Perspective)
	{
		public static ViewportStamp From(RayCamera c)
		{
			return new ViewportStamp(c.Eye, c.Forward, c.Up, c.Right, c.Near, c.Left, c.RightExtent, c.Bottom, c.Top, c.Perspective);
		}
	}

	private sealed class ViewState
	{
		public Guid ViewportId;

        public readonly ViewportRangeCache RangeCache=new();
		public ViewportStamp? LastViewportStamp;

		public long CameraChanged;

		public FrameKey? Requested;

		public FrameKey? Completed;

		public FrameKey? Failed;

		public bool Busy;
        public ViewportWorkCounter Work=new();

		public bool RenderingDynamic;
        public AutomaticMotionPreview MotionPreview {get;}=new();

		public bool NeedsInitialFrame;

		public volatile bool Disposed;

		public CancellationTokenSource? Cancellation;

		public OpenClMandelbulb? Engine;
        public OpenClMandelbulb? OtherEngine;
        public OpenClMandelbulb? KleinianEngine;
        public OpenClMandelbulb? AboxEngine;

		public int EngineIndex = -1;

		public DisplayBitmap? Display;
        public DepthPreviewLayer? DepthLayer; public FrameKey? DepthKey;

		public Bitmap? Bitmap;
        public byte[]? LastBgra;public long LastBgraRevision=-1;public ViewportStamp? LastBgraView;

		public Stopwatch? Stopwatch;

		public long LastMilliseconds;
		public double LastDynamicRenderMilliseconds;
		public double LastSettledRenderMilliseconds;
		public long FirstImageMilliseconds;
		public double FirstImageRenderMilliseconds;

		public double InitializationMilliseconds;
		public bool ProgramCacheHit;
		public string ProgramCacheDescription = "source build";
        public TransmissionStatistics? TransmissionStatistics;public SamplingStatistics? SamplingStatistics;public GlobalIlluminationStatistics? GlobalIlluminationStatistics;

		public double RenderMilliseconds;
		public volatile string Phase = "queued";
		public long PhaseStarted;
		public Guid RequestId;
		public int RequestCount;
		public bool LogPhases;

		public int LastHitCount;
		public int InvalidColorPixels;

		public int DisplayWidth;

		public int DisplayHeight;

		public long MotionVersion;

		public long LastDynamicStart;

		public FrameKey? DynamicPending;

		public FrameKey? SettledPending;

		public ViewportStamp? SettledStamp;

		public bool DynamicAfterBusy;

		public bool SettledAfterBusy;

		public bool DynamicTimerScheduled;
	}

	private RenderControls renderControls = new RenderControls();
    private bool marchDeOverridden;

	private PreviewControls previewControls = new PreviewControls();

	private BackgroundControls background = BackgroundControls.Default;

	private FogControls fog = FogControls.Default;

	private MaterialControls material = new MaterialControls();

	private LightingControls lighting = new LightingControls();

	private AmbientOcclusionControls ambientOcclusion = new AmbientOcclusionControls();

	private EnvironmentControls environment = new EnvironmentControls();

	private SurfaceTextureControls surfaceTextures = new SurfaceTextureControls();

	private AuxiliaryLightingControls auxiliaryLights = new AuxiliaryLightingControls();

	private RenderEffectsControls effects = new RenderEffectsControls();

	private CameraEffectsControls cameraEffects = new CameraEffectsControls();

	private ColoringControls coloring = new ColoringControls();

	private bool receivedField;

	private FieldGraph? field;

	private double resolutionScale = 1.0;

	private int deviceIndex;

	private bool enabled = true;
	RhinoViewport? rhinoViewportForOfficial;
	double officialBackgroundOpacity = 1;
	bool officialNebula;
	string? officialDisplayNote;
	// Engine=Auto (docs/OFFICIAL_PARAMETER_TABLE_PLAN.md, phase E): a scene every component can express in upstream
	// parameters renders with the original 2.34 kernel; otherwise the Mandelhopper engine renders it and Status says why.
	private bool officialActive;
	private OfficialViewportSession? officialSession;
	private OfficialViewportSession OfficialSession => officialSession ??= new OfficialViewportSession(message =>
	{
		base.Message = message.Length > 40 ? message[..40] + "…" : message;
		OnDisplayExpired(false);
	})
	{
		// 1.0.0：畫格完成後只重新整理 S（不重新送場景，否則每次求解產生的新參數表會再觸發渲染）
		FrameCompleted = () =>
		{
			officialStatusOnly = true;
			OnPingDocument()?.ScheduleSolution(1, _ => { if (!removed) RefreshStatus(); });
		},
	};
	/// <summary>下一次求解只更新原版路徑的 Status；上游有任何變動（非狀態刷新的 ExpireSolution）就取消。</summary>
	private bool officialStatusOnly;
	/// <summary>Preset Preview 的 Nebula Settings 輸入（選用）：接上且 Engine=Auto 時，視窗直接顯示原版 2.34 nebula。</summary>
	internal static NebulaParameter NebulaInput()
	{
		var p = new NebulaParameter { Name = "Nebula", NickName = "N", Access = GH_ParamAccess.item, Optional = true };
		p.Description = "Optional Nebula Settings. With Engine=Auto the viewport shows the original Mandelbulber 2.34 nebula (orbit density) instead of the surface; ignored by the Mandelhopper engine.";
		return p;
	}

	internal static global::Grasshopper.Kernel.Parameters.Param_Integer EngineInput()
	{
		var p = new global::Grasshopper.Kernel.Parameters.Param_Integer { Name = "Engine", NickName = "EN", Access = GH_ParamAccess.item, Optional = true,
			Description = "0 Mandelhopper (default, earlier behaviour); 1 Auto: the original Mandelbulber 2.34 kernel when the Field and Capture Preset have an upstream form, otherwise Mandelhopper with the reason in Status." };
		p.SetPersistentData(0);
		return p;
	}

	private readonly Dictionary<Guid, ViewState> states = new Dictionary<Guid, ViewState>();

	private readonly PreviewConduit conduit;

	private string? error;

	private string? status;

	private IndicatorState indicator;
	private System.Threading.Timer? progressTimer;
	private int progressUiPending;
	private bool removed;
    private long sceneRevision;
    private bool refreshingStatus;
	private Stopwatch? openingWatch;

	private int DynamicFrameIntervalMilliseconds => previewControls.IntervalMilliseconds;

	public override Guid ComponentGuid => new Guid("e4c22cb4-af63-4705-b8a1-4b8670dbf7cb");

	public override bool IsPreviewCapable => true;

	public override BoundingBox ClippingBox => new BoundingBox(new Point3d(-2.0, -2.0, -2.0), new Point3d(2.0, 2.0, 2.0));

	protected virtual PreviewQuality ResolvePreviewQuality(RenderControls controls, double viewportDistance)
		=> controls.Resolve(viewportDistance);

	protected virtual string PreviewRangeStatus(RenderControls controls, PreviewQuality quality) => "";

	public RayMarchPreview() : this(false) { }

	protected RayMarchPreview(bool presetInputs)
		: base(presetInputs ? "Preset Preview" : "Ray March Preview", presetInputs ? "Preset Preview" : "Preview", "OpenCL field preview over the Rhino viewport.", "Mandelhopper", "05 Render")
	{
		conduit = new PreviewConduit(this);
	}

	public override void CreateAttributes()
	{
		m_attributes = new PreviewAttributes(this);
	}

	protected override void RegisterInputParams(GH_InputParamManager p)
	{
		if (this is RayMarchPresetPreview)
		{
			p.AddParameter(new FieldParameter(), "Field", "F", "Field to preview.", GH_ParamAccess.item);
			p.AddNumberParameter("Scale", "R", "Settled viewport resolution multiplier.", GH_ParamAccess.item, 1.0);
			p.AddIntegerParameter("GPU", "G", "0 = Auto (discrete GPU → integrated GPU); -2 discrete GPU, -3 integrated GPU; 1, 2… pick a device by OpenCL Devices index.", GH_ParamAccess.item, 0);
			p.AddBooleanParameter("Enabled", "E", "Enable viewport preview.", GH_ParamAccess.item, true);
			p.AddParameter(new PreviewControlsParameter(), "Interaction", "I", "Motion and preview controls; optional.", GH_ParamAccess.item);
			p[4].Optional = true;
			p.AddParameter(new CapturePresetParameter(), "Capture Preset", "S", "Shared march, surface, lighting, fog and effects settings; optional.", GH_ParamAccess.item);
			p[5].Optional = true;
			p.AddParameter(EngineInput(), "Engine", "EN", EngineInput().Description, GH_ParamAccess.item);
			p.AddParameter(NebulaInput(), "Nebula", "N", NebulaInput().Description, GH_ParamAccess.item);
			return;
		}
		p.AddParameter(new FieldParameter(), "Field", "F", "Mandelbulb field, optionally extended through Field Scene Settings with analytic CSG.", GH_ParamAccess.item);
		p.AddNumberParameter("Scale", "R", "Settled resolution multiplier of the active Rhino viewport. 1.0 matches viewport pixels; above 1 is higher resolution and below 1 is lower.", GH_ParamAccess.item, 1.0);
		p.AddIntegerParameter("GPU", "G", "0 = Auto (discrete GPU → integrated GPU); -2 discrete GPU, -3 integrated GPU; 1, 2… pick a device by OpenCL Devices index.", GH_ParamAccess.item, 0);
		p.AddBooleanParameter("Enabled", "E", "Enable preview.", GH_ParamAccess.item, @default: true);
		p.AddParameter(new RenderControlsParameter(), "Settings", "S", "Shared Ray March Settings; optional.", GH_ParamAccess.item);
		p[4].Optional = true;
		p.AddParameter(new PreviewControlsParameter(), "Interaction", "P", "Preview Settings; optional.", GH_ParamAccess.item);
		p[5].Optional = true;
		p.AddParameter(new BackgroundParameter(), "Background", "B", "Official environment background settings; optional.", GH_ParamAccess.item);
		p[6].Optional = true;
		p.AddParameter(new FogParameter(), "Fog", "V", "Official Basic and Distance Volumetric Fog settings; optional.", GH_ParamAccess.item);
		p[7].Optional = true;
		p.AddParameter(new MaterialParameter(), "Material", "M", "Official surface and specular material settings; optional.", GH_ParamAccess.item);
		p[8].Optional = true;
		p.AddParameter(new LightingParameter(), "Lighting", "L", "Official directional and fill light settings; optional.", GH_ParamAccess.item);
		p[9].Optional = true;
		p.AddParameter(new AmbientOcclusionParameter(), "Ambient Occlusion", "AO", "Official ambient occlusion settings; optional.", GH_ParamAccess.item);
		p[10].Optional = true;
		p.AddParameter(new EnvironmentParameter(), "Environment Mapping", "EM", "Official environment-map settings; optional.", GH_ParamAccess.item);
		p[11].Optional = true;
		int index = p.AddParameter(new AuxiliaryLightsParameter(), "Auxiliary Lights", "AL", "Official directional/point/spot/projection/beam light collection; optional.", GH_ParamAccess.item);
		p[index].Optional = true;
		int index2 = p.AddParameter(new RenderEffectsParameter(), "Render Effects", "FX", "Official Image Adjustments and Glow settings; optional.", GH_ParamAccess.item);
		p[index2].Optional = true;
		int index3 = p.AddParameter(new CameraEffectsParameter(), "Camera Effects", "CFX", "Official Anti-Aliasing, Depth of Field and Stereo settings; optional.", GH_ParamAccess.item);
		p[index3].Optional = true;
	}

	protected override void RegisterOutputParams(GH_OutputParamManager p)
	{
		p.AddTextParameter("Status", "S", "OpenCL device, frame size, timing, hit count, texture compositor state, or error.", GH_ParamAccess.item);
	}

	public override void AddedToDocument(GH_Document document)
	{
		removed = false;
		conduit.Enabled = true;
		base.AddedToDocument(document);
	}

    // Upstream expiration happens before expensive source conversion. Stop displaying
    // the old scene immediately, while internal progress/status refreshes retain it.
    public override void ExpireSolution(bool recompute)
    {
        if (!refreshingStatus) officialStatusOnly = false;
        if (!refreshingStatus && states is not null)
        {
            sceneRevision++;
            field = null;
            foreach (var state in states.Values)
            {
                state.Cancellation?.Cancel();
                state.MotionVersion++;
                state.DynamicPending = null; state.SettledPending = null;
                state.DynamicAfterBusy = false; state.SettledAfterBusy = false;
                state.LastViewportStamp = null; state.Failed = null;
                state.NeedsInitialFrame = true;
                ClearDisplayedFrame(state);
            }
        }
        base.ExpireSolution(recompute);
    }

    private void RefreshStatus()
    {
        refreshingStatus = true;
        try { ExpireSolution(false); }
        finally { refreshingStatus = false; }
    }

	protected override void BeforeSolveInstance()
	{
		receivedField = false;
	}

	protected override void AfterSolveInstance()
	{
		if (receivedField)
		{
			if (enabled && !Hidden) StartProgressMonitoring();
			return;
		}
		field = null;
		indicator = IndicatorState.None;
		foreach (ViewState value in states.Values)
		{
			value.Cancellation?.Cancel();
			value.MotionVersion++;
			value.DynamicPending = null;
			value.SettledPending = null;
			value.Display?.Dispose();
			value.Display = null;
			value.DepthLayer?.Dispose();value.DepthLayer=null;value.DepthKey=null;
            value.Bitmap?.Dispose();
			value.Bitmap = null;
		}
	}

	protected override void SolveInstance(IGH_DataAccess da)
	{
		if (da.Iteration > 0)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, "One field per Preview component; scene merging is not yet implemented.");
			return;
		}
		FieldGoo destination = new FieldGoo();
		double destination2 = 1.0;
		int destination3 = 0;
		bool destination4 = true;
		try
		{
			GpuValueListBinder.Populate(base.Params.Input[2]);
		}
		catch (Exception ex)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, "Could not populate GPU Value List: " + ex.Message);
		}
		if (!da.GetData(0, ref destination) || !da.GetData(1, ref destination2) || !da.GetData(2, ref destination3) || !da.GetData(3, ref destination4))
		{
			return;
		}
		CapturePreset? officialPreset = null;
		RenderControlsGoo destination5 = new RenderControlsGoo();
		PreviewControlsGoo destination6 = new PreviewControlsGoo();
		BackgroundGoo destination7 = new BackgroundGoo();
		FogGoo destination8 = new FogGoo();
		MaterialGoo destination9 = new MaterialGoo();
		LightingGoo destination10 = new LightingGoo();
		AmbientOcclusionGoo destination11 = new AmbientOcclusionGoo();
		EnvironmentGoo destination12 = new EnvironmentGoo();
		SurfaceTextureGoo surfaceTextureGoo = new SurfaceTextureGoo();
		AuxiliaryLightsGoo destination13 = new AuxiliaryLightsGoo();
		RenderEffectsGoo destination14 = new RenderEffectsGoo();
		CameraEffectsGoo destination15 = new CameraEffectsGoo();
		ColoringGoo coloringGoo = new ColoringGoo();
		RenderControls value;
		PreviewControls value2;
		BackgroundControls value3;
		FogControls value4;
		MaterialControls value5;
		LightingControls value6;
		AmbientOcclusionControls value7;
		EnvironmentControls value8;
		SurfaceTextureControls value9;
		AuxiliaryLightingControls value10;
		RenderEffectsControls value11;
		CameraEffectsControls value12;
		ColoringControls value13;
		try
		{
			if (this is RayMarchPresetPreview)
			{
				var presetGoo = new CapturePresetGoo();
				da.GetData(4, ref destination6);
				bool hasPreset = da.GetData(5, ref presetGoo);
				var preset = hasPreset ? presetGoo.Value : new CapturePreset();
				officialPreset = hasPreset ? preset : null;
				CapturePresetLibrary.Validate(preset);
				value = FieldMarchProfile.Resolve(destination.Value, preset.March);
				marchDeOverridden = preset.March is not null && (preset.March.OverrideMask & 8) != 0;
				value3 = preset.Background ?? destination7.Value;
				value4 = preset.Fog ?? destination8.Value;
				value5 = preset.Material ?? destination9.Value;
				value6 = preset.Lighting ?? destination10.Value;
				value7 = preset.AmbientOcclusion ?? destination11.Value;
				value8 = preset.Environment ?? destination12.Value;
				value9 = preset.Texture ?? surfaceTextureGoo.Value;
				value10 = preset.AuxiliaryLights ?? destination13.Value;
				value11 = preset.Effects ?? destination14.Value;
				value12 = preset.CameraEffects ?? destination15.Value;
				value13 = preset.Coloring ?? coloringGoo.Value;
			}
			else
			{
				da.GetData(4, ref destination5);
				da.GetData(5, ref destination6);
				da.GetData(6, ref destination7);
				da.GetData(7, ref destination8);
				da.GetData(8, ref destination9);
				da.GetData(9, ref destination10);
				da.GetData(10, ref destination11);
				da.GetData(11, ref destination12);
				da.GetData(12, ref destination13);
				da.GetData(13, ref destination14);
				da.GetData(14, ref destination15);
				value = FieldMarchProfile.Resolve(destination.Value, Params.Input[4].SourceCount > 0 ? destination5.Value : null);
				marchDeOverridden = Params.Input[4].SourceCount > 0 && (destination5.Value.OverrideMask & 8) != 0;
				value3 = destination7.Value;
				value4 = destination8.Value;
				value5 = destination9.Value;
				value6 = destination10.Value;
				value7 = destination11.Value;
				value8 = destination12.Value;
				value9 = surfaceTextureGoo.Value;
				value10 = destination13.Value;
				value11 = destination14.Value;
				value12 = destination15.Value;
				value13 = coloringGoo.Value;
			}
			value2 = destination6.Value;
			value.Validate();
			value2.Validate();
			value3.Validate();
			value4.Validate();
			value5.Validate();
			value6.Validate();
			value7.Validate();
			value8.Validate();
			value9.Validate();
			value10.Validate();
			value11.Validate();
			value12.Validate();

            value12=ResolvePreviewSampling(value12);
			value13.Validate();
			if (value9.RoughnessEnabled && !value5.RoughSurface)
			{
				AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, "Roughness Texture is enabled but Material Settings Rough Surface is False, so the texture has no effect.");
			}
			AddColoringDependencyWarnings(value13, value5, value8);
		}
		catch (ArgumentException ex2)
		{
			ClearForError(ex2.Message);
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, ex2.Message);
			return;
		}
		if (destination2 > 4.0 && Math.Abs(destination2 - Math.Round(destination2)) < 1E-09)
		{
			RhinoViewport rhinoViewport = RhinoDoc.ActiveDoc?.Views.ActiveView?.ActiveViewport;
			rhinoViewportForOfficial = rhinoViewport;
			if (rhinoViewport != null && rhinoViewport.Size.Width > 0)
			{
				destination2 /= (double)rhinoViewport.Size.Width;
			}
		}
		if (!double.IsFinite(destination2) || destination2 <= 0.0 || destination2 > 4.0 || destination3 < -3)
		{
			ClearForError("Scale must be greater than 0 and at most 4; GPU must be a device index (0 = Auto) or -1 to -3.");
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, "Scale must be greater than 0 and at most 4; GPU index must be non-negative.");
			return;
		}
		string? officialNote = null;
		OfficialParameterTable? officialTable = null;
		rhinoViewportForOfficial ??= RhinoDoc.ActiveDoc?.Views.ActiveView?.ActiveViewport;
		if (this is RayMarchPresetPreview && Params.Input.Count > 6)
		{
			int engine = 0;
			EnumValueListBinder.Populate(Params.Input[6], new[] { ("Mandelhopper", 0), ("Auto", 1) });
			da.GetData(6, ref engine);
			if (engine == 1 && destination4)
			{
				// 原版場景需要完整、具體的 Preset：March 先與公式預設合併（部分覆寫）並以作用中視窗解析自動距離；
				// Rhino 顯示模式的 gamma／淡化在原版場景沒有對應，原版 kernel 不套用（Status 註明）
				CapturePreset? composed = officialPreset;
				officialDisplayNote = null;
				officialBackgroundOpacity = OfficialKernelPreset.BackgroundOpacity(composed);
				if (composed is not null)
				{
					double viewDistance = rhinoViewportForOfficial is null ? 0 : ViewportCamera.ReadMaximumDistance(rhinoViewportForOfficial);
					composed = OfficialKernelPreset.Prepare(destination.Value, composed, viewDistance, out var notes);
					if (notes.Count > 0) officialDisplayNote = "\n⟦Mandelhopper settings not applied by the official kernel‖原版 kernel 不使用的 Mandelhopper 設定⟧:\n- " + string.Join("\n- ", notes);
				}
				officialTable = OfficialKernelRenderer.ComposeParameters(destination.Value, composed, out string? why);
				if (officialTable is null) officialNote = Bilingual.T("Mandelhopper engine (official kernel cannot express: " + why + ")", "Mandelhopper 引擎（原版 kernel 無法表達：" + why + "）");
				// Nebula Settings 接上時：同一張原版參數表加上 nebula，視窗改顯示原版 nebula（與 Nebula Capture 的 Engine=Auto 相同）
				officialNebula = false;
				if (officialTable is not null && Params.Input.Count > 7 && Params.Input[7].SourceCount > 0)
				{
					var nebula = new NebulaGoo();
					if (da.GetData(7, ref nebula) && nebula.IsValid)
					{
						try { officialTable = OfficialNebulaPatches.Apply(officialTable, nebula.Value); officialNebula = true; }
						catch (Exception e) when (e is ArgumentException or InvalidOperationException) { officialTable = null; officialNote = Bilingual.T("Mandelhopper engine (official nebula cannot express: " + e.Message + ")", "Mandelhopper 引擎（原版 nebula 無法表達：" + e.Message + "）"); }
					}
				}
			}
			else if (this is RayMarchPresetPreview && Params.Input.Count > 7 && Params.Input[7].SourceCount > 0)
			{
				officialDisplayNote = null;
				officialNote = "⟦Nebula Settings are shown only with Engine=Auto (official kernel)‖Nebula Settings 只在 Engine=Auto（原版 kernel）時顯示⟧";
			}
		}
		if (officialTable is not null)
		{
			officialActive = true;
			sceneRevision++;
			foreach (ViewState state in states.Values)
			{
				ClearDisplayedFrame(state);
				state.Cancellation?.Cancel();
				state.MotionVersion++;
				state.DynamicPending = null; state.SettledPending = null;
				state.DynamicAfterBusy = false; state.SettledAfterBusy = false;
				state.NeedsInitialFrame = true; state.LastViewportStamp = null; state.Completed = null; state.Failed = null;
			}
			field = null;
			enabled = destination4;
			if (officialStatusOnly) officialStatusOnly = false;
			else OfficialSession.SetScene(officialTable, Math.Min(destination2, 2.0), destination3, !officialNebula && (value2?.DepthComposition ?? false), officialNebula ? 1 : officialBackgroundOpacity);
			OfficialSession.MovingImage = (value2?.MovingDisplay ?? 0) == 1;
			da.SetData(0, (officialNebula ? "⟦Official 2.34 nebula (Engine=Auto)‖原版 2.34 nebula⟧: " : "⟦Official 2.34 kernel (Engine=Auto)‖原版 2.34 kernel⟧: ") + OfficialSession.Status + (officialDisplayNote ?? ""));
			RhinoDoc.ActiveDoc?.Views.Redraw();
			return;
		}
		if (officialActive) { officialActive = false; officialSession?.SetScene(null, 1, 0); }
		if (field != destination.Value || deviceIndex != destination3 || resolutionScale != destination2 || renderControls != value || previewControls != value2 || background != value3 || fog != value4 || material != value5 || lighting != value6 || ambientOcclusion != value7 || environment != value8 || surfaceTextures != value9 || !auxiliaryLights.Equals(value10) || effects != value11 || cameraEffects != value12 || !coloring.Equals(value13) || enabled != destination4)
		{
			sceneRevision++;
            foreach (ViewState value14 in states.Values)
			{
                ClearDisplayedFrame(value14);
				value14.Cancellation?.Cancel();
				value14.MotionVersion++;
				value14.DynamicPending = null;
				value14.SettledPending = null;
				value14.DynamicAfterBusy = false;
				value14.SettledAfterBusy = false;
				value14.NeedsInitialFrame = true;
                value14.LastDynamicRenderMilliseconds=0;value14.MotionPreview.Reset();
				value14.LastViewportStamp = null;
				value14.Completed = null;
				value14.Failed = null;
			}
		}
		renderControls = value;
		previewControls = value2;
		background = value3;
		fog = value4;
		material = value5;
		lighting = value6;
		ambientOcclusion = value7;
		environment = value8;
		surfaceTextures = value9;
		auxiliaryLights = value10;
		effects = value11;
		cameraEffects = value12;
		coloring = value13;
		receivedField = true;
		field = destination.Value;
		resolutionScale = destination2;
		deviceIndex = destination3;
		enabled = destination4;
		da.SetData(0, (error ?? status ?? "OpenCL preview is waiting for a Rhino viewport redraw.") + (officialNote is null ? "" : "；" + officialNote));
		if (error != null)
		{
			AddRuntimeMessage(GH_RuntimeMessageLevel.Error, error);
		}
	}

	private void AddColoringDependencyWarnings(ColoringControls value, MaterialControls materialValue, EnvironmentControls environmentValue)
	{
		if (value.Enabled)
		{
			HashSet<MaterialGradientChannel> hashSet = (from x in value.Gradients
				where x.Enabled
				select x.Channel).ToHashSet();
			if (hashSet.Contains(MaterialGradientChannel.Specular) && !materialValue.PlasticSpecular && !materialValue.Metallic)
			{
				AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, "Specular Gradient needs Plastic Specular or Metallic Specular enabled.");
			}
			if (hashSet.Contains(MaterialGradientChannel.Diffuse) && !materialValue.PlasticSpecular && !materialValue.Metallic)
			{
				AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, "Diffuse Gradient follows Mandelbulber's specular-width path and needs Plastic or Metallic Specular enabled.");
			}
			if (hashSet.Contains(MaterialGradientChannel.Luminosity) && materialValue.Luminosity <= 0.0)
			{
				AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, "Luminosity Gradient needs Material Luminosity Strength greater than zero.");
			}
			if (hashSet.Contains(MaterialGradientChannel.Roughness) && !materialValue.RoughSurface)
			{
				AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, "Roughness Gradient needs Material Rough Surface enabled.");
			}
			if (hashSet.Contains(MaterialGradientChannel.Reflectance) && (!environmentValue.Enabled || materialValue.Reflectance <= 0.0))
			{
				AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, "Reflectance Gradient needs Environment Mapping enabled and Material Reflectance greater than zero.");
			}
		}
	}

	public override void DrawViewportWires(IGH_PreviewArgs args)
	{
		UpdateViewport(args.Viewport);
	}

	private void UpdateViewport(RhinoViewport viewport)
	{
        if(!PreviewDocumentEnabled)return;
		if(NebulaViewportPreview.IsActive(viewport.Id)){if(states.TryGetValue(viewport.Id,out var paused)){paused.Cancellation?.Cancel();paused.DynamicPending=null;paused.SettledPending=null;paused.DynamicAfterBusy=false;paused.SettledAfterBusy=false;paused.MotionVersion++;}return;}
		if (base.Hidden || !enabled || (object)field == null)
		{
			return;
		}
		if (viewport.Size.Width < 1 || viewport.Size.Height < 1)
		{
			return;
		}
		if (!states.TryGetValue(viewport.Id, out ViewState value))
		{
			value = new ViewState { NeedsInitialFrame = true, ViewportId=viewport.Id };
			states.Add(viewport.Id, value);
		}
		try
		{
			RayCamera viewportCamera=ViewportCamera.Read(viewport,viewport.Size.Width,viewport.Size.Height);
            ViewportStamp viewportStamp = ViewportStamp.From(viewportCamera);
			bool num = value.LastViewportStamp != viewportStamp;
			if (num)
			{
				value.LastViewportStamp = viewportStamp;
				value.CameraChanged = Environment.TickCount64;
				// A pending settled request belongs to the previous camera motion.
				// Its stamp is replaced below, so keeping this flag would start a
				// full render immediately when the current dynamic render finishes.
				value.SettledAfterBusy = false;
				if (!value.RenderingDynamic)
				{
					value.Cancellation?.Cancel();
				}
			}
			int num2;
			int num3;
			checked
			{
				num2 = (int)Math.Round((double)viewport.Size.Width * resolutionScale);
				num3 = (int)Math.Round((double)viewport.Size.Height * resolutionScale);
			}
			if (num2 < 1 || num3 < 1 || (long)num2 * (long)num3 > 16777216)
			{
				throw new ArgumentOutOfRangeException("resolutionScale", "Preview resolution must contain 1 to 16 million pixels.");
			}
			RayCamera camera = ViewportCamera.Read(viewport, num2, num3);
			double viewportDistance = value.RangeCache.Resolve(viewportCamera,num,()=>ViewportCamera.ReadMaximumDistance(viewport));
			PreviewQuality previewQuality = ResolvePreviewQuality(renderControls, viewportDistance) with{PreviewSamplingBudget=previewControls.MaximumPrimarySamples};
			CameraEffectsControls cameraEffectsControls = previewControls.ResolveCameraEffects(cameraEffects) with
			{
				Stereo = cameraEffects.EffectiveStereo with
				{
					UseViewportSplit = true
				}
			};
			FrameKey frameKey = new FrameKey(field, camera, num2, num3, deviceIndex, previewQuality, background, ResolvePreviewFog(fog,false,cameraEffectsControls), material, lighting, ambientOcclusion, environment, surfaceTextures, auxiliaryLights, effects, cameraEffectsControls, coloring);
			if (num)
			{
				double num4 = resolutionScale * (NineHybridScene.Contains(field)?1.0:previewControls.DynamicRatio);
				checked
				{
					int width = Math.Max(1, Math.Min(num2, (int)Math.Round((double)viewport.Size.Width * num4)));
					int height = Math.Max(1, Math.Min(num3, (int)Math.Round((double)viewport.Size.Height * num4)));
					bool bootstrap = value.Display == null || value.NeedsInitialFrame;
					(width, height) = InitialFrameSize(width, height, bootstrap);
					RayCamera camera2 = ViewportCamera.Read(viewport, width, height);
                    bool scatorJacobian = previewQuality.PolynomialDistanceMethod == PolynomialDistanceMethod.OrbitJacobian
                        && field.Root.PostOrder().OfType<OrbitProgramFieldNode>()
                            .Any(n => n.Program.Steps.OfType<Mandelhopper.Orbit.ScatorPowerStep>().Any(s => s.Window.Enabled));
                    bool adaptiveMotion=(value.MotionPreview.Enabled||AutomaticMotionPreview.FirstFrameLight(field))&&AutomaticMotionPreview.Eligible(field);
                    bool retainedBox=OpenClMandelbulb.CanUseBoxProgram(field)||(OpenClMandelbulb.CanUseAboxContinuationProgram(field)&&OpenClMandelbulb.GetAboxProgramLayout(field)<8);
                    bool boxInteractive=retainedBox||adaptiveMotion;
                    int dynamicSteps = bootstrap ? Math.Min(previewControls.DynamicSteps, 96) : previewControls.DynamicSteps;
                    // P3 Julia/non-Julia probes: 160 steps left broad holes; 512
                    // retains the settled silhouette. Explicit full March Steps
                    // remains the ceiling, and a higher dynamic budget is honored.
                    if (scatorJacobian) dynamicSteps = Math.Max(dynamicSteps, 512);
                    if(!bootstrap)dynamicSteps=Math.Max(dynamicSteps,ImageHybridPreviewPolicy.MinimumDynamicSteps(field));
                    if(!bootstrap&&FieldMarchProfile.UsesBoxFoldBulbGradient(field))dynamicSteps=Math.Max(dynamicSteps,1024);

					var dynamicField=field.LimitForPreview(bootstrap ? Math.Min(previewControls.DynamicIterations, 64) : previewControls.DynamicIterations, previewControls.DynamicTreeIterations, previewControls.DynamicTreePasses,preserveImageHybridIterations:!bootstrap);
                    FrameKey key = new FrameKey(dynamicField, AuxiliaryLights: new AuxiliaryLightingControls(auxiliaryLights.Lights.Select((AuxiliaryLightControls light) => (light.Type != AuxiliaryLightType.Beam) ? light with{CastShadows=boxInteractive?false:light.CastShadows} : light with
					{
						CastShadows=boxInteractive?false:light.CastShadows,
                        BeamSamples = Math.Min(light.BeamSamples, previewControls.DynamicBeamSamples)
					}).ToArray()), CameraEffects: cameraEffectsControls with
					{
						AntiAliasing = cameraEffects.EffectiveAntiAliasing with
						{
							Enabled = false
						},
						DepthOfField = cameraEffects.EffectiveDepthOfField with
						{
							Enabled = false
						}
					}, Fog: ResolvePreviewFog(previewControls.ResolveDynamicFog(fog,field,dynamicField),true,cameraEffectsControls), AmbientOcclusion: previewControls.ResolveDynamicAmbientOcclusion(ambientOcclusion,(OpenClMandelbulb.CanUseAboxContinuationProgram(field)&&OpenClMandelbulb.GetAboxProgramLayout(field)<8)||adaptiveMotion), Camera: camera2, Width: width, Height: height, Device: deviceIndex, Quality: previewQuality with
					{
						HitRefinementSteps = boxInteractive ? 4 : previewQuality.HitRefinementSteps,
                        MaximumSteps = Math.Min(previewQuality.MaximumSteps, dynamicSteps),
                        DeFactor = previewControls.ResolveDynamicDeFactor(field, previewQuality.DeFactor, marchDeOverridden),
						FastVolumetricFog = true,
						PolynomialDistanceMethod = scatorJacobian ? PolynomialDistanceMethod.OrbitJacobian : previewControls.ResolveDynamicPolynomialDistance(previewQuality.PolynomialDistanceMethod,field)
					}, Background: background, Material: material, Lighting: boxInteractive ? lighting with{CastShadows=false} : lighting, Environment: environment, SurfaceTextures: surfaceTextures, Effects: effects, Coloring: coloring, CameraMotion:!bootstrap, AdaptiveMotion:adaptiveMotion);
					// Keep the last displayed-frame statistics during normal motion.
					// The progress timer owns startup/slow-request text.
					indicator = IndicatorState.Loading;
					QueueDynamic(value, key);
					ScheduleSettledRequest(value, frameKey, viewportStamp);
				}
			}
			else if (Environment.TickCount64 - value.CameraChanged >= previewControls.SettleMilliseconds && value.Completed != frameKey && value.Requested != frameKey)
			{
				if (value.Busy)
				{
                    if(!value.RenderingDynamic&&value.Cancellation?.IsCancellationRequested!=true&&value.Requested is{} previous)
                        PreviewDiagnostics.Write(InstanceGuid,$"request={value.RequestId} viewport={value.ViewportId} replacing settled request: camera={previous.Camera!=frameKey.Camera}, range={previous.Quality.MaximumDistance:0.########}->{frameKey.Quality.MaximumDistance:0.########}, quality={previous.Quality!=frameKey.Quality}, field={previous.Field!=frameKey.Field}, effects={previous.Effects!=frameKey.Effects}, cameraEffects={previous.CameraEffects!=frameKey.CameraEffects}, lights={previous.Lighting!=frameKey.Lighting}, coloring={!previous.Coloring.Equals(frameKey.Coloring)}");
					value.SettledPending = frameKey;
					value.SettledStamp = viewportStamp;
					DeferSettledRequest(value);
				}
				else if (value.Failed != frameKey)
				{
					Request(value, frameKey, interactive: false);
				}
			}
		}
		catch (Exception ex)
		{
			PreviewDiagnostics.Write(InstanceGuid, "viewport request ERROR " + ex);
			ClearForError("Viewport request: " + ex.Message + "; log: " + PreviewDiagnostics.LogPath);
			base.Message = "Preview error";
		}
	}

	private void Request(ViewState state, FrameKey key, bool interactive)
	{
		if (NebulaViewportPreview.IsActive(state.ViewportId) || state.Disposed || state.Busy || base.Hidden || !enabled || (object)field == null)
		{
			return;
		}
		indicator = IndicatorState.Loading;
		error = null;
		bool newton = key.Field.Root.PostOrder().OfType<OrbitProgramFieldNode>().Any(n => n.Program.Steps.Any(s => s is Mandelhopper.Orbit.NewtonPow3Step { Window.Enabled: true } or Mandelhopper.Orbit.ReciprocalBlendStep { Window.Enabled: true }));
		bool jos = key.Field.Root.PostOrder().OfType<OrbitProgramFieldNode>().Any(n => n.Program.Steps.Any(s => s is Mandelhopper.Orbit.JosDistanceStep { Window.Enabled: true }));
		bool abs = PreviewControls.UsesAbsPower2(key.Field);
        bool kleinian4d = key.Field.Root is OrbitProgramFieldNode pk4d && pk4d.Program.Steps.Count==6
            && pk4d.Program.Steps[0] is Mandelhopper.Orbit.RadiusLiftStep
            && pk4d.Program.Steps[5] is Mandelhopper.Orbit.TubePlaneDistanceStep;
        // Keep moving-frame cancellation granularity; settled 4D needs enough
        // concurrent rays to occupy the GPU without changing any pixel quality.
        int tileRows = (key.AdaptiveMotion||OpenClMandelbulb.CanUseAboxContinuationProgram(key.Field)) ? Math.Max(previewControls.TileRows,64) : kleinian4d && !interactive ? 64 : abs ? (interactive ? Math.Max(previewControls.TileRows,8) : 16) : jos ? previewControls.JosTileRows : newton ? (interactive ? previewControls.NewtonTileRows : 16) : (interactive ? previewControls.TileRows : 8);
        tileRows=ResolveSettledBatch(key.Field,interactive,tileRows,state.EngineIndex==key.Device?state.Engine?.Device.Vendor:null,MaterialControls.NeedsOptics(key.Material),key.Lighting.GlobalIllumination is{Enabled:true});
		bool useDepth=previewControls.DepthComposition;
        bool constructorUpload = state.Display == null;
		state.Busy = true;
		state.RenderingDynamic = interactive;
		state.Requested = key;
		state.Cancellation?.Dispose();
		state.Cancellation = new CancellationTokenSource();
		state.Stopwatch = Stopwatch.StartNew();
		state.RequestId = Guid.NewGuid();
        state.Work=new();
		state.LogPhases = ++state.RequestCount <= 3 || constructorUpload;
		SetPhase(state, "worker queued");
		StartProgressMonitoring();
		CancellationToken token = state.Cancellation.Token;
        long revision = sceneRevision;
        var requestWork=state.Work;
        bool tilePreview=!interactive&&!key.CameraEffects.EffectiveDepthOfField.Enabled&&!key.CameraEffects.EffectiveStereo.Enabled&&!key.CameraEffects.LegacyVerticalFlip&&key.CameraEffects.Lens is null&&key.CameraEffects.MonteCarlo is not{Enabled:true}&&!key.Effects.EffectiveHdrBlur.Enabled&&!key.Effects.EffectiveChromaticAberration.Enabled&&!(key.AmbientOcclusion.Enabled&&key.AmbientOcclusion.Mode==AmbientOcclusionMode.ScreenSpace)&&!MaterialControls.NeedsOptics(key.Material)&&key.Lighting.GlobalIllumination is not{Enabled:true};
        byte[]? tileBackdrop=state.LastBgraRevision==revision&&state.LastBgraView==ViewportStamp.From(key.Camera)?state.LastBgra:null;int backdropWidth=state.DisplayWidth,backdropHeight=state.DisplayHeight;

		Task.Run(delegate
		{
            using var workObserver=RenderWorkProgress.Observe(requestWork.Observe);
			byte[] bgra = null; DepthPreviewData? depthData=null;
			int hitCount = 0;
			int frameWidth = key.Width;
			int frameHeight = key.Height;
			Exception failure = null;
			try
			{

                var tileAccumulator=tilePreview?new PreviewTileAccumulator(key.Width,key.Height,tileBackdrop,backdropWidth,backdropHeight):null;
                var tileDepth=tilePreview&&useDepth?new PreviewTileDepthAccumulator(key.Width,key.Height):null;long lastTileUpdate=0;
                using var tileObserver=tileAccumulator is null?null:RenderTileProgress.Observe(tile=>{token.ThrowIfCancellationRequested();tileAccumulator.Add(tile.FirstRow,tile.Rows,ToBgra(new RenderFrame(tile.Width,tile.Rows,tile.Pixels),false));tileDepth?.Add(tile);long now=Environment.TickCount64;if(now-lastTileUpdate<350)return;lastTileUpdate=now;byte[] snapshot=tileAccumulator.Snapshot();var partialDepth=tileDepth?.Build(key.Camera,token);SetPhase(state,$"settled first-pass tiles {tileAccumulator.CompletedRows}/{key.Height} rows; refinement continues",false);RhinoApp.InvokeOnUiThread((Action)(()=>PublishPartial(state,key,token,snapshot,key.Width,key.Height,partialDepth,revision)));});
				SetPhase(state, "GPU initialization");
                bool transparent=MaterialControls.NeedsOptics(key.Material);
                bool boxOnly=!transparent&&OpenClMandelbulb.CanUseBoxProgram(key.Field);
                bool kleinianOnly=!transparent&&OpenClMandelbulb.CanUseKleinian4DProgram(key.Field);
                bool aboxOnly=transparent?OpenClMandelbulb.TransmissionLayout(key.Field)>=0:OpenClMandelbulb.CanUseAboxContinuationProgram(key.Field);
                if(state.EngineIndex!=key.Device){state.Engine?.Dispose();state.OtherEngine?.Dispose();state.AboxEngine?.Dispose();state.AboxEngine=null;state.KleinianEngine?.Dispose();state.KleinianEngine=null;state.Engine=null;state.OtherEngine=null;}
                if(state.Engine is not null && state.Engine.AboxProgramsOnly!=aboxOnly){(state.Engine,state.AboxEngine)=(state.AboxEngine,state.Engine);}
                if(!aboxOnly && state.Engine is not null && state.Engine.Kleinian4DProgramsOnly!=kleinianOnly){(state.Engine,state.KleinianEngine)=(state.KleinianEngine,state.Engine);}
                if(!aboxOnly && !kleinianOnly && state.Engine is not null && state.Engine.BoxProgramsOnly!=boxOnly){(state.Engine,state.OtherEngine)=(state.OtherEngine,state.Engine);}
                if(aboxOnly && state.Engine is not null && state.Engine.AboxProgramLayout!=OpenClMandelbulb.GetAboxProgramLayout(key.Field)){state.Engine.Dispose();state.Engine=null;}
                if(state.Engine is not null && state.Engine.TransmissionProgram!=transparent){state.Engine.Dispose();state.Engine=null;}
                if(state.Engine is not null && state.Engine.TransmissionProgram!=transparent){state.Engine.Dispose();state.Engine=null;}
                if (state.Engine == null)
				{
					Stopwatch initialization = Stopwatch.StartNew();
					IReadOnlyList<GpuDevice> readOnlyList = OpenClMandelbulb.EnumerateGpuDevices();
					int deviceIndex = OpenClMandelbulb.ResolveDeviceIndex(key.Device, readOnlyList);
					if (deviceIndex < 0 || deviceIndex >= readOnlyList.Count)
					{
						throw new InvalidOperationException("Requested OpenCL GPU not available.");
					}
					state.Engine = OpenClMandelbulb.CreateDeferred(readOnlyList[deviceIndex], phase => SetPhase(state, phase, !phase.StartsWith("GPU render rows ", StringComparison.Ordinal)),boxOnly,kleinianOnly,aboxOnly,aboxOnly?OpenClMandelbulb.GetAboxProgramLayout(key.Field):-1,transparent);
					state.ProgramCacheHit = state.Engine.ProgramCacheHit;
					state.ProgramCacheDescription = state.Engine.ProgramCacheDescription;
					state.EngineIndex = key.Device;
					state.InitializationMilliseconds = initialization.Elapsed.TotalMilliseconds;
				}
				double initializedBeforeRender=state.Engine.ProgramInitializationTotalMilliseconds;
				Stopwatch rendering = Stopwatch.StartNew();
				SetPhase(state, $"{(interactive ? "dynamic" : "settled")} render {key.Width}x{key.Height} / {key.Quality.PolynomialDistanceMethod}");
				RenderFrame renderFrame = state.Engine.RenderField(key.Field, key.Camera, key.Width, key.Height, key.Quality with{Interactive=interactive,AdaptiveDispatchMilliseconds=interactive?0:SettledDispatchBudgetMilliseconds}, key.Background, key.Fog, key.Material, key.Lighting, key.AmbientOcclusion, key.Environment, key.SurfaceTextures, key.AuxiliaryLights, key.Effects, key.CameraEffects, key.Coloring, token, tileRows, partial=>{
                    token.ThrowIfCancellationRequested();var partialBgra=ToBgra(partial,false);var partialDepth=useDepth?DepthPreviewData.Build(partial,key.Camera,token):null;
                    SetPhase(state,partial.SamplingStatistics is{} sampleProgress?$"progressive sample {sampleProgress.Samples}/{sampleProgress.MaximumSamples}; noise {sampleProgress.NoisePercent:0.###}%":partial.ProgressStage??"refinement image ready");
                    RhinoApp.InvokeOnUiThread((Action)(()=>PublishPartial(state,key,token,partialBgra,partial.Width,partial.Height,partialDepth,revision)));
                });
				double programInitialization=Math.Max(0,state.Engine.ProgramInitializationTotalMilliseconds-initializedBeforeRender);
                state.InitializationMilliseconds+=programInitialization;state.ProgramCacheHit=state.Engine.ProgramCacheHit;state.ProgramCacheDescription=state.Engine.ProgramCacheDescription;
                state.RenderMilliseconds = Math.Max(0,rendering.Elapsed.TotalMilliseconds-programInitialization);
                state.TransmissionStatistics=renderFrame.TransmissionStatistics;state.SamplingStatistics=renderFrame.SamplingStatistics;state.GlobalIlluminationStatistics=renderFrame.GlobalIlluminationStatistics;
                if(renderFrame.GlobalIlluminationStatistics is{} giInit)state.RenderMilliseconds=Math.Max(0,state.RenderMilliseconds-giInit.InitializationMilliseconds);
				token.ThrowIfCancellationRequested();
				hitCount = renderFrame.HitCount;
				frameWidth = renderFrame.Width;
				frameHeight = renderFrame.Height;
				SetPhase(state, "RGBA to BGRA conversion");
				state.InvalidColorPixels = 0;
				for(int i=0;i<renderFrame.Pixels.Length;i+=8)
					if(!float.IsFinite(renderFrame.Pixels[i])||!float.IsFinite(renderFrame.Pixels[i+1])||!float.IsFinite(renderFrame.Pixels[i+2])||!float.IsFinite(renderFrame.Pixels[i+3]))state.InvalidColorPixels++;
				if(state.InvalidColorPixels>0)PreviewDiagnostics.Write(InstanceGuid,$"request={state.RequestId} invalid RGBA pixels={state.InvalidColorPixels}; sanitized for display");
				bgra = ToBgra(renderFrame, false);
                if(useDepth)depthData=DepthPreviewData.Build(renderFrame,key.Camera,token);
                ViewportPivot.Publish(renderFrame,key.Camera,false);/* Viewport Sync 沒接 Target 時的旋轉中心（beta.26） */
				SetPhase(state, "waiting for Rhino UI upload");
			}
			catch (OperationCanceledException)
			{
			}
			catch (Exception ex2)
			{
				PreviewDiagnostics.Write(InstanceGuid, $"request={state.RequestId} phase={state.Phase} elapsed={state.Stopwatch?.ElapsedMilliseconds}ms ERROR {ex2}");
				failure = ex2;
			}
			finally
			{
				if (state.Disposed)
				{
					state.Engine?.Dispose();
                    state.OtherEngine?.Dispose();state.OtherEngine=null;
                    state.AboxEngine?.Dispose();state.AboxEngine=null;state.KleinianEngine?.Dispose();state.KleinianEngine=null;
					state.Engine = null;
				}
			}
			RhinoApp.InvokeOnUiThread((Action)delegate
			{
				try { Complete(state, key, interactive, token, bgra, frameWidth, frameHeight, hitCount, failure, depthData, revision); }
				catch(Exception ex) {
					PreviewDiagnostics.Write(InstanceGuid, $"request={state.RequestId} phase={state.Phase} UI ERROR {ex}");
					state.Busy=false; state.Requested=null; state.Failed=key;
					ClearForError(state.Phase+": "+ex.Message+"; log: "+PreviewDiagnostics.LogPath);
					PublishProgress();
				}
			});
		});
	}

    private void PublishPartial(ViewState state, FrameKey key, CancellationToken token, byte[] bgra, int width, int height, DepthPreviewData? depth, long revision)
    {
        if(state.Disposed||token.IsCancellationRequested||revision!=sceneRevision||state.Requested!=key)return;
        DepthPreviewLayer? next=null;
        try {
            next=depth is null?null:new DepthPreviewLayer(depth);
            bool firstTileImage=state.Display is null;UploadBitmap(state,CreateBitmap(width,height,bgra));
            state.LastBgra=bgra;state.LastBgraRevision=revision;state.LastBgraView=ViewportStamp.From(key.Camera);if(firstTileImage&&state.FirstImageMilliseconds==0){state.FirstImageMilliseconds=state.Stopwatch?.ElapsedMilliseconds??0;state.FirstImageRenderMilliseconds=Math.Max(0,state.FirstImageMilliseconds-state.InitializationMilliseconds);}
            var previous=state.DepthLayer;state.DepthLayer=next;next=null;state.DepthKey=depth is null?null:key;previous?.Dispose();
            // A refinement image is not a completion: keep Busy, Completed and indicator unchanged.
            RhinoDoc.ActiveDoc?.Views.Redraw();
        } catch(Exception ex) { next?.Dispose();PreviewDiagnostics.Write(InstanceGuid,"Partial preview upload failed; final render continues: "+ex); }
    }

	private void SetPhase(ViewState state, string phase, bool restartTimer=true)
	{
		if(restartTimer)state.PhaseStarted = Stopwatch.GetTimestamp();
		state.Phase = phase;
		if(state.LogPhases&&restartTimer)PreviewDiagnostics.Write(InstanceGuid, $"request={state.RequestId} elapsed={state.Stopwatch?.ElapsedMilliseconds ?? 0}ms phase={phase}");
	}

	private void StartProgressMonitoring()
	{
		openingWatch ??= Stopwatch.StartNew();
		if(progressTimer!=null)return;
		PreviewDiagnostics.Write(InstanceGuid, "inputs ready; startup monitoring enabled");
		progressTimer = new System.Threading.Timer(_ =>
		{
			if(removed || Interlocked.Exchange(ref progressUiPending,1)!=0)return;
			try {
				RhinoApp.InvokeOnUiThread((Action)(() =>
				{
					try {
						if(removed || !enabled || Hidden || field==null)return;
						// A deserialized Preview may never get a GH wire redraw
						// while outside the clipping box or before GH preview wakes.
						if(states.Count==0) {
							var viewport=RhinoDoc.ActiveDoc?.Views.ActiveView?.ActiveViewport;
							if(viewport!=null)UpdateViewport(viewport);
							else {
								status=$"Waiting for an active Rhino viewport; {openingWatch.ElapsedMilliseconds} ms since inputs ready; log: {PreviewDiagnostics.LogPath}";
								PublishProgress();return;
								}
							}
						var state=states.Values.FirstOrDefault(s=>s.Busy&&!s.Disposed);
						if(state!=null && error==null && (state.Display==null || (state.Stopwatch?.ElapsedMilliseconds ?? 0)>=1000)) {
							status=$"OpenCL GPU {deviceIndex}: {state.Phase}; stage {PreviewDiagnostics.ElapsedMilliseconds(state.PhaseStarted):0} ms; request {state.Stopwatch?.ElapsedMilliseconds ?? 0} ms; log: {PreviewDiagnostics.LogPath}";
							PublishProgress();
							}
						}
					catch(Exception ex) {
						PreviewDiagnostics.Write(InstanceGuid,"startup/progress UI ERROR "+ex);
						ClearForError("Startup/progress UI: "+ex.Message+"; log: "+PreviewDiagnostics.LogPath);PublishProgress();
						}
					finally { Interlocked.Exchange(ref progressUiPending,0); }
				}));
			} catch(Exception ex) { Interlocked.Exchange(ref progressUiPending,0);PreviewDiagnostics.Write(InstanceGuid,"UI dispatch ERROR "+ex); }
		},null,50,1000);
	}

	private void PublishProgress()
	{
		OnPingDocument()?.ScheduleSolution(1, _ => { if(!removed)RefreshStatus(); });
	}

	internal static (int Width, int Height) InitialFrameSize(int width, int height, bool bootstrap)
	{
		if (!bootstrap) return (width, height);
		// A newly opened definition gets one inexpensive image first. Later
		// motion still uses the requested Dynamic Ratio and full dynamic size.
		double scale = Math.Min(1.0, 480.0 / Math.Max(width, height));
		return (Math.Max(1, (int)Math.Round(width * scale)), Math.Max(1, (int)Math.Round(height * scale)));
	}

	private void Complete(ViewState state, FrameKey key, bool interactive, CancellationToken token, byte[]? bgra, int frameWidth, int frameHeight, int hitCount, Exception? failure, DepthPreviewData? depthData=null, long revision=0)
	{
		// Keep the request occupied through upload/redraw: Rhino may re-enter
		// UpdateViewport synchronously during Views.Redraw().
		if (state.Disposed)
		{
			state.Engine?.Dispose();
                    state.OtherEngine?.Dispose();state.OtherEngine=null;
                    state.AboxEngine?.Dispose();state.AboxEngine=null;state.KleinianEngine?.Dispose();state.KleinianEngine=null;
			state.Engine = null;
			return;
		}
		if (failure != null && !token.IsCancellationRequested && revision == sceneRevision)
		{
			state.Busy=false;state.RenderingDynamic=false;state.Requested=null;
			state.Failed = key;
			ClearForError(state.Phase+": "+failure.Message+"; log: "+PreviewDiagnostics.LogPath);
			base.Message = "Preview error";
			OnPingDocument()?.ScheduleSolution(1, delegate
			{
				RefreshStatus();
			});
			state.DynamicAfterBusy=false;state.SettledAfterBusy=false;
			state.DynamicPending=null;state.SettledPending=null;
			return;
		}
		if (bgra != null && !token.IsCancellationRequested && revision == sceneRevision)
		{
			bool firstImage = state.Display == null;
			SetPhase(state, "Rhino RGBA bitmap upload");
			Bitmap bitmap = CreateBitmap(frameWidth, frameHeight, bgra);
			UploadBitmap(state, bitmap);
            state.LastBgra=bgra;state.LastBgraRevision=revision;state.LastBgraView=ViewportStamp.From(key.Camera);
            var oldDepth=state.DepthLayer; state.DepthLayer=depthData is null?null:new DepthPreviewLayer(depthData);state.DepthKey=depthData is null?null:key;oldDepth?.Dispose();
			state.Stopwatch?.Stop();
			if(firstImage) {
				state.FirstImageMilliseconds=state.Stopwatch?.ElapsedMilliseconds ?? 0;
				state.FirstImageRenderMilliseconds=state.RenderMilliseconds;
			}
			state.NeedsInitialFrame = false;
			state.Completed = key;
			state.Failed = null;
			error = null;
			state.DisplayWidth = frameWidth;
			state.DisplayHeight = frameHeight;
			state.LastHitCount = hitCount;
			state.LastMilliseconds = state.Stopwatch?.ElapsedMilliseconds ?? 0;
			if (interactive) { state.LastDynamicRenderMilliseconds = state.RenderMilliseconds;state.MotionPreview.Observe(AutomaticMotionPreview.Eligible(key.Field),key.CameraMotion,false,true,state.RenderMilliseconds); }
			else state.LastSettledRenderMilliseconds = state.RenderMilliseconds;
			status = $"OpenCL GPU {key.Device}: {(state.Engine is null ? "unknown" : GpuLoadSetting.Describe(state.Engine.Device))}; {(interactive ? "dynamic" : "settled")} / {key.Quality.PolynomialDistanceMethod}; {frameWidth} x {frameHeight}; {hitCount} hits; {state.LastMilliseconds} ms total; first image {state.FirstImageMilliseconds} ms (render {state.FirstImageRenderMilliseconds:0} ms); GPU init {state.InitializationMilliseconds:0} ms ({state.ProgramCacheDescription}); render {state.RenderMilliseconds:0} ms; RGBA texture; ray distance {key.Quality.MaximumDistance:0.###}";
			status += PreviewRangeStatus(renderControls, key.Quality);
            if(interactive&&key.CameraEffects.MonteCarlo is{Enabled:true})status+=$"; MC motion bypass; fog lighting stride {key.Fog.LightingSampleStride}";
            else if(MonteCarloControls.UsesIndependentFogGiSampling(key.CameraEffects,key.Fog))status+="; cached Fog GI approximation (independent RNG)";
            status+=key.CameraEffects.EffectiveAntiAliasing.Enabled?"; AA: source settings":"; AA: off (one center sample)";
			if(state.Engine?.TransmissionProgram==true){status+=interactive?"; transmission motion approximation (2 interfaces, cached lighting, bounded continuation)":"; transmission / refraction";if(state.TransmissionStatistics is {} t)status+=$"; {(interactive?"motion continuation":key.Material?.Transmission?.Quality==2?"official trace limits":key.Material?.Transmission?.Quality==1?"balanced continuation":"opaque path limits")} {t.UnresolvedPixels} (interfaces {t.InterfaceLimitPixels}, interior {t.InteriorStepLimitPixels}, exterior {t.ExteriorStepLimitPixels}, distance {t.InteriorDistanceLimitPixels}, rays {t.RayBudgetPixels}, side {t.InterfaceFailurePixels}, shadow {t.ShadowLimitPixels}, shadow side {t.ShadowInterfaceFailurePixels}, medium samples {t.MediumLimitPixels}); residual throughput depth {t.DepthThroughputSum/(frameWidth*frameHeight):G3}, rays {t.RayThroughputSum/(frameWidth*frameHeight):G3}, steps {t.StepThroughputSum/(frameWidth*frameHeight):G3}, side {t.InterfaceThroughputSum/(frameWidth*frameHeight):G3}";}
            if(state.GlobalIlluminationStatistics is{} gi)status+=$"; GI rays {gi.SecondaryRays}, bounces {gi.SurfaceBounces}, depth-limited {gi.DepthLimitedEvaluations}, trace-limited {gi.TraceLimitedEvaluations}, invalid {gi.InvalidEvaluations}; GI init {gi.InitializationMilliseconds:0} ms ({gi.ProgramCache}), build {gi.ProgramBuildMilliseconds:0} ms / wait {gi.ProgramWaitMilliseconds:0} ms";
            else if(key.Lighting?.GlobalIllumination is{Enabled:true}&&interactive)status+="; GI motion bypass";
            if(state.SamplingStatistics is {} sampling)status+=$"; progressive {sampling.Samples}/{sampling.MaximumSamples}, noise {sampling.NoisePercent:0.###}%, converged {sampling.ConvergedPixels}/{sampling.TotalPixels}, denoised {sampling.Denoised}, unresolved paths {sampling.UnresolvedPathPixels}; GPU traced {sampling.TracedPixelSamples}, skipped {sampling.SkippedPixelSamples}, dispersion {sampling.DispersionGain:G3}, {(sampling.SpectralMode==1?"balanced pairs":"independent")}, seed {sampling.Seed}, stop {sampling.StopReason}, sampling {sampling.ElapsedSeconds:0.###}s; mask {(sampling.GpuMaskUsed?"active":sampling.GpuMaskFallback??"off")}";
			status+=$"; fog lighting stride {key.Fog.LightingSampleStride}";
            base.Message = (interactive ? "OpenCL dynamic" : "OpenCL settled");
			status += $"; program build {state.Engine?.ProgramBuildMilliseconds:0} ms / wait {state.Engine?.ProgramWaitMilliseconds:0} ms";
			if(previewControls.DepthComposition)status+=DepthEligible?"; Rhino/GH depth composition (primary samples)":"; depth composition unavailable with DOF/Stereo/non-perspective lens/Monte Carlo/legacy vertical flip; legacy display";
			status += $"; last dynamic {state.LastDynamicRenderMilliseconds:0} ms / settled {state.LastSettledRenderMilliseconds:0} ms";
			if(interactive&&key.AdaptiveMotion)status+=NineHybridScene.Contains(key.Field)?"; nine-slot light motion":"; adaptive motion preview (>400 ms)";
            if(state.InvalidColorPixels>0)status += $"; invalid RGBA pixels {state.InvalidColorPixels}; log: {PreviewDiagnostics.LogPath}";
			OnPingDocument()?.ScheduleSolution(1, delegate
			{
				RefreshStatus();
			});
			indicator = (interactive ? IndicatorState.Loading : IndicatorState.Complete);
			SetPhase(state, "frame displayed");
			if(!state.LogPhases && state.LastMilliseconds>2000)PreviewDiagnostics.Write(InstanceGuid,$"request={state.RequestId} slow frame {state.LastMilliseconds}ms render={state.RenderMilliseconds:0}ms mode={(interactive ? "dynamic" : "settled")}");
			RhinoDoc.ActiveDoc?.Views.Redraw();
		}
		state.Busy=false;state.RenderingDynamic=false;state.Requested=null;
		if (state.SettledAfterBusy)
		{
			FrameKey settledPending = state.SettledPending;
			if ((object)settledPending != null && state.LastViewportStamp == state.SettledStamp && state.Completed != settledPending)
			{
				state.SettledAfterBusy = false;
				Request(state, settledPending, interactive: false);
				return;
			}
		}
		if (state.DynamicAfterBusy)
		{
			FrameKey dynamicPending = state.DynamicPending;
			if ((object)dynamicPending != null && (object)state.LastViewportStamp != null)
			{
				state.DynamicAfterBusy = false;
				QueueDynamic(state, dynamicPending);
				return;
			}
		}
		if (bgra == null)
		{
			RhinoDoc.ActiveDoc?.Views.Redraw();
		}
	}

	private static bool ReusesDisplay(ViewState state,int width,int height) => state.Display!=null && state.DisplayWidth==width && state.DisplayHeight==height;

	private static void UploadBitmap(ViewState state, Bitmap bitmap)
	{
		try {
			if(!ReusesDisplay(state,bitmap.Width,bitmap.Height)) {
				// A size change gets a new texture. The existing one remains alive
				// until construction succeeds, so replacement never blanks a frame.
				var next=new DisplayBitmap(bitmap);var previous=state.Display;
				state.Display=next;previous?.Dispose();
			} else { bitmap.RotateFlip(RotateFlipType.RotateNoneFlipY);state.Display.Update(bitmap); }
			state.Bitmap?.Dispose();state.Bitmap=bitmap;
			state.DisplayWidth=bitmap.Width;state.DisplayHeight=bitmap.Height;
		} catch { bitmap.Dispose(); throw; }
	}

	private static byte[] ToBgra(RenderFrame frame, bool flipVertically)
	{
		byte[] array = new byte[checked(frame.Width * frame.Height * 4)];
		for (int i = 0; i < frame.Height; i++)
		{
			for (int j = 0; j < frame.Width; j++)
			{
				int num = (i * frame.Width + j) * 8;
				int num2 = ((flipVertically ? (frame.Height - 1 - i) : i) * frame.Width + j) * 4;
				array[num2] = C(frame.Pixels[num + 2]);
				array[num2 + 1] = C(frame.Pixels[num + 1]);
				array[num2 + 2] = C(frame.Pixels[num]);
				array[num2 + 3] = C(frame.Pixels[num + 3]);
			}
		}
		return array;
		static byte C(float value)
		{
			// Clamp before integer conversion: HDR, infinity or NaN must never
			// turn a successfully rendered frame into an arithmetic exception.
			if (float.IsNaN(value) || value <= 0f) return 0;
			if (value >= 1f) return 255;
			return (byte)Math.Round(value * 255.0);
		}
	}

	private static Bitmap CreateBitmap(int width, int height, byte[] bgra)
	{
		Bitmap bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
		BitmapData bitmapData = bitmap.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
		try
		{
			Marshal.Copy(bgra, 0, bitmapData.Scan0, bgra.Length);
		}
		finally
		{
			bitmap.UnlockBits(bitmapData);
		}
		return bitmap;
	}

	private void QueueDynamic(ViewState state, FrameKey key)
	{
		state.DynamicPending = key;
		if (state.Busy)
		{
			state.DynamicAfterBusy = true;
			return;
		}
		long elapsed = Environment.TickCount64 - state.LastDynamicStart;
		if (elapsed >= DynamicFrameIntervalMilliseconds)
		{
			state.LastDynamicStart = Environment.TickCount64;
			Request(state, key, interactive: true);
		}
		else
		{
			if (state.DynamicTimerScheduled)
			{
				return;
			}
			state.DynamicTimerScheduled = true;
			Task.Run(async delegate
			{
				await Task.Delay((int)(DynamicFrameIntervalMilliseconds - elapsed)).ConfigureAwait(continueOnCapturedContext: false);
				RhinoApp.InvokeOnUiThread((Action)delegate
				{
					state.DynamicTimerScheduled = false;
					if (!state.Disposed)
					{
						FrameKey dynamicPending = state.DynamicPending;
						if ((object)dynamicPending != null)
						{
							if (state.Busy)
							{
								state.DynamicAfterBusy = true;
							}
							else
							{
								state.LastDynamicStart = Environment.TickCount64;
								Request(state, dynamicPending, interactive: true);
							}
						}
					}
				});
			});
		}
	}

	private static void DeferSettledRequest(ViewState state)
	{
		state.SettledAfterBusy = true;
		// A cold GPU can take longer than the settling delay. Publish the first
		// dynamic image before refinement instead of discarding it while blank.
		// Existing images still allow cancellation to prioritize full quality.
		if ((!state.NeedsInitialFrame && state.Display != null) || !state.RenderingDynamic)
			state.Cancellation?.Cancel();
	}

	private void ScheduleSettledRequest(ViewState state, FrameKey key, ViewportStamp viewportStamp)
	{
		long motionVersion = ++state.MotionVersion;
		state.SettledPending = key;
		state.SettledStamp = viewportStamp;
		Task.Run(async delegate
		{
			await Task.Delay(previewControls.SettleMilliseconds).ConfigureAwait(continueOnCapturedContext: false);
			RhinoApp.InvokeOnUiThread((Action)delegate
			{
				if (!state.Disposed && state.MotionVersion == motionVersion && !(state.SettledPending != key) && !(state.LastViewportStamp != viewportStamp))
				{
					state.DynamicPending = null;
					state.DynamicAfterBusy = false;
					if (state.Busy)
					{
						if (state.Requested != key)
							DeferSettledRequest(state);
					}
					else if (state.Completed != key && state.Requested != key)
					{
						Request(state, key, interactive: false);
					}
				}
			});
		});
	}

    private bool PreviewDocumentEnabled
    {
        get
        {
            var document = OnPingDocument();
            if (document is null) return false;
            var visited = new HashSet<GH_Document>();
            while (document is not null && visited.Add(document))
            {
                if (!document.Enabled) return false;
                if (!document.Nested) return true;
                document = (document.Owner as IGH_DocumentObject)?.OnPingDocument();
            }
            return false;
        }
    }

    private bool DepthEligible => previewControls.DepthComposition&&cameraEffects.Lens is null&&cameraEffects.MonteCarlo is not{Enabled:true}&&!cameraEffects.LegacyVerticalFlip&&!cameraEffects.EffectiveDepthOfField.Enabled&&!cameraEffects.EffectiveStereo.Enabled;
    private void DrawDepth(DrawEventArgs e){
      if(!PreviewDocumentEnabled||NebulaViewportPreview.IsActive(e.Viewport.Id)||!DepthEligible||Hidden||!enabled||field is null||!states.TryGetValue(e.Viewport.Id,out var state)||state.DepthLayer is null)return;
      var size=FitSpriteSize(e.Viewport.Bounds.Width,e.Viewport.Bounds.Height,state.DepthLayer.Data.Width,state.DepthLayer.Data.Height);
      try{
        // Full image is only a far background. Never paste a stale camera image behind reprojected world samples.
        bool same=state.DepthKey is not null&&ViewportStamp.From(ViewportCamera.Read(e.Viewport,state.DepthLayer.Data.Width,state.DepthLayer.Data.Height))==ViewportStamp.From(state.DepthKey.Camera);
        // Moving Display = Image（beta.32）：視角移動中只把最新的影像當背景（不寫深度），不畫重投影點；停下後恢復深度合成
        if(!same&&previewControls.MovingDisplay==1){if(state.Display is not null){e.Display.PushDepthTesting(false);e.Display.PushDepthWriting(false);try{var mb=e.Viewport.Bounds;var ms=FitSpriteSize(mb.Width,mb.Height,state.DisplayWidth,state.DisplayHeight);e.Display.DrawSprite(state.Display,new Point2d(mb.Left+mb.Width*.5,mb.Top+mb.Height*.5),ms.Width,ms.Height);}finally{e.Display.PopDepthWriting();e.Display.PopDepthTesting();}}return;}
        if(same&&state.Display is not null){e.Display.PushDepthTesting(false);e.Display.PushDepthWriting(false);try{var b=e.Viewport.Bounds;e.Display.DrawSprite(state.Display,new Point2d(b.Left+b.Width*.5,b.Top+b.Height*.5),size.Width,size.Height);}finally{e.Display.PopDepthWriting();e.Display.PopDepthTesting();}}
        state.DepthLayer.Draw(e,(float)Math.Max(1,(double)size.Width/state.DepthLayer.Data.Width));
      }catch(Exception ex){status="Depth preview failed; set Preview Settings DC=False to restore legacy display: "+ex.Message;}
    }
	private void DrawTexture(DrawEventArgs e)
	{
		if (PreviewDocumentEnabled && !NebulaViewportPreview.IsActive(e.Viewport.Id) && !base.Hidden && enabled && (object)field != null && states.TryGetValue(e.Viewport.Id, out ViewState value) && value.Display != null)
		{
			ViewportDisplayProfile.Observe(e);
            if(DepthEligible){
                if(value.DepthLayer is not null)return;
                // A progressive image can be ready before its depth layer. Show
                // it only in its own camera; never paste it onto a moved view.
                if(value.LastBgraView!=ViewportStamp.From(ViewportCamera.Read(e.Viewport,value.DisplayWidth,value.DisplayHeight)))return;
            }
			Rectangle bounds = e.Viewport.Bounds;
			Size size = FitSpriteSize(bounds.Width, bounds.Height, value.DisplayWidth, value.DisplayHeight);
			e.Display.DrawSprite(value.Display, new Point2d((double)bounds.Left + (double)bounds.Width * 0.5, (double)bounds.Top + (double)bounds.Height * 0.5), size.Width, size.Height);
		}
	}

	internal static Size FitSpriteSize(int viewportWidth, int viewportHeight, int imageWidth, int imageHeight)
	{
		if (viewportWidth < 1 || viewportHeight < 1 || imageWidth < 1 || imageHeight < 1)
		{
			return Size.Empty;
		}
		double num = Math.Min((double)viewportWidth / (double)imageWidth, (double)viewportHeight / (double)imageHeight);
		return new Size(Math.Max(1, (int)Math.Round((double)imageWidth * num)), Math.Max(1, (int)Math.Round((double)imageHeight * num)));
	}

    // Camera motion may reproject the current scene; a source/settings change may not.
    private static void ClearDisplayedFrame(ViewState state)
    {
        state.Display?.Dispose(); state.Display = null;
        state.Bitmap?.Dispose(); state.Bitmap = null;
        state.DepthLayer?.Dispose(); state.DepthLayer = null; state.DepthKey = null;
        state.Completed = null;
    }

	private void ClearForError(string message)
	{
		error = message;
		indicator = IndicatorState.None;
		foreach (ViewState value in states.Values)
		{
			value.Cancellation?.Cancel();
			value.Display?.Dispose();
			value.Display = null;
			value.DepthLayer?.Dispose();value.DepthLayer=null;value.DepthKey=null;
            value.Bitmap?.Dispose();
			value.Bitmap = null;
			value.Completed = null;
			value.Requested = null;
		}
		RhinoDoc.ActiveDoc?.Views.Redraw();
	}

	public override void RemovedFromDocument(GH_Document document)
	{
		removed = true;
		officialSession?.Dispose(); officialSession = null; officialActive = false;
		progressTimer?.Dispose();progressTimer=null;
		conduit.Enabled = false;
		foreach (ViewState value in states.Values)
		{
			value.Disposed = true;
			value.Cancellation?.Cancel();
			if (!value.Busy)
			{
				value.Engine?.Dispose();
                value.OtherEngine?.Dispose();value.OtherEngine=null;
                value.AboxEngine?.Dispose();value.AboxEngine=null;value.KleinianEngine?.Dispose();value.KleinianEngine=null;
			}
			value.Display?.Dispose();
			value.DepthLayer?.Dispose();value.DepthLayer=null;value.DepthKey=null;
            value.Bitmap?.Dispose();
		}
		states.Clear();
		base.RemovedFromDocument(document);
	}
}




