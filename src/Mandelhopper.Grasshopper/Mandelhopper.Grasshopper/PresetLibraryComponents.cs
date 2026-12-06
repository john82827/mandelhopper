// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;
using Grasshopper.Kernel;
using Mandelhopper.Core;

namespace Mandelhopper.Grasshopper;

public sealed class PresetLibrarySave : RenderDataJobComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

    string saved = "";
    public PresetLibrarySave() : base("Preset Library Save", "Preset Save", "Save Capture Preset settings and all referenced images in a portable, checksummed .render-preset folder. Field/cameras are supplied separately. Existing presets are never overwritten; Save/Cancel buttons. No render or auto-save.") { }
    public override Guid ComponentGuid => new("c5132132-a45e-467e-b6a2-12a22120a001");
    protected override void RegisterInputParams(GH_InputParamManager p) {
        p.AddParameter(new CapturePresetParameter(), "Preset", "S", "Existing Capture Preset to snapshot on Save.", GH_ParamAccess.item); p[0].Optional = true;
        p.AddTextParameter("Library Folder", "D", "Library parent folder (absolute, or relative: next to a saved .gh file, otherwise in Documents\\Mandelhopper; the folder is created only when it saves).", GH_ParamAccess.item, "");
        p.AddTextParameter("Name", "N", "Plain preset name; numbered on conflict.", GH_ParamAccess.item, "MyPreset");
        p.AddTextParameter("Notes", "I", "Optional readable notes, at most 16384 characters.", GH_ParamAccess.item, "");
        p.AddBooleanParameter("Save", "W", "Momentary button. Opening True never writes.", GH_ParamAccess.item, false);
        p.AddBooleanParameter("Cancel", "X", "Cancel copying assets; keeps last completed preset.", GH_ParamAccess.item, false);
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p) { p.AddTextParameter("Preset Folder", "P", "Last completed bundle; can connect to Preset Load.", GH_ParamAccess.item); p.AddTextParameter("Status", "S", "Save job state.", GH_ParamAccess.item); }
    protected override void SolveInstance(IGH_DataAccess da) {
        if (da.Iteration > 0) { AddRuntimeMessage(GH_RuntimeMessageLevel.Error, "One preset per Save component."); return; }
        var goo = new CapturePresetGoo(); string folder = "", name = "MyPreset", notes = ""; bool run = false, stop = false;
        if (!PathInput.Get(this, da, 1, ref folder) || !da.GetData(2, ref name) || !da.GetData(3, ref notes) || !da.GetData(4, ref run) || !da.GetData(5, ref stop)) return;
        if (!da.GetData(0, ref goo) || !goo.IsValid) WaitForInput(run, stop, "Waiting for Capture Preset; then press Save.");
        else {
            InputReady("Save"); CapturePreset snapshot = null; Exception failure = null;
            if (WillStart(run, stop)) try { snapshot = CapturePresetLibrary.Snapshot(goo.Value); } catch (Exception e) { failure = e; }
            Trigger(run, stop, t => { if (failure is not null) throw failure; return CapturePresetLibrary.Save(snapshot, folder, name, notes, t); }, value => saved = (string)value);
        }
        da.SetData(0, saved); da.SetData(1, JobStatus);
    }
}

public sealed class PresetLibraryLoad : RenderDataJobComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

    LoadedCapturePreset loaded;
    public PresetLibraryLoad() : base("Preset Library Load", "Preset Load", "Explicitly load a verified render preset and its bundled images. Produces the existing Capture Preset type; loading does not render, move the camera or modify Preview. Reload after reopening GH. Failure keeps last completed preset.") { }
    public override Guid ComponentGuid => new("c5132132-a45e-467e-b6a2-12a22120a002");
    protected override void RegisterInputParams(GH_InputParamManager p) {
        p.AddTextParameter("Preset Folder", "P", ".render-preset folder from Save or Library Browse (absolute, or relative to the .gh file).", GH_ParamAccess.item, "");
        p.AddBooleanParameter("Load", "L", "Momentary Load button. Opening True never reads files.", GH_ParamAccess.item, false);
        p.AddBooleanParameter("Cancel", "X", "Cancel verification; retains last completed preset.", GH_ParamAccess.item, false);
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p) {
        p.AddParameter(new CapturePresetParameter(), "Preset", "S", "Loaded settings, connected through Preset Source to Batch/Projection/Large Image Capture S. Standalone Capture has separate setting ports.", GH_ParamAccess.item);
        p.AddTextParameter("Status", "S", "Load job state; errors retain last successful output.", GH_ParamAccess.item);
        p.AddTextParameter("Info", "I", "Name, notes, assets and saved setting groups. Image files must remain alongside preset.json.", GH_ParamAccess.item);
    }
    protected override void SolveInstance(IGH_DataAccess da) {
        if (da.Iteration > 0) { AddRuntimeMessage(GH_RuntimeMessageLevel.Error, "Select one preset folder before Load."); return; }
        string folder = ""; bool run = false, stop = false;
        if (!PathInput.Get(this, da, 0, ref folder) || !da.GetData(1, ref run) || !da.GetData(2, ref stop)) return;
        Trigger(run, stop, t => CapturePresetLibrary.Load(folder, t), value => loaded = (LoadedCapturePreset)value);
        if (loaded is not null) {
            da.SetData(0, new CapturePresetGoo(loaded.Preset));
            da.SetData(2, loaded.Entry.Name + "\n" + loaded.Entry.Notes + $"\n{loaded.Entry.Assets} bundled assets\n" +
                "March, background, fog, material/transmission/layers, lighting, AO, environment, auxiliary lights, effects, camera effects, surface texture, coloring; DM=" + loaded.Preset.MatchDisplayMode +
                ".\nField, camera, output dimensions, GPU and viewport display profile are supplied separately. Native Mandelbulber .fract is not this format.");
        }
        da.SetData(1, JobStatus);
    }
}

public sealed class PresetLibraryBrowse : RenderDataJobComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

    PresetLibraryEntry[] entries = Array.Empty<PresetLibraryEntry>();
    public PresetLibraryBrowse() : base("Preset Library Browse", "Preset Library", "Scan one library folder on a button press; choose a preset by index. Only metadata is scanned; Load verifies all asset hashes. No recursive scan or render.") { }
    public override Guid ComponentGuid => new("c5132132-a45e-467e-b6a2-12a22120a003");
    protected override void RegisterInputParams(GH_InputParamManager p) {
        p.AddTextParameter("Library Folder", "D", "Parent folder (absolute, or relative: next to a saved .gh file, otherwise in Documents\\Mandelhopper; the folder is created only when it saves).", GH_ParamAccess.item, "");
        p.AddIntegerParameter("Index", "I", "Zero-based index in sorted folder list; never silently clamped.", GH_ParamAccess.item, 0);
        p.AddBooleanParameter("Scan", "R", "Momentary Scan button; rescan after saving presets.", GH_ParamAccess.item, false);
        p.AddBooleanParameter("Cancel", "X", "Cancel scan.", GH_ParamAccess.item, false);
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p) {
        p.AddTextParameter("Selected Folder", "P", "Connect to Preset Load P.", GH_ParamAccess.item);
        p.AddTextParameter("Entries", "E", "Ordered index, name, asset count and notes.", GH_ParamAccess.list);
        p.AddTextParameter("Status", "S", "Scan status; metadata only, not asset verification.", GH_ParamAccess.item);
    }
    protected override void SolveInstance(IGH_DataAccess da) {
        if (da.Iteration > 0) { AddRuntimeMessage(GH_RuntimeMessageLevel.Error, "One library folder per Browse component."); return; }
        string folder = ""; int index = 0; bool run = false, stop = false;
        if (!PathInput.Get(this, da, 0, ref folder) || !da.GetData(1, ref index) || !da.GetData(2, ref run) || !da.GetData(3, ref stop)) return;
        Trigger(run, stop, t => CapturePresetLibrary.Browse(folder, t), value => entries = (PresetLibraryEntry[])value);
        if (entries.Length > 0) {
            if (index < 0 || index >= entries.Length) AddRuntimeMessage(GH_RuntimeMessageLevel.Error, $"Preset index must be 0..{entries.Length - 1}.");
            else da.SetData(0, entries[index].Folder);
        }
        da.SetDataList(1, entries.Select((x, i) => $"{i}: {x.Name} ({x.Assets} assets) {x.Notes}"));
        da.SetData(2, JobStatus + $"; {entries.Length} entries (metadata only)");
    }
}

public sealed class CapturePresetSource : MandelhopperComponent
{
 protected override System.Drawing.Bitmap Icon => global::Mandelhopper.Orbit.Grasshopper.MandelhopperIcons.For(this)!;

    public CapturePresetSource() : base("Capture Preset Source", "Preset Source", "Choose current connected settings or explicitly loaded settings. Default Current; no rendering or file I/O. Changing this selection changes only consumers of this output.", "Mandelhopper", "05 Render") { }
    public override Guid ComponentGuid => new("c5132132-a45e-467e-b6a2-12a22120a004");
    public override GH_Exposure Exposure => GH_Exposure.tertiary;
    protected override void RegisterInputParams(GH_InputParamManager p) {
        p.AddIntegerParameter("Source", "S", "0 Current, 1 Loaded.", GH_ParamAccess.item, 0);
        p.AddParameter(new CapturePresetParameter(), "Current", "C", "Current Capture Preset settings.", GH_ParamAccess.item); p[1].Optional = true;
        p.AddParameter(new CapturePresetParameter(), "Loaded", "L", "Preset Library Load S.", GH_ParamAccess.item); p[2].Optional = true;
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p) => p.AddParameter(new CapturePresetParameter(), "Preset", "S", "Connect to Batch, Projection or Large Image Capture S.", GH_ParamAccess.item);
    protected override void SolveInstance(IGH_DataAccess da) {
        int source = 0; if (!da.GetData(0, ref source)) return;
        EnumValueListBinder.Populate(Params.Input[0], new (string,int)[] { ("Current", 0), ("Loaded library preset", 1) });
        if (source is not (0 or 1)) { AddRuntimeMessage(GH_RuntimeMessageLevel.Error, "Source must be 0 Current or 1 Loaded."); return; }
        var goo = new CapturePresetGoo();
        if (da.GetData(source + 1, ref goo) && goo.IsValid) da.SetData(0, goo);
        else AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, source == 1 ? "Press Load to read a library preset first." : "Connect current Capture Preset.");
    }
}
