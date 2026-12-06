// SPDX-License-Identifier: GPL-3.0-or-later
// Official Kernel Preview (docs/OFFICIAL_KERNEL_INTEGRATION_PLAN.md, phase 3; docs/OFFICIAL_PARAMETER_TABLE_PLAN.md,
// phases B and E): renders a scene in the active Rhino viewport with the original Mandelbulber 2.34 host code and OpenCL
// kernel (OfficialViewportSession). The scene is either a loaded .fract document (its complete upstream parameter table)
// or a GH-authored Field + Capture Preset (upstream defaults + the components' parameter patches). No Mandelhopper
// engine fallback: a scene without an upstream form is reported.
using System;
using Grasshopper.Kernel;
using Mandelhopper.Backends.OpenCl;
using Mandelhopper.Core;
using Rhino;
using Rhino.Display;

namespace Mandelhopper.Grasshopper;

public sealed class OfficialKernelPreviewComponent : FractTool
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

    readonly Conduit conduit;
    readonly OfficialViewportSession session;
    FractDocument? document;
    OfficialSceneSource? source; // complete parameter table of document, decoded once
    OfficialParameterTable? table;
    bool enabled;
    string status = "⟦Waiting for input‖等待輸入⟧";

    public OfficialKernelPreviewComponent() : base("Official Kernel Preview", "Official Preview",
        "Render a scene in the active Rhino viewport with the original Mandelbulber 2.34 host code and OpenCL kernel: a loaded .fract document (D), " +
        "or a GH-authored Field and Capture Preset (F, S) through their official parameter patches. The viewport camera replaces the scene camera. " +
        "Parallel or shifted viewports are reported, not substituted. No Mandelhopper engine fallback.")
    {
        conduit = new Conduit(this);
        session = new OfficialViewportSession(message =>
        {
            status = message;
            Message = message.Length > 40 ? message[..40] + "…" : message;
            OnDisplayExpired(false);
        })
        {
            // 1.0.0：畫格完成後只重新整理 S（不重新送場景）
            FrameCompleted = () =>
            {
                statusOnly = true;
                OnPingDocument()?.ScheduleSolution(1, _ => { refreshing = true; try { ExpireSolution(false); } finally { refreshing = false; } });
            },
        };
    }

    bool statusOnly, refreshing;

    public override void ExpireSolution(bool recompute)
    {
        if (!refreshing) statusOnly = false;
        base.ExpireSolution(recompute);
    }

    public override Guid ComponentGuid => new("b1367a01-871d-4f5c-a177-4e2ba1360020");

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddParameter(new FractParameter(), "Document", "D", "Loaded/patched official scene (Fract Load / Fract Patch). Takes precedence over F/S.", GH_ParamAccess.item);
        p[0].Optional = true;
        p.AddBooleanParameter("Enabled", "E", "Render in the active viewport.", GH_ParamAccess.item, false);
        p.AddNumberParameter("Scale", "R", "Settled resolution multiplier of the active viewport (0.1..2). Moving frames use half of it with one sample.", GH_ParamAccess.item, 1.0);
        p.AddIntegerParameter("GPU", "G", "0 or -1 = Auto (discrete GPU → integrated GPU); -2 discrete GPU, -3 integrated GPU; 1, 2… pick a GPU by OpenCL Devices index.", GH_ParamAccess.item, -1);
        foreach (var q in AuthoredInputs()) p.AddParameter(q, q.Name, q.NickName, q.Description, GH_ParamAccess.item);
    }

    static IGH_Param[] AuthoredInputs() => new IGH_Param[]
    {
        new FieldParameter { Name = "Field", NickName = "F", Description = "GH-authored Field (used when D is not connected).", Optional = true },
        new CapturePresetParameter { Name = "Capture Preset", NickName = "S", Description = "Capture Preset of the GH-authored scene; Match Display Mode must be False (Rhino display settings have no upstream form).", Optional = true },
    };

    public override bool Read(GH_IO.Serialization.GH_IReader reader)
    {
        bool ok = base.Read(reader);
        if (ok && Params.Input.Count == 4) { foreach (var q in AuthoredInputs()) Params.RegisterInputParam(q); Params.OnParametersChanged(); }
        return ok;
    }

    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddTextParameter("Status", "S", "Engine, frame size, timing and samples of the last frame, or why the scene/camera cannot be rendered.", GH_ParamAccess.item);
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        if (statusOnly) { statusOnly = false; da.SetData(0, status); return; }
        var goo = new FractGoo();
        FractDocument? next = da.GetData(0, ref goo) && goo.IsValid ? goo.Value : null;
        bool on = false; double r = 1; int g = -1;
        da.GetData(1, ref on); da.GetData(2, ref r); da.GetData(3, ref g);
        if (!double.IsFinite(r) || r < 0.1 || r > 2) { AddRuntimeMessage(GH_RuntimeMessageLevel.Error, "⟦Scale must be between 0.1 and 2.‖Scale 必須在 0.1～2 之間。⟧"); on = false; }
        string? problem = null;
        if (next is not null)
        {
            if (!ReferenceEquals(next, document))
            {
                source = null; table = null;
                try { source = new OfficialSceneSource(next); } catch (ArgumentException ex) { problem = ex.Message; }
            }
            if (source is not null && on)
                try { table = OfficialKernelRenderer.Parameters(source); } catch (Exception ex) { problem = "⟦Official decoding failed‖原版解碼失敗⟧: " + ex.Message; table = null; }
        }
        else if (Params.Input.Count > 5)
        {
            source = null;
            var f = new FieldGoo(); var s = new CapturePresetGoo();
            bool hasField = da.GetData(4, ref f) && f.IsValid, hasPreset = da.GetData(5, ref s) && s.IsValid;
            table = hasField && on ? OfficialKernelRenderer.ComposeParameters(f.Value, hasPreset ? s.Value : null, out problem) : null;
        }
        else { source = null; table = null; }
        document = next;
        enabled = on && table is not null;
        if (problem is not null) AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, "⟦Cannot render with the official kernel‖無法用原版 kernel 渲染⟧: " + problem);
        session.SetScene(enabled ? table : null, r, g);
        conduit.Enabled = enabled;
        status = !on ? "⟦Disabled‖未啟用⟧" : problem is not null ? "⟦Cannot render with the official kernel‖無法用原版 kernel 渲染⟧: " + problem : table is null ? "⟦Waiting for Fract Document or Field‖等待 Fract Document 或 Field⟧" : "⟦Waiting for viewport redraw‖等待視窗重繪⟧";
        if (!enabled) Message = "";
        da.SetData(0, status);
        RhinoDoc.ActiveDoc?.Views.Redraw();
    }

    public override void RemovedFromDocument(GH_Document document)
    {
        conduit.Enabled = false; session.Cancel(); session.Clear();
        base.RemovedFromDocument(document);
    }

    public override void DocumentContextChanged(GH_Document document, GH_DocumentContext context)
    {
        if (context is GH_DocumentContext.Close or GH_DocumentContext.Unloaded) { conduit.Enabled = false; session.Cancel(); session.Clear(); }
        else if (context is GH_DocumentContext.Loaded or GH_DocumentContext.Open) conduit.Enabled = enabled;
        base.DocumentContextChanged(document, context);
    }

    sealed class Conduit(OfficialKernelPreviewComponent owner) : DisplayConduit
    {
        protected override void DrawForeground(DrawEventArgs e)
        {
            base.DrawForeground(e);
            if (owner.enabled && !owner.Locked && !owner.Hidden) owner.session.Draw(e);
        }
    }
}
