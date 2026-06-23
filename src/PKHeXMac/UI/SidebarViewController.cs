using AppKit;
using CoreGraphics;
using Foundation;

namespace PKHeXMac.UI;

/// <summary>Glass source-list sidebar: Trainer, Party, and one row per box.</summary>
public sealed class SidebarViewController : NSViewController
{
    private readonly EditorState _state;
    private NSTableView _table = null!;
    private readonly List<Entry> _entries = [];

    private readonly record struct Entry(string Title, string Symbol, NavSection Section, int Box);

    public SidebarViewController(EditorState state)
    {
        _state = state;
        _state.SaveLoaded += Rebuild;
    }

    public override void LoadView()
    {
        _table = new NSTableView
        {
            Style = NSTableViewStyle.SourceList,
            HeaderView = null,
            AllowsEmptySelection = false,
            RowHeight = 28,
        };
        var col = new NSTableColumn("main") { Editable = false };
        _table.AddColumn(col);
        _table.DataSource = new DataSource(this);
        _table.Delegate = new Delegate(this);

        var scroll = new NSScrollView
        {
            DocumentView = _table,
            HasVerticalScroller = true,
            DrawsBackground = false,
            TranslatesAutoresizingMaskIntoConstraints = false,
        };

        var root = new NSView { TranslatesAutoresizingMaskIntoConstraints = false };
        root.AddSubview(scroll);
        Theme.Fill(scroll, root);
        View = root;
        Rebuild();
    }

    private void Rebuild()
    {
        _entries.Clear();
        if (_state.HasSave)
        {
            _entries.Add(new Entry("Trainer", "person.crop.circle", NavSection.Trainer, 0));
            _entries.Add(new Entry("Party", "shippingbox", NavSection.Party, 0));
            for (int i = 0; i < _state.BoxCount; i++)
                _entries.Add(new Entry(_state.BoxName(i), "tray.full", NavSection.Box, i));
        }
        _table?.ReloadData();
        SelectCurrent();
    }

    private void SelectCurrent()
    {
        if (_entries.Count == 0)
            return;
        int target = _state.Section switch
        {
            NavSection.Trainer => 0,
            NavSection.Party => 1,
            _ => 2 + _state.BoxIndex,
        };
        target = Math.Clamp(target, 0, _entries.Count - 1);
        _table.SelectRow(target, false);
    }

    private void HandleSelection(nint row)
    {
        if (row < 0 || row >= _entries.Count)
            return;
        var e = _entries[(int)row];
        _state.Navigate(e.Section, e.Box);
    }

    private sealed class DataSource(SidebarViewController vc) : NSTableViewDataSource
    {
        public override nint GetRowCount(NSTableView tableView) => vc._entries.Count;
    }

    private sealed class Delegate(SidebarViewController vc) : NSTableViewDelegate
    {
        public override NSView GetViewForItem(NSTableView tableView, NSTableColumn tableColumn, nint row)
        {
            const string id = "cell";
            var cell = (NSTableCellView?)tableView.MakeView(id, this);
            if (cell is null)
            {
                var text = new NSTextField
                {
                    Bordered = false,
                    DrawsBackground = false,
                    Editable = false,
                    Selectable = false,
                    TranslatesAutoresizingMaskIntoConstraints = false,
                };
                var image = new NSImageView { TranslatesAutoresizingMaskIntoConstraints = false };
                cell = new NSTableCellView { Identifier = id, TextField = text, ImageView = image };
                cell.AddSubview(image);
                cell.AddSubview(text);
                NSLayoutConstraint.ActivateConstraints(
                [
                    image.LeadingAnchor.ConstraintEqualTo(cell.LeadingAnchor, 4),
                    image.CenterYAnchor.ConstraintEqualTo(cell.CenterYAnchor),
                    image.WidthAnchor.ConstraintEqualTo(18),
                    text.LeadingAnchor.ConstraintEqualTo(image.TrailingAnchor, 8),
                    text.TrailingAnchor.ConstraintEqualTo(cell.TrailingAnchor, -4),
                    text.CenterYAnchor.ConstraintEqualTo(cell.CenterYAnchor),
                ]);
            }

            var e = vc._entries[(int)row];
            cell.TextField!.StringValue = e.Title;
            cell.ImageView!.Image = NSImage.GetSystemSymbol(e.Symbol, null);
            return cell;
        }

        public override void SelectionDidChange(NSNotification notification)
            => vc.HandleSelection(vc._table.SelectedRow);
    }
}
