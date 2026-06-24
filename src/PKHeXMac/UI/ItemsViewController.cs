using AppKit;
using CoreGraphics;
using Foundation;
using PKHeX.Core;

namespace PKHeXMac.UI;

/// <summary>
/// Center pane for the "Items" sidebar item: a pouch list on the left and, on the right, an
/// editor for the selected pouch (change/add/remove items and edit their counts). Edits are
/// written back to the save via <see cref="PlayerBag.CopyTo(SaveFile)"/>.
/// </summary>
public sealed class ItemsViewController : NSViewController
{
    private readonly EditorState _state;
    private PlayerBag? _bag;
    private NSTableView _pouchTable = null!;
    private NSView _detailHost = null!;
    private int _pouchIndex;

    public ItemsViewController(EditorState state)
    {
        _state = state;
        _state.SaveLoaded += Reload;
    }

    public override void LoadView()
    {
        _pouchTable = new NSTableView
        {
            Style = NSTableViewStyle.Inset,
            HeaderView = null,
            AllowsEmptySelection = false,
            RowHeight = 30,
        };
        _pouchTable.AddColumn(new NSTableColumn("pouch") { Editable = false });
        _pouchTable.DataSource = new PouchSource(this);
        _pouchTable.Delegate = new PouchDelegate(this);

        var listScroll = new NSScrollView
        {
            DocumentView = _pouchTable,
            HasVerticalScroller = true,
            DrawsBackground = false,
            TranslatesAutoresizingMaskIntoConstraints = false,
        };

        var divider = new NSBox { BoxType = NSBoxType.NSBoxSeparator, TranslatesAutoresizingMaskIntoConstraints = false };
        _detailHost = new NSView { TranslatesAutoresizingMaskIntoConstraints = false };

        var root = new NSView { TranslatesAutoresizingMaskIntoConstraints = false };
        root.AddSubview(listScroll);
        root.AddSubview(divider);
        root.AddSubview(_detailHost);
        NSLayoutConstraint.ActivateConstraints(
        [
            listScroll.TopAnchor.ConstraintEqualTo(root.SafeAreaLayoutGuide.TopAnchor),
            listScroll.LeadingAnchor.ConstraintEqualTo(root.LeadingAnchor),
            listScroll.BottomAnchor.ConstraintEqualTo(root.BottomAnchor),
            listScroll.WidthAnchor.ConstraintEqualTo(240),

            divider.LeadingAnchor.ConstraintEqualTo(listScroll.TrailingAnchor),
            divider.TopAnchor.ConstraintEqualTo(root.SafeAreaLayoutGuide.TopAnchor),
            divider.BottomAnchor.ConstraintEqualTo(root.BottomAnchor),
            divider.WidthAnchor.ConstraintEqualTo(1),

            _detailHost.LeadingAnchor.ConstraintEqualTo(divider.TrailingAnchor),
            _detailHost.TrailingAnchor.ConstraintEqualTo(root.TrailingAnchor),
            _detailHost.TopAnchor.ConstraintEqualTo(root.TopAnchor),
            _detailHost.BottomAnchor.ConstraintEqualTo(root.BottomAnchor),
        ]);

        View = root;
        Reload();
    }

    private IReadOnlyList<InventoryPouch> Pouches => _bag?.Pouches ?? [];

    private void Reload()
    {
        if (!ViewLoaded)
            return;
        _bag = _state.Save?.Inventory;
        _pouchIndex = 0;
        _pouchTable.ReloadData();
        if (Pouches.Count > 0)
        {
            _pouchTable.SelectRow(0, false);
            ShowPouch(0);
        }
        else
        {
            ShowPouch(-1);
        }
    }

    private void Persist()
    {
        if (_bag is { } bag && _state.Save is { } sav)
        {
            bag.CopyTo(sav);
            _state.MarkDirty();
        }
    }

    private void ShowPouch(int index)
    {
        foreach (var v in _detailHost.Subviews)
            v.RemoveFromSuperview();

        if (index < 0 || index >= Pouches.Count)
            return;

        _pouchIndex = index;
        var pouch = Pouches[index];

        // Legal-item dropdown options for this pouch (cached per rebuild).
        var options = new List<ComboItem> { new("(none)", 0) };
        var legal = pouch.GetAllItems();
        for (int i = 0; i < legal.Length; i++)
            options.Add(new ComboItem(Db.Item(legal[i]), legal[i]));

        var rows = new List<NSView>();
        for (int slot = 0; slot < pouch.Items.Length; slot++)
        {
            if (pouch.Items[slot].Index != 0)
                rows.Add(ItemRow(pouch, slot, options));
        }
        rows.Add(AddRow(pouch, options));
        var card = Settings.Card(rows.ToArray());

        var actions = Theme.HStack(10);
        actions.AddArrangedSubview(GlassButton("Max counts", () => { foreach (var it in pouch.Items) if (it.Index != 0) it.Count = pouch.MaxCount; Persist(); ShowPouch(_pouchIndex); }));
        actions.AddArrangedSubview(GlassButton("Remove all", () => { pouch.RemoveAll(); Persist(); ShowPouch(_pouchIndex); RefreshPouchList(); }));

        var page = new NSStackView
        {
            Orientation = NSUserInterfaceLayoutOrientation.Vertical,
            Alignment = NSLayoutAttribute.Leading,
            Spacing = 14,
            TranslatesAutoresizingMaskIntoConstraints = false,
        };
        page.AddArrangedSubview(actions);
        page.AddArrangedSubview(card);
        card.LeadingAnchor.ConstraintEqualTo(page.LeadingAnchor).Active = true;
        card.TrailingAnchor.ConstraintEqualTo(page.TrailingAnchor).Active = true;

        var scrollRoot = Chrome.ScrollPage(PouchName(pouch.Type), page);
        _detailHost.AddSubview(scrollRoot);
        Theme.Fill(scrollRoot, _detailHost);
    }

    private NSView ItemRow(InventoryPouch pouch, int slot, IReadOnlyList<ComboItem> options)
    {
        var combo = new ComboField(options) { SelectedId = pouch.Items[slot].Index };
        var count = Theme.IntField(pouch.Items[slot].Count, 0, Math.Max(1, pouch.MaxCount), 72);

        combo.SelectionChanged += (_, _) => ChangeItem(pouch, slot, combo.SelectedId);
        combo.Changed += (_, _) => ChangeItem(pouch, slot, combo.SelectedId);
        count.Changed += (_, _) =>
        {
            pouch.Items[slot].Count = Math.Clamp(count.IntValue, 0, pouch.MaxCount);
            Persist();
            RefreshPouchList();
        };

        var remove = NSButton.CreateButton(NSImage.GetSystemSymbol("xmark.circle.fill", "Remove")!, () =>
        {
            pouch.Items[slot].Index = 0;
            pouch.Items[slot].Count = 0;
            Persist();
            ShowPouch(_pouchIndex);
            RefreshPouchList();
        });
        remove.Bordered = false;
        remove.TranslatesAutoresizingMaskIntoConstraints = false;

        return Row(combo, count, remove);
    }

    private NSView AddRow(InventoryPouch pouch, IReadOnlyList<ComboItem> options)
    {
        var combo = new ComboField(options);
        var add = NSButton.CreateButton("Add", () =>
        {
            var id = combo.SelectedId;
            if (id <= 0)
                return;
            var slot = pouch.FindIndexFirstEmptySlot();
            if (slot < 0)
                return;
            pouch.Items[slot].Index = id;
            pouch.Items[slot].Count = Math.Max(1, pouch.Items[slot].Count);
            Persist();
            ShowPouch(_pouchIndex);
            RefreshPouchList();
        });
        add.BezelStyle = NSBezelStyle.Glass;
        add.TranslatesAutoresizingMaskIntoConstraints = false;
        return Row(combo, null, add);
    }

    // A row laid out as [ combo (grows) | (count) | trailing control ].
    private static NSView Row(NSView combo, NSView? count, NSView trailing)
    {
        var row = new NSView { TranslatesAutoresizingMaskIntoConstraints = false };
        row.AddSubview(combo);
        row.AddSubview(trailing);
        var cons = new List<NSLayoutConstraint>
        {
            row.HeightAnchor.ConstraintGreaterThanOrEqualTo(46),
            combo.LeadingAnchor.ConstraintEqualTo(row.LeadingAnchor, 16),
            combo.CenterYAnchor.ConstraintEqualTo(row.CenterYAnchor),
            trailing.TrailingAnchor.ConstraintEqualTo(row.TrailingAnchor, -14),
            trailing.CenterYAnchor.ConstraintEqualTo(row.CenterYAnchor),
        };
        if (count is not null)
        {
            row.AddSubview(count);
            cons.Add(count.TrailingAnchor.ConstraintEqualTo(trailing.LeadingAnchor, -10));
            cons.Add(count.CenterYAnchor.ConstraintEqualTo(row.CenterYAnchor));
            cons.Add(combo.TrailingAnchor.ConstraintEqualTo(count.LeadingAnchor, -10));
        }
        else
        {
            cons.Add(combo.TrailingAnchor.ConstraintEqualTo(trailing.LeadingAnchor, -10));
        }
        NSLayoutConstraint.ActivateConstraints([.. cons]);
        return row;
    }

    private void ChangeItem(InventoryPouch pouch, int slot, int id)
    {
        if (pouch.Items[slot].Index == id)
            return;
        pouch.Items[slot].Index = id;
        if (id == 0)
            pouch.Items[slot].Count = 0;
        else if (pouch.Items[slot].Count <= 0)
            pouch.Items[slot].Count = 1;
        Persist();
        ShowPouch(_pouchIndex);
        RefreshPouchList();
    }

    private void RefreshPouchList() => _pouchTable.ReloadData();

    private static NSButton GlassButton(string title, Action handler)
    {
        var b = NSButton.CreateButton(title, handler);
        b.BezelStyle = NSBezelStyle.Glass;
        b.TranslatesAutoresizingMaskIntoConstraints = false;
        return b;
    }

    private string PouchRowText(int i)
    {
        var p = Pouches[i];
        return $"{PouchName(p.Type)}  ({p.Count})";
    }

    private static string PouchName(InventoryType t) => t switch
    {
        InventoryType.Items => "Items",
        InventoryType.KeyItems => "Key Items",
        InventoryType.TMHMs => "TMs & HMs",
        InventoryType.Medicine => "Medicine",
        InventoryType.Berries => "Berries",
        InventoryType.Balls => "Poké Balls",
        InventoryType.BattleItems => "Battle Items",
        InventoryType.MailItems => "Mail",
        InventoryType.PCItems => "PC Items",
        InventoryType.FreeSpace => "Free Space",
        InventoryType.ZCrystals => "Z-Crystals",
        InventoryType.Candy => "Candy",
        InventoryType.Treasure => "Treasures",
        InventoryType.Ingredients => "Ingredients",
        InventoryType.MegaStones => "Mega Stones",
        _ => t.ToString(),
    };

    private void SelectPouch(nint row)
    {
        if (row >= 0 && row < Pouches.Count)
            ShowPouch((int)row);
    }

    private sealed class PouchSource(ItemsViewController vc) : NSTableViewDataSource
    {
        public override nint GetRowCount(NSTableView tableView) => vc.Pouches.Count;
    }

    private sealed class PouchDelegate(ItemsViewController vc) : NSTableViewDelegate
    {
        public override NSView GetViewForItem(NSTableView tableView, NSTableColumn tableColumn, nint row)
        {
            const string id = "pouchcell";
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
                cell = new NSTableCellView { Identifier = id, TextField = text };
                cell.AddSubview(text);
                NSLayoutConstraint.ActivateConstraints(
                [
                    text.LeadingAnchor.ConstraintEqualTo(cell.LeadingAnchor, 6),
                    text.TrailingAnchor.ConstraintEqualTo(cell.TrailingAnchor, -6),
                    text.CenterYAnchor.ConstraintEqualTo(cell.CenterYAnchor),
                ]);
            }
            cell.TextField!.StringValue = vc.PouchRowText((int)row);
            return cell;
        }

        public override void SelectionDidChange(NSNotification notification)
            => vc.SelectPouch(vc._pouchTable.SelectedRow);
    }
}
