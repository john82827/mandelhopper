using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Grasshopper.GUI;
using Grasshopper.GUI.Canvas;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Special;

namespace Mandelhopper.Grasshopper;

/// <summary>Keep native Value List data/serialization, replacing only large dropdown construction.</summary>
internal sealed class FractSearchListAttributes : GH_ValueListAttributes
{
    const int Threshold = 96;
    readonly IGH_Attributes original;
    string? section;
    FractSearchListAttributes(GH_ValueList owner, IGH_Attributes original) : base(owner) { this.original = original; }

    internal static bool Expected(GH_ValueList list)
    {
        if (list.Attributes is FractSearchListAttributes) return list.ListItems.Count >= Threshold;
        return list.ListItems.Count < Threshold || list.Attributes?.GetType() != typeof(GH_ValueListAttributes);
    }

    internal static void Attach(GH_ValueList list,string context)
    {
        if (list.Attributes is null) list.CreateAttributes();
        if (list.ListItems.Count >= Threshold && list.Attributes.GetType() == typeof(GH_ValueListAttributes))
        {
            var previous = list.Attributes;
            list.Attributes = new FractSearchListAttributes(list, previous) { Pivot = previous.Pivot, Selected = previous.Selected };
            list.Attributes.ExpireLayout();
        }
        else if (list.ListItems.Count < Threshold && list.Attributes is FractSearchListAttributes fast)
        {
            fast.original.Pivot = fast.Pivot; fast.original.Selected = fast.Selected;
            list.Attributes = fast.original;
            list.Attributes.ExpireLayout();
        }
        if(list.Attributes is FractSearchListAttributes active)active.section=context.StartsWith("keys/",StringComparison.Ordinal)?context[5..]:null;
    }

    public override GH_ObjectResponse RespondToMouseDown(GH_Canvas sender, GH_CanvasMouseEvent e)
    {
        if (e.Button != MouseButtons.Left || Owner.ListMode != GH_ValueListMode.DropDown ||
            Owner.FirstSelectedItem?.BoxRight.Contains(e.CanvasLocation) != true)
            return base.RespondToMouseDown(sender, e);

        new FractSearchPopupSession(Owner,section).Show(sender, e.ControlLocation);
        return GH_ObjectResponse.Handled;
    }
}

internal sealed class FractSearchPicker : UserControl
{
    sealed record Row(int Index, string Label, string Search) { public override string ToString() => Label; }
    readonly GH_ValueListItem[] items;
    readonly Row[] rows;
    readonly TextBox search;
    readonly ListBox results;
    readonly TreeView branches;
    readonly Label count;
    sealed class Branch
    {
        public readonly System.Collections.Generic.SortedDictionary<string, Branch> Children = new(StringComparer.Ordinal);
        public readonly System.Collections.Generic.List<int> Indices = new();
    }
    readonly Branch root = new();
    static readonly object Placeholder = new();
    internal event Action<int>? SelectRequested;
    internal event Action? CloseRequested;

    internal FractSearchPicker(GH_ValueList list):this(list,"main_parameters"){}
    internal FractSearchPicker(GH_ValueList list,string? section)
    {
        items = list.ListItems.ToArray();
        rows = items.Select((x, i) => new Row(i, x.Name, x.Name + " " + x.Expression)).ToArray();
        Size = new Size(600, 420); Padding = new Padding(8); BackColor = SystemColors.Window;
        search = new TextBox { Dock = DockStyle.Top, PlaceholderText = "Search parameter name…", Margin = new Padding(0, 0, 0, 6) };
        count = new Label { Dock = DockStyle.Top, Height = 28, TextAlign = ContentAlignment.MiddleLeft };
        var help = new Label { Dock = DockStyle.Bottom, Height = 25, Text = "Click or Enter to select · Escape to close", TextAlign = ContentAlignment.MiddleLeft };
        results = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, SelectionMode = SelectionMode.One, HorizontalScrollbar = true };
        branches = new TreeView { Dock = DockStyle.Fill, HideSelection = false, ShowNodeToolTips = true };
        foreach (var row in rows)
        {
            var node = root;
            foreach (string segment in FractParameterGrouping.Path(section,row.Label).Append(row.Label))
            {
                if (!node.Children.TryGetValue(segment, out var child)) node.Children[segment] = child = new();
                node = child;
            }
            node.Indices.Add(row.Index);
        }
        AddBranches(branches.Nodes, root);
        branches.BeforeExpand += (_, e) =>
        {
            if (e.Node.Tag is Branch node && e.Node.Nodes.Count == 1 && e.Node.Nodes[0].Tag == Placeholder)
            { e.Node.Nodes.Clear(); AddBranches(e.Node.Nodes, node); }
        };
        branches.NodeMouseClick += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            if (e.Node.Tag is Row row) SelectRequested?.Invoke(row.Index);
            else if ((branches.HitTest(e.Location).Location & TreeViewHitTestLocations.PlusMinus) == 0) e.Node.Expand();
        };
        Controls.Add(results); Controls.Add(branches); Controls.Add(help); Controls.Add(count); Controls.Add(search);
        search.TextChanged += (_, _) => Filter();
        search.KeyDown += Key;
        results.KeyDown += Key;
        branches.KeyDown += Key;
        results.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left && results.IndexFromPoint(e.Location) >= 0) Commit(); };
        Filter();
    }

    void AddBranches(TreeNodeCollection target, Branch parent)
    {
        foreach (int index in parent.Indices)
        {
            var row = rows[index];
            target.Add(new TreeNode("Use value: " + row.Label + (parent.Indices.Count > 1 ? " = " + items[index].Expression : "")) { Tag = row, ToolTipText = row.Label });
        }
        foreach (var pair in parent.Children)
        {
            string label = pair.Key.Length == 0 ? "[empty segment]" : pair.Key;
            var node = pair.Value;
            while (node.Indices.Count == 0 && node.Children.Count == 1 && node.Children.First().Value.Indices.Count == 0)
            { var next = node.Children.First(); label += " / " + next.Key; node = next.Value; }
            var display = new TreeNode(label);
            if (node.Children.Count > 0 || node.Indices.Count > 1) { display.Tag = node; display.Nodes.Add(new TreeNode("…") { Tag = Placeholder }); }
            else { display.Tag = rows[node.Indices[0]]; display.ToolTipText = rows[node.Indices[0]].Label; }
            target.Add(display);
        }
    }

    void Filter()
    {
        string[] tokens = search.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        bool browsing = tokens.Length == 0;
        branches.Visible = browsing; results.Visible = !browsing;
        if (browsing) { count.Text = $"Browse {root.Children.Count} groups / {items.Length} choices"; return; }
        var visible = rows.Where(row => tokens.All(token => row.Search.Contains(token, StringComparison.OrdinalIgnoreCase))).ToArray();
        results.BeginUpdate();
        try { results.Items.Clear(); results.Items.AddRange(visible); if (visible.Length > 0) results.SelectedIndex = 0; }
        finally { results.EndUpdate(); }
        count.Text = $"{visible.Length} / {items.Length} choices";
    }
    void Key(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) { e.Handled = true; e.SuppressKeyPress = true; CloseRequested?.Invoke(); }
        else if (e.KeyCode == Keys.Enter) { e.Handled = true; e.SuppressKeyPress = true; Commit(); }
        else if (e.KeyCode == Keys.Down && sender == search) { e.Handled = true; if (search.Text.Length == 0) branches.Focus(); else results.Focus(); }
    }
    void Commit()
    {
        if (search.Text.Trim().Length == 0)
        { if (branches.SelectedNode?.Tag is Row branchRow) SelectRequested?.Invoke(branchRow.Index); else branches.SelectedNode?.Expand(); }
        else if (results.SelectedItem is Row row) SelectRequested?.Invoke(row.Index);
    }
    internal GH_ValueListItem? ItemAt(int index) => index >= 0 && index < items.Length ? items[index] : null;
    internal void FocusSearch() => search.Focus();
}
