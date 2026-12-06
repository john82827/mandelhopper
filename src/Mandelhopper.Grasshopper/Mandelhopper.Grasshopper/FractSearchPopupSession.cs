using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Special;
using Grasshopper.GUI.Canvas;

namespace Mandelhopper.Grasshopper;

/// <summary>Keep controls alive until WinForms has unwound its native menu filter.</summary>
internal sealed class FractSearchPopupSession
{
    readonly GH_ValueList owner;
    readonly GH_Document? document;
    Control? anchor;
    GH_ValueListItem? selection;
    bool closing, cleanupQueued;
    internal ToolStripDropDown Popup { get; }
    internal FractSearchPicker Picker { get; }

    internal FractSearchPopupSession(GH_ValueList owner):this(owner,"main_parameters"){}
    internal FractSearchPopupSession(GH_ValueList owner,string? section)
    {
        this.owner = owner;
        document = owner.OnPingDocument();
        Popup = new ToolStripDropDown { AutoClose = true, Padding = Padding.Empty };
        Picker = new FractSearchPicker(owner,section);
        Popup.Items.Add(new ToolStripControlHost(Picker)
        {
            AutoSize = false, Size = Picker.Size, Padding = Padding.Empty, Margin = Padding.Empty
        });
        Picker.SelectRequested += index =>
        {
            if (closing || Popup.IsDisposed) return;
            selection = Picker.ItemAt(index);
            Popup.Close(ToolStripDropDownCloseReason.ItemClicked);
        };
        Picker.CloseRequested += () =>
        {
            if (!closing && !Popup.IsDisposed) Popup.Close(ToolStripDropDownCloseReason.Keyboard);
        };
        Popup.Opened += (_, _) => Picker.FocusSearch();
        Popup.Closed += (_, _) => { closing = true; QueueCleanup(); };
    }

    internal void Show(Control parent, Point location)
    {
        anchor = parent;
        if (parent.IsDisposed || parent.Disposing) { closing = true; QueueCleanup(); return; }
        Popup.Show(parent, location);
    }

    void QueueCleanup()
    {
        if (cleanupQueued) return;
        cleanupQueued = true;
        // Closed is raised from SetVisibleCore while the native menu filter
        // still needs the dropdown handle. Dispose only on a later UI message.
        var timer = new Timer { Interval = 1 };
        timer.Tick += (_, _) =>
        {
            timer.Stop(); timer.Dispose();
            Popup.Dispose();
            if (selection is not null && anchor?.IsDisposed != true && anchor?.Disposing != true
                && (anchor is not GH_Canvas canvas || canvas.Document == document))
                QueueSelection(owner, document, selection);
        };
        timer.Start();
    }

    static void QueueSelection(GH_ValueList list, GH_Document? expectedDocument, GH_ValueListItem item)
    {
        if (list.OnPingDocument() != expectedDocument || expectedDocument is not null && expectedDocument.FindObject(list.InstanceGuid, false) != list) return;
        bool Apply()
        {
            if (list.OnPingDocument() != expectedDocument || !list.ListItems.Contains(item)) return false;
            if (item.Selected && list.ListItems.Count(x => x.Selected) == 1) return false;
            list.RecordUndoEvent("Select: " + item.Name);
            foreach (var entry in list.ListItems) entry.Selected = ReferenceEquals(entry, item);
            list.ExpireSolution(false);
            return true;
        }
        if (expectedDocument?.SolutionState == GH_ProcessStep.Process)
            expectedDocument.ScheduleSolution(1, _ => Apply());
        else if (Apply() && expectedDocument?.Enabled == true)
            expectedDocument.ScheduleSolution(1, _ => { });
    }
}
