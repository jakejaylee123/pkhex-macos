using AppKit;
using CoreGraphics;
using Foundation;

namespace PKHeXMac.UI;

/// <summary>Grouped glass source-list sidebar: a "General" group and a "Boxes" group.</summary>
public sealed class SidebarViewController : NSViewController
{
    private readonly EditorState _state;
    private NSTableView _table = null!;
    private readonly List<Row> _rows = [];

    private abstract record Row;
    private sealed record Header(string Title) : Row;
    private sealed record Item(string Title, string Symbol, NavSection Section, int Box) : Row;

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
            FloatsGroupRows = false,
        };
        _table.AddColumn(new NSTableColumn("main") { Editable = false });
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
        _rows.Clear();
        if (_state.HasSave)
        {
            _rows.Add(new Header("General"));
            _rows.Add(new Item("Trainer", "person.crop.circle", NavSection.Trainer, 0));
            _rows.Add(new Item("Party", "shippingbox", NavSection.Party, 0));
            if (_state.SupportsItems)
                _rows.Add(new Item("Items", "bag", NavSection.Items, 0));
            if (_state.ShowMysteryGifts)
                _rows.Add(new Item("Mystery Gifts", "gift", NavSection.MysteryGifts, 0));
            if (_state.SupportsEventFlags)
                _rows.Add(new Item("Event Flags", "flag", NavSection.EventFlags, 0));

            _rows.Add(new Header("Boxes"));
            for (int i = 0; i < _state.BoxCount; i++)
                _rows.Add(new Item(_state.BoxName(i), "tray.full", NavSection.Box, i));
        }
        _table?.ReloadData();
        SelectCurrent();
    }

    private void SelectCurrent()
    {
        for (int i = 0; i < _rows.Count; i++)
        {
            if (_rows[i] is Item e && e.Section == _state.Section && (e.Section != NavSection.Box || e.Box == _state.BoxIndex))
            {
                _table.SelectRow(i, false);
                return;
            }
        }
    }

    private void HandleSelection(nint row)
    {
        if (row >= 0 && row < _rows.Count && _rows[(int)row] is Item e)
            _state.Navigate(e.Section, e.Box);
    }

    private sealed class DataSource(SidebarViewController vc) : NSTableViewDataSource
    {
        public override nint GetRowCount(NSTableView tableView) => vc._rows.Count;
    }

    private sealed class Delegate(SidebarViewController vc) : NSTableViewDelegate
    {
        public override bool IsGroupRow(NSTableView tableView, nint row) => vc._rows[(int)row] is Header;

        public override bool ShouldSelectRow(NSTableView tableView, nint row) => vc._rows[(int)row] is Item;

        public override NSView GetViewForItem(NSTableView tableView, NSTableColumn tableColumn, nint row)
        {
            if (vc._rows[(int)row] is Header h)
            {
                const string hid = "header";
                var hcell = (NSTableCellView?)tableView.MakeView(hid, this);
                if (hcell is null)
                {
                    var ht = new NSTextField
                    {
                        Bordered = false,
                        DrawsBackground = false,
                        Editable = false,
                        Selectable = false,
                        Font = NSFont.SystemFontOfSize(11, NSFontWeight.Semibold),
                        TextColor = NSColor.SecondaryLabel,
                        TranslatesAutoresizingMaskIntoConstraints = false,
                    };
                    hcell = new NSTableCellView { Identifier = hid, TextField = ht };
                    hcell.AddSubview(ht);
                    NSLayoutConstraint.ActivateConstraints(
                    [
                        ht.LeadingAnchor.ConstraintEqualTo(hcell.LeadingAnchor, 4),
                        ht.BottomAnchor.ConstraintEqualTo(hcell.BottomAnchor, -2),
                    ]);
                }
                hcell.TextField!.StringValue = h.Title;
                return hcell;
            }

            var item = (Item)vc._rows[(int)row];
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
            cell.TextField!.StringValue = item.Title;
            cell.ImageView!.Image = NSImage.GetSystemSymbol(item.Symbol, null);
            return cell;
        }

        public override void SelectionDidChange(NSNotification notification)
            => vc.HandleSelection(vc._table.SelectedRow);
    }
}
