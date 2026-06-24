using AppKit;
using CoreGraphics;
using Foundation;
using PKHeX.Core;

namespace PKHeXMac.UI;

/// <summary>
/// Center pane for the "Mystery Gifts" sidebar item: a list of the save's gift-album slots on the
/// left and a System Settings–style detail/editor on the right. Each slot can have a wonder-card
/// file imported into it (or be cleared), and the "used" flag toggled. Mirrors the placement rules
/// of PKHeX's desktop editor: cards are validated against the save and kept contiguous per type.
/// </summary>
public sealed class MysteryGiftViewController : NSViewController
{
    private readonly EditorState _state;
    private NSTableView _table = null!;
    private NSView _detailHost = null!;
    private int _count;
    private int _selected = -1;

    public MysteryGiftViewController(EditorState state)
    {
        _state = state;
        _state.SaveLoaded += ReloadList;
        _state.NavigationChanged += OnNavigated;
    }

    public override void LoadView()
    {
        _table = new NSTableView
        {
            Style = NSTableViewStyle.Inset,
            HeaderView = null,
            AllowsEmptySelection = false,
            RowHeight = 30,
        };
        _table.AddColumn(new NSTableColumn("gift") { Editable = false });
        _table.DataSource = new DataSource(this);
        _table.Delegate = new Delegate(this);

        var listScroll = new NSScrollView
        {
            DocumentView = _table,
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
            listScroll.WidthAnchor.ConstraintEqualTo(300),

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
        ReloadList();
    }

    private void OnNavigated()
    {
        if (_state.Section == NavSection.MysteryGifts)
            ReloadList();
    }

    private void ReloadList()
    {
        if (!ViewLoaded)
            return;
        _count = _state.GiftStorage?.GiftCountMax ?? 0;
        _table.ReloadData();
        if (_count > 0)
        {
            _table.SelectRow(0, false);
            ShowDetail(0);
        }
        else
        {
            ShowDetail(-1);
        }
    }

    private void Select(nint row)
    {
        _selected = (int)row;
        ShowDetail(_selected);
    }

    // Reflects an album edit: refresh the list text and re-show the affected slot.
    private void RefreshSlot(int index)
    {
        if (!ViewLoaded)
            return;
        _table.ReloadData();
        if (index >= 0 && index < _count)
        {
            _selected = index;
            _table.SelectRow(index, false);
        }
        ShowDetail(index);
    }

    private void ShowDetail(int index)
    {
        foreach (var v in _detailHost.Subviews)
            v.RemoveFromSuperview();

        if (_state.GiftStorage is not { } storage || index < 0 || index >= _count)
        {
            var empty = Theme.Label("Select a mystery gift.", 13, secondary: true);
            _detailHost.AddSubview(empty);
            NSLayoutConstraint.ActivateConstraints(
            [
                empty.CenterXAnchor.ConstraintEqualTo(_detailHost.CenterXAnchor),
                empty.CenterYAnchor.ConstraintEqualTo(_detailHost.CenterYAnchor),
            ]);
            return;
        }

        var gift = storage.GetMysteryGift(index);
        var detail = BuildDetail(storage, index, gift);
        _detailHost.AddSubview(detail);
        Theme.Fill(detail, _detailHost);
    }

    private NSView BuildDetail(IMysteryGiftStorage storage, int index, DataMysteryGift gift)
    {
        var actions = Theme.HStack(10);
        actions.AddArrangedSubview(GlassButton("Import to slot…", () => ImportToSlot(index)));
        if (!gift.IsEmpty)
            actions.AddArrangedSubview(GlassButton("Clear slot", () => ClearSlot(index)));

        if (gift.IsEmpty)
        {
            var emptyGroup = Settings.Group("Gift", Settings.ValueRow("Status", "Empty slot"));
            return Chrome.ScrollPage($"Gift {index + 1}", PageWithActions(actions, emptyGroup));
        }

        var rows = new List<NSView>
        {
            Settings.ValueRow("Title", string.IsNullOrWhiteSpace(gift.CardTitle) ? "—" : gift.CardTitle),
            Settings.ValueRow("Card ID", gift.CardID.ToString()),
            Settings.ValueRow("Type", TypeName(gift)),
            Settings.ValueRow("Contents", Summary(gift)),
        };

        var isEntity = gift.IsEntity || (!gift.IsItem && gift.Species != 0);
        if (isEntity)
        {
            rows.Add(Settings.ValueRow("Level", gift.Level.ToString()));
            rows.Add(Settings.ValueRow("Held Item", gift.HeldItem > 0 ? Db.Item(gift.HeldItem) : "—"));
            rows.Add(Settings.ValueRow("Shiny", gift.IsShiny ? "Yes" : "No"));
        }

        var used = new NSSwitch { State = gift.GiftUsed ? 1 : 0, TranslatesAutoresizingMaskIntoConstraints = false };
        used.Activated += (_, _) =>
        {
            var g = storage.GetMysteryGift(index);
            g.GiftUsed = used.State != 0;
            storage.SetMysteryGift(index, g);
            _state.MarkDirty();
            _table.ReloadData();
        };
        rows.Add(Settings.Row("Marked as used", used));

        var page = PageWithActions(actions, Settings.Group("Gift", rows.ToArray()));

        if (isEntity && SpriteProvider.ForSpecies(gift.Species, gift.Form, gift.IsShiny) is { } sprite)
        {
            var preview = new NSImageView { Image = sprite, ImageScaling = NSImageScale.ProportionallyUpOrDown, TranslatesAutoresizingMaskIntoConstraints = false };
            preview.WidthAnchor.ConstraintEqualTo(112).Active = true;
            preview.HeightAnchor.ConstraintEqualTo(86).Active = true;
            var title = Theme.Title(string.IsNullOrWhiteSpace(gift.CardTitle) ? Db.Species(gift.Species) : gift.CardTitle, 20);
            title.Alignment = NSTextAlignment.Center;

            var hero = Theme.VStack(6);
            hero.Alignment = NSLayoutAttribute.CenterX;
            hero.AddArrangedSubview(preview);
            hero.AddArrangedSubview(title);
            return Chrome.ScrollPageHero(hero, page);
        }

        return Chrome.ScrollPage($"Gift {index + 1}", page);
    }

    // ---- Import / clear -------------------------------------------------------------------

    /// <summary>Prompts for a wonder-card file and writes it into the album, validating compatibility.</summary>
    private void ImportToSlot(int index)
    {
        if (_state.GiftStorage is not { } storage || _state.Save is not { } sav)
            return;

        if (GiftFiles.Prompt("Import Wonder Card") is not { } path)
            return;

        DataMysteryGift? gift;
        try
        {
            var data = File.ReadAllBytes(path);
            gift = MysteryGift.GetMysteryGift(data, Path.GetExtension(path.AsSpan()));
        }
        catch (Exception ex)
        {
            Alert("Could not read wonder card", ex.Message);
            return;
        }

        if (gift is null)
        {
            Alert("Unsupported wonder card", "This file was not recognized as a wonder card.");
            return;
        }

        if (!gift.IsCardCompatible(sav, out var message))
        {
            Alert("Incompatible wonder card", string.IsNullOrEmpty(message) ? "This card cannot be received by this save." : message);
            return;
        }

        var album = ReadAlbum(storage);

        // Don't leave empty gaps before the chosen slot — the games store cards contiguously.
        var firstEmpty = FindFirstEmptyOfType(gift, album);
        if (firstEmpty > -1 && firstEmpty < index)
            index = firstEmpty;

        var target = album[index];
        if (gift is PCD { CanConvertToPGT: true } pcd && target is PGT)
            gift = pcd.Gift;
        else if (gift.Type != target.Type)
        {
            Alert("Wrong slot type", $"This save's gift slots hold {target.Type} cards, but the file is a {gift.Type}.");
            return;
        }

        album[index] = gift;
        WriteAlbum(storage, album);

        // Mark the card as received so the game treats it as collected (matches PKHeX behavior).
        var cardId = gift.CardID;
        if (storage is IMysteryGiftFlags flags && (uint)cardId < flags.MysteryGiftReceivedFlagMax)
            flags.SetMysteryGiftReceivedFlag(cardId, true);

        _state.MarkDirty();
        RefreshSlot(index);
    }

    /// <summary>Empties a slot, bubbling the blank past following cards of the same type.</summary>
    private void ClearSlot(int index)
    {
        if (_state.GiftStorage is not { } storage)
            return;

        var album = ReadAlbum(storage);
        if (index < 0 || index >= album.Length)
            return;

        album[index].Clear();
        for (int i = index; i < album.Length - 1; i++)
        {
            if (album[i + 1].IsEmpty || album[i + 1].Type != album[i].Type)
                break;
            (album[i], album[i + 1]) = (album[i + 1], album[i]);
        }

        WriteAlbum(storage, album);
        _state.MarkDirty();
        RefreshSlot(index);
    }

    private static DataMysteryGift[] ReadAlbum(IMysteryGiftStorage storage)
    {
        var album = new DataMysteryGift[storage.GiftCountMax];
        for (int i = 0; i < album.Length; i++)
            album[i] = storage.GetMysteryGift(i);
        return album;
    }

    private static void WriteAlbum(IMysteryGiftStorage storage, DataMysteryGift[] album)
    {
        for (int i = 0; i < album.Length; i++)
            storage.SetMysteryGift(i, album[i]);
    }

    private static int FindFirstEmptyOfType(DataMysteryGift gift, DataMysteryGift[] album)
    {
        for (int i = 0; i < album.Length; i++)
        {
            if (album[i].IsEmpty && album[i].Type == gift.Type)
                return i;
        }
        return -1;
    }

    // ---- Helpers --------------------------------------------------------------------------

    private static NSStackView PageWithActions(NSView actions, NSView group)
    {
        var page = new NSStackView
        {
            Orientation = NSUserInterfaceLayoutOrientation.Vertical,
            Alignment = NSLayoutAttribute.Leading,
            Spacing = 16,
            TranslatesAutoresizingMaskIntoConstraints = false,
        };
        page.AddArrangedSubview(actions);
        page.AddArrangedSubview(group);
        actions.LeadingAnchor.ConstraintEqualTo(page.LeadingAnchor).Active = true;
        group.LeadingAnchor.ConstraintEqualTo(page.LeadingAnchor).Active = true;
        group.TrailingAnchor.ConstraintEqualTo(page.TrailingAnchor).Active = true;
        return page;
    }

    private static NSButton GlassButton(string title, Action handler)
    {
        var b = NSButton.CreateButton(title, handler);
        b.BezelStyle = NSBezelStyle.Glass;
        b.TranslatesAutoresizingMaskIntoConstraints = false;
        return b;
    }

    private static void Alert(string message, string detail)
    {
        var alert = new NSAlert
        {
            AlertStyle = NSAlertStyle.Warning,
            MessageText = message,
            InformativeText = detail,
        };
        alert.RunModal();
    }

    private static string TypeName(MysteryGift g)
        => g.IsEmpty ? "Empty"
        : g.IsItem ? "Item"
        : g.IsEgg ? "Pokémon (Egg)"
        : g.Species != 0 ? "Pokémon"
        : "Other";

    private static string Summary(MysteryGift g)
    {
        if (g.IsEmpty)
            return "Empty";
        if (g.IsItem)
            return $"{Db.Item(g.ItemID)} ×{g.Quantity}";
        if (g.Species != 0)
            return Db.Species(g.Species) + (g.IsEgg ? " (Egg)" : string.Empty) + (g.IsShiny ? "  ★" : string.Empty);
        return string.IsNullOrWhiteSpace(g.CardTitle) ? "—" : g.CardTitle;
    }

    private string RowText(int i)
    {
        if (_state.GiftStorage is not { } storage)
            return $"{i + 1}.";
        var g = storage.GetMysteryGift(i);
        var name = g.IsEmpty ? "(empty)" : string.IsNullOrWhiteSpace(g.CardTitle) ? Summary(g) : g.CardTitle;
        return $"{i + 1}.  {name}";
    }

    private sealed class DataSource(MysteryGiftViewController vc) : NSTableViewDataSource
    {
        public override nint GetRowCount(NSTableView tableView) => vc._count;
    }

    private sealed class Delegate(MysteryGiftViewController vc) : NSTableViewDelegate
    {
        public override NSView GetViewForItem(NSTableView tableView, NSTableColumn tableColumn, nint row)
        {
            const string id = "giftcell";
            var cell = (NSTableCellView?)tableView.MakeView(id, this);
            if (cell is null)
            {
                var text = new NSTextField
                {
                    Bordered = false,
                    DrawsBackground = false,
                    Editable = false,
                    Selectable = false,
                    LineBreakMode = NSLineBreakMode.TruncatingTail,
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
            cell.TextField!.StringValue = vc.RowText((int)row);
            return cell;
        }

        public override void SelectionDidChange(NSNotification notification)
            => vc.Select(vc._table.SelectedRow);
    }
}
