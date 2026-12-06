using System;
using System.Windows.Forms;
using Grasshopper.Kernel;
using GH_IO.Serialization;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

/// <summary>Compact viewport renderer driven by the same Capture Preset as batch rendering.</summary>
public sealed class RayMarchPresetPreview : RayMarchPreview
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

    bool lockPresetDistance;
    public RayMarchPresetPreview() : base(true) { }
    public override Guid ComponentGuid => new("41b03f08-21da-45a5-bd0c-619885128c81");
    public override GH_Exposure Exposure => GH_Exposure.primary;

    protected override PreviewQuality ResolvePreviewQuality(RenderControls controls, double viewportDistance)
        => controls.ResolveViewportPreview(viewportDistance, lockPresetDistance);

    protected override string PreviewRangeStatus(RenderControls controls, PreviewQuality quality)
        => controls.Distance <= 0 ? "" : lockPresetDistance
            ? "; preset distance locked"
            : quality.MaximumDistance > controls.Distance
                ? $"; viewport range extended (preset {controls.Distance:0.###})"
                : "; viewport range (preset minimum)";

    protected override void AppendAdditionalComponentMenuItems(ToolStripDropDown menu)
    {
        base.AppendAdditionalComponentMenuItems(menu);
        Menu_AppendSeparator(menu);
        var item = Menu_AppendItem(menu, "Lock Preset Ray Distance", (_, _) =>
        {
            RecordUndoEvent("Lock Preset Ray Distance");
            lockPresetDistance = !lockPresetDistance;
            ExpireSolution(true);
        }, true, lockPresetDistance);
        item.ToolTipText = "Off: extend the preset ray distance to the live viewport range while navigating. On: keep its fixed ray horizon, which may clip the field when the camera moves away. Capture always uses the stored preset distance.";
    }

    public override bool Write(GH_IWriter writer)
    {
        writer.SetBoolean("LockPresetRayDistance", lockPresetDistance);
        return base.Write(writer);
    }

    public override bool Read(GH_IReader reader)
    {
        lockPresetDistance = reader.ItemExists("LockPresetRayDistance") && reader.GetBoolean("LockPresetRayDistance");
        bool ok = base.Read(reader);
        if (ok && Params.Input.Count == 6) { Params.RegisterInputParam(EngineInput()); Params.OnParametersChanged(); }
        if (ok && Params.Input.Count == 7) { Params.RegisterInputParam(NebulaInput()); Params.OnParametersChanged(); }
        return ok;
    }
}

/// <summary>Compact still renderer driven by the same Capture Preset as batch rendering.</summary>
public sealed class RayMarchPresetCapture : RayMarchCapture
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

    public RayMarchPresetCapture() : base(true) { }
    public override Guid ComponentGuid => new("74d82443-c87a-4aa5-a727-b62155ed781d");
    public override GH_Exposure Exposure => GH_Exposure.primary;

    public override bool Read(GH_IReader reader)
    {
        bool ok = base.Read(reader);
        if (ok && Params.Input.Count == 9) { Params.RegisterInputParam(RayMarchPreview.EngineInput()); Params.OnParametersChanged(); }
        return ok;
    }
}
