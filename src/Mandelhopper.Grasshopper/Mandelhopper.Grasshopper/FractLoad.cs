using System;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class FractLoad : RenderDataJobComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

    FractDocument? loaded;
    string currentKey = "";
    bool pendingPath;

    public FractLoad() : base("Fract Load", "Fract Load",
        "Load .fract documents automatically when the path or bundle verification changes. The Load button reloads the same path. Preserves original data; background file parsing does not render or execute expressions.") { }
    public override Guid ComponentGuid => new("b1367a01-871d-4f5c-a177-4e2ba1360002");
    public override GH_Exposure Exposure => GH_Exposure.quinary;
    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddTextParameter("File", "P", ".fract or portable .fract-scene/scene.fract file (absolute, or relative to the .gh file or the package Examples folder). Changing P automatically loads it in the background.", GH_ParamAccess.item, "");
        p.AddBooleanParameter("Load", "L", "Optional momentary button to reload the same path after editing it on disk. Path changes load automatically.", GH_ParamAccess.item, false);
        p.AddBooleanParameter("Verify Bundle", "V", "Verify manifest and all assets when loading a portable bundle. Changing V reloads the selected file.", GH_ParamAccess.item, true);
        p.AddBooleanParameter("Cancel", "X", "Cancel current loading and any pending path change.", GH_ParamAccess.item, false);
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddParameter(new FractParameter(), "Document", "D", "Complete source document for the selected path; no previous-path document emitted while switching.", GH_ParamAccess.item);
        p.AddTextParameter("Status", "S", "Background load state. Same-path manual reload may retain the previous successful document on failure.", GH_ParamAccess.item);
    }
    protected override void SolveInstance(IGH_DataAccess da)
    {
        if (da.Iteration > 0) { AddRuntimeMessage(GH_RuntimeMessageLevel.Error, "One file per Fract Load."); return; }
        string file = ""; bool read = false, verify = true, stop = false;
        if (!PathInput.Get(this, da, 0, ref file) || !da.GetData(1, ref read) || !da.GetData(2, ref verify) || !da.GetData(3, ref stop)) return;
        string key = file + "\n" + verify;
        if (currentKey != key)
        {
            currentKey = key;
            pendingPath = !string.IsNullOrWhiteSpace(file);
            loaded = null;
        }
        if (stop) pendingPath = false;
        object Work(System.Threading.CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            var document = FractStore.Read(file, verify);
            token.ThrowIfCancellationRequested();
            return document;
        }
        void Done(object value)
        {
            // A completed old request must not replace a more recent selection.
            if (key == currentKey && !pendingPath) loaded = (FractDocument)value;
        }
        if (pendingPath && JobStatus != "Working" && !stop)
        {
            pendingPath = false;
            Trigger(false, false, Work, Done);
            Trigger(true, false, Work, Done);
        }
        else Trigger(read, stop, Work, Done);
        if (loaded is not null) da.SetData(0, new FractGoo(loaded));
        da.SetData(1, JobStatus + (pendingPath ? "; waiting to load latest selected path" : ""));
    }
}
