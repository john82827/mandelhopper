using System;
using System.Linq;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class FractExampleCatalog : RenderDataJobComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

    FractCatalogSnapshot? snapshot;
    string currentPath = "";
    bool pendingPath;

    public FractExampleCatalog() : base("Fract Example Catalog", "Fract Catalog",
        "Automatically load a saved/changed catalog path in the background. A different Core revalidates native import readiness without rendering. Load manually refreshes the same path.") { }
    public override Guid ComponentGuid => new("b3047a01-871d-4f5c-a177-4e2ba3040001");
    public override GH_Exposure Exposure => GH_Exposure.quinary;

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddTextParameter("Catalog JSON", "P", "catalog.json (absolute, or relative; catalog.json alone finds the package Examples catalog). A saved nonempty path and path changes load automatically in the background.", GH_ParamAccess.item, "");
        p.AddBooleanParameter("Load", "L", "Optional momentary button to reload/revalidate the same catalog path. Opening GH and changing P load automatically.", GH_ParamAccess.item, false);
        p.AddIntegerParameter("Filter", "F", "0 All; 1 Ready; 2 Blocked. Connect a Value List to switch.", GH_ParamAccess.item, 0);
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddTextParameter("Paths", "P", "Full .fract paths, aligned to Names and Reasons. Connect through List Item to Fract Load.", GH_ParamAccess.list);
        p.AddTextParameter("Names", "N", "Original example indices and names.", GH_ParamAccess.list);
        p.AddTextParameter("Reasons", "R", "READY or current blocking roots; deferred cascades counted separately.", GH_ParamAccess.list);
        p.AddTextParameter("Status", "S", "Background verification state, current Core refresh and selected counts.", GH_ParamAccess.item);
    }
    protected override void SolveInstance(IGH_DataAccess da)
    {
        if (da.Iteration > 0) { AddRuntimeMessage(GH_RuntimeMessageLevel.Error, "One catalog per component."); return; }
        EnumValueListBinder.Populate(Params.Input[2], new (string, int)[] { ("All", 0), ("Ready", 1), ("Blocked", 2) });
        string path = ""; bool load = false; int filter = 0;
        if (!PathInput.Get(this, da, 0, ref path) || !da.GetData(1, ref load) || !da.GetData(2, ref filter)) return;
        if (currentPath != path)
        {
            currentPath = path; snapshot = null;
            pendingPath = !string.IsNullOrWhiteSpace(path);
        }
        if (filter is < 0 or > 2) { AddRuntimeMessage(GH_RuntimeMessageLevel.Error, "Filter must be 0 All, 1 Ready or 2 Blocked."); return; }
        bool automatic = pendingPath && JobStatus != "Working";
        if (automatic || WillStart(load, false)) snapshot = null;
        object Work(System.Threading.CancellationToken token) => FractCoverageCatalog.Read(path, token);
        void Done(object result)
        {
            if (currentPath == path && !pendingPath) snapshot = (FractCatalogSnapshot)result;
        }
        if (automatic)
        {
            pendingPath = false;
            Trigger(false, false, Work, Done);
            Trigger(true, false, Work, Done);
        }
        else Trigger(load, false, Work, Done);
        if (snapshot is null)
        {
            da.SetData(3, JobStatus == "Working"
                ? "Verifying source hashes and current Core import readiness in background; no rendering."
                : JobStatus == "Failed" ? "Catalog load failed; no stale lists emitted. Press Load after correcting the path/source."
                : pendingPath ? "Waiting to load latest selected catalog path."
                : "Choose a catalog path to load automatically; Load revalidates the same path.");
            return;
        }
        var entries = snapshot.Select(filter);
        da.SetDataList(0, entries.Select(x => x.Path));
        da.SetDataList(1, entries.Select(x => $"{x.Index} | {x.Name}"));
        da.SetDataList(2, entries.Select(x => x.Ready ? ((x.MissingImageWarnings?.Length??0)>0?"READY / MISSING IMAGE FALLBACK: "+string.Join("; ",x.MissingImageWarnings):"READY") : string.Join("; ", x.PrimaryRoots) + $"; deferred {x.DeferredCount}"));
        da.SetData(3, $"{(snapshot.RevalidatedForCurrentCore ? "Revalidated with current Core" : "Verified catalog")}: {snapshot.Entries.Length} total; {snapshot.Entries.Count(x => x.Ready)} ready; {entries.Length} selected; filter {filter}. Refresh after source changes.");
    }
}
