using System.Globalization;
using AppKit;
using CoreGraphics;
using Foundation;
using PKHeX.Core;

namespace PKHeXMac.UI;

/// <summary>
/// Center pane for "Event Flags" on Legends Z-A saves. Z-A tracks story/event progress in FNV-keyed
/// "EventWork" blocks (event flags, system flags, work values, quest status). This page lets you look
/// up and set an entry by its in-game name (e.g. <c>flag_Fushigina_Okurimono_sub_0120</c>) or by raw
/// 0x-hash, and browse/toggle the entries already present.
///
/// This is reverse-engineered territory: setting a flag the game didn't set itself can desync story
/// state, so it warns the user and relies on the <see cref="EventWork"/> helper's conservative writes.
/// </summary>
public sealed class EventFlagsViewController : NSViewController
{
    private const int MaxRows = 250;

    private enum Kind { Flag, Value }
    private sealed record StoreInfo(string Title, string Caption, Kind Kind, Func<SaveBlockAccessor9ZA, object> Get);

    private static readonly StoreInfo[] Stores =
    [
        new("Event flags", "Story/event flags (event_flag). Mystery-gift mission triggers live here.", Kind.Flag, b => b.Event),
        new("System flags", "System flags (system_flag).", Kind.Flag, b => b.Flags),
        new("Field items", "Picked-up field items (field_item_get).", Kind.Flag, b => b.FieldItems),
        new("Work values", "System work values (system_work).", Kind.Value, b => b.Work),
        new("Story quest", "Story quest status values (quest_work).", Kind.Value, b => b.Quest),
        new("Spawn work", "Spawn work values (work_spawn).", Kind.Value, b => b.WorkSpawn),
    ];

    private readonly EditorState _state;
    private NSView _host = null!;

    private int _storeIndex;
    private NSTextField _nameField = null!;
    private NSSwitch? _flagSwitch;
    private NSTextField? _valueField;
    private NSTextField _status = null!;
    private NSTextField _filterField = null!;
    private NSTextField _usedLabel = null!;
    private NSView _entriesHost = null!;

    public EventFlagsViewController(EditorState state)
    {
        _state = state;
        _state.SaveLoaded += OnSaveLoaded;
    }

    public override void LoadView()
    {
        _host = new NSView { TranslatesAutoresizingMaskIntoConstraints = false };
        View = _host;
        BuildPage();
    }

    private void OnSaveLoaded()
    {
        _storeIndex = 0;
        if (ViewLoaded)
            BuildPage();
    }

    private SaveBlockAccessor9ZA? Blocks => (_state.Save as SAV9ZA)?.Blocks;
    private StoreInfo Current => Stores[_storeIndex];
    private object? CurrentStore => Blocks is { } b ? Current.Get(b) : null;

    private void BuildPage()
    {
        foreach (var v in _host.Subviews)
            v.RemoveFromSuperview();

        if (Blocks is null)
            return;

        var info = Current;

        // Store selector.
        var picker = Theme.PopUp();
        foreach (var s in Stores)
            picker.AddItem(s.Title);
        picker.SelectItem(_storeIndex);
        picker.Activated += (_, _) =>
        {
            _storeIndex = (int)picker.IndexOfSelectedItem;
            BuildPage();
        };
        var pickerRow = Settings.Row("Store", picker);

        var caption = WrappingLabel(info.Caption + "  Entries are keyed by the 64-bit FNV-1a hash of their name.", secondary: true, size: 12);
        var warning = WrappingLabel("⚠︎ Setting flags the game didn't set itself can desync story progress. Keep a backup.", secondary: true, size: 12);

        // Set / look up by name.
        _nameField = Theme.TextField();
        ((NSTextFieldCell)_nameField.Cell).PlaceholderString = "flag_name  or  0x1234ABCD…";
        _nameField.WidthAnchor.ConstraintGreaterThanOrEqualTo(280).Active = true;

        NSView valueControl;
        if (info.Kind == Kind.Flag)
        {
            _flagSwitch = new NSSwitch { State = 1, TranslatesAutoresizingMaskIntoConstraints = false };
            _valueField = null;
            valueControl = _flagSwitch;
        }
        else
        {
            _valueField = Theme.TextField("0");
            _valueField.WidthAnchor.ConstraintGreaterThanOrEqualTo(140).Active = true;
            _flagSwitch = null;
            valueControl = _valueField;
        }

        var lookUp = GlassButton("Look up", LookUp);
        var apply = GlassButton("Apply", Apply);
        _status = WrappingLabel("Enter a name or hash, then Look up or Apply.", secondary: true, size: 12);

        var formGroup = Settings.Group("Set or look up by name",
            Settings.Row("Name or 0x-hash", _nameField),
            Settings.Row(info.Kind == Kind.Flag ? "Value (on/off)" : "Value (number)", valueControl),
            ButtonsRow(lookUp, apply),
            WrapRow(_status));

        // Entries browser.
        _usedLabel = Theme.Label("", 13);
        _filterField = Theme.TextField();
        ((NSTextFieldCell)_filterField.Cell).PlaceholderString = "filter by hex…";
        _filterField.WidthAnchor.ConstraintGreaterThanOrEqualTo(180).Active = true;
        _filterField.Changed += (_, _) => RefreshEntries();
        var entriesHeader = Settings.Group("Current entries",
            Settings.Row("Filter", _filterField),
            WrapRow(_usedLabel));

        _entriesHost = new NSView { TranslatesAutoresizingMaskIntoConstraints = false };

        var page = new NSStackView
        {
            Orientation = NSUserInterfaceLayoutOrientation.Vertical,
            Alignment = NSLayoutAttribute.Leading,
            Spacing = 18,
            TranslatesAutoresizingMaskIntoConstraints = false,
        };
        foreach (var v in new NSView[] { pickerRow, caption, warning, formGroup, entriesHeader, _entriesHost })
        {
            page.AddArrangedSubview(v);
            v.LeadingAnchor.ConstraintEqualTo(page.LeadingAnchor).Active = true;
            v.TrailingAnchor.ConstraintEqualTo(page.TrailingAnchor).Active = true;
        }

        var scroll = Chrome.ScrollPage("Event Flags", page);
        _host.AddSubview(scroll);
        Theme.Fill(scroll, _host);

        RefreshEntries();
    }

    // ---- Actions --------------------------------------------------------------------------

    private void Apply()
    {
        if (CurrentStore is null || !TryResolveKey(out var hash, out var label))
            return;

        bool ok;
        string valueText;
        if (Current.Kind == Kind.Flag)
        {
            var val = _flagSwitch!.State != 0;
            ok = EventWork.Set((EventWorkFlagStorage)CurrentStore, hash, val);
            valueText = val ? "On" : "Off";
        }
        else
        {
            if (!TryParseValue(_valueField!.StringValue, out var v))
            {
                _status.StringValue = "Enter a whole number (decimal or 0x-hex).";
                return;
            }
            ok = EventWork.Set((EventWorkValueStorage)CurrentStore, hash, v);
            valueText = v.ToString();
        }

        if (!ok)
        {
            _status.StringValue = "This block is full — can't add a new entry.";
            return;
        }

        _state.MarkDirty();
        _status.StringValue = $"Set {label} = {valueText}.";
        RefreshEntries();
    }

    private void LookUp()
    {
        if (CurrentStore is null || !TryResolveKey(out var hash, out var label))
            return;

        if (Current.Kind == Kind.Flag)
        {
            _status.StringValue = EventWork.TryGet((EventWorkFlagStorage)CurrentStore, hash, out var v)
                ? $"{label}: present, value = {(v ? "On" : "Off")}."
                : $"{label}: not present in this block.";
            if (EventWork.TryGet((EventWorkFlagStorage)CurrentStore, hash, out var cur))
                _flagSwitch!.State = cur ? 1 : 0;
        }
        else
        {
            _status.StringValue = EventWork.TryGet((EventWorkValueStorage)CurrentStore, hash, out var v)
                ? $"{label}: present, value = {v}."
                : $"{label}: not present in this block.";
        }
    }

    private bool TryResolveKey(out ulong hash, out string label)
    {
        var input = _nameField.StringValue.Trim();
        if (input.Length == 0)
        {
            hash = 0;
            label = string.Empty;
            _status.StringValue = "Enter a flag/work name or a 0x-hash.";
            return false;
        }

        if (input.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            && ulong.TryParse(input.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out hash))
        {
            label = $"0x{hash:X16}";
            return true;
        }

        hash = EventWork.Hash(input);
        label = $"\"{input}\" (0x{hash:X16})";
        return true;
    }

    private static bool TryParseValue(string text, out ulong value)
    {
        text = text.Trim();
        if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return ulong.TryParse(text.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
        return ulong.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    // ---- Entries list ---------------------------------------------------------------------

    private void RefreshEntries()
    {
        if (_entriesHost is null || CurrentStore is null)
            return;
        foreach (var v in _entriesHost.Subviews)
            v.RemoveFromSuperview();

        int used = Current.Kind == Kind.Flag
            ? EventWork.UsedCount((EventWorkFlagStorage)CurrentStore)
            : EventWork.UsedCount((EventWorkValueStorage)CurrentStore);

        var filter = _filterField.StringValue.Trim();
        var rows = new List<NSView>();
        int shown = 0, matched = 0;
        for (int i = 0; i < used; i++)
        {
            ulong key = Current.Kind == Kind.Flag
                ? ((EventWorkFlagStorage)CurrentStore).GetKey(i)
                : ((EventWorkValueStorage)CurrentStore).GetKey(i);
            var keyHex = $"0x{key:X16}";
            if (filter.Length != 0 && !keyHex.Contains(filter, StringComparison.OrdinalIgnoreCase))
                continue;
            matched++;
            if (shown >= MaxRows)
                continue;
            rows.Add(EntryRow(i, key, keyHex));
            shown++;
        }

        _usedLabel.StringValue = filter.Length == 0
            ? $"{used} used of {(Current.Kind == Kind.Flag ? ((EventWorkFlagStorage)CurrentStore).Count : ((EventWorkValueStorage)CurrentStore).Count)}"
              + (used > MaxRows ? $" — showing first {MaxRows}" : string.Empty)
            : $"{matched} match \"{filter}\"" + (matched > MaxRows ? $" — showing first {MaxRows}" : string.Empty);

        var content = rows.Count > 0
            ? Settings.Card(rows.ToArray())
            : WrapRow(Theme.Label(used == 0 ? "No entries set yet." : "No entries match the filter.", 13, secondary: true));
        _entriesHost.AddSubview(content);
        Theme.Fill(content, _entriesHost);
    }

    private NSView EntryRow(int index, ulong key, string keyHex)
    {
        var label = Theme.Label(keyHex, 12);
        label.Font = NSFont.MonospacedSystemFont(12, (nfloat)NSFontWeight.Regular);

        NSView control;
        if (Current.Kind == Kind.Flag)
        {
            var store = (EventWorkFlagStorage)CurrentStore!;
            var sw = new NSSwitch { State = store.GetValue(index) ? 1 : 0, TranslatesAutoresizingMaskIntoConstraints = false };
            sw.Activated += (_, _) =>
            {
                store.SetValue(index, sw.State != 0); // toggle existing entry; no re-sort needed
                _state.MarkDirty();
            };
            control = sw;
        }
        else
        {
            var store = (EventWorkValueStorage)CurrentStore!;
            var field = Theme.TextField(store.GetValue(index).ToString());
            field.WidthAnchor.ConstraintEqualTo(120).Active = true;
            field.Changed += (_, _) =>
            {
                if (TryParseValue(field.StringValue, out var v))
                {
                    store.SetValue(index, v);
                    _state.MarkDirty();
                }
            };
            control = field;
        }

        var del = NSButton.CreateButton(NSImage.GetSystemSymbol("xmark.circle.fill", "Delete")!, () =>
        {
            if (Current.Kind == Kind.Flag)
                EventWork.Delete((EventWorkFlagStorage)CurrentStore!, key);
            else
                EventWork.Delete((EventWorkValueStorage)CurrentStore!, key);
            _state.MarkDirty();
            RefreshEntries();
        });
        del.Bordered = false;
        del.TranslatesAutoresizingMaskIntoConstraints = false;

        var row = new NSView { TranslatesAutoresizingMaskIntoConstraints = false };
        row.AddSubview(label);
        row.AddSubview(control);
        row.AddSubview(del);
        control.TranslatesAutoresizingMaskIntoConstraints = false;
        NSLayoutConstraint.ActivateConstraints(
        [
            row.HeightAnchor.ConstraintGreaterThanOrEqualTo(44),
            label.LeadingAnchor.ConstraintEqualTo(row.LeadingAnchor, Settings.RowLeading),
            label.CenterYAnchor.ConstraintEqualTo(row.CenterYAnchor),
            del.TrailingAnchor.ConstraintEqualTo(row.TrailingAnchor, -Settings.RowTrailing),
            del.CenterYAnchor.ConstraintEqualTo(row.CenterYAnchor),
            control.TrailingAnchor.ConstraintEqualTo(del.LeadingAnchor, -10),
            control.CenterYAnchor.ConstraintEqualTo(row.CenterYAnchor),
            control.LeadingAnchor.ConstraintGreaterThanOrEqualTo(label.TrailingAnchor, 12),
        ]);
        return row;
    }

    // ---- Small view helpers ---------------------------------------------------------------

    private static NSView ButtonsRow(params NSButton[] buttons)
    {
        var stack = Theme.HStack(10);
        foreach (var b in buttons)
            stack.AddArrangedSubview(b);
        return WrapRow(stack);
    }

    private static NSView WrapRow(NSView content)
    {
        var row = new NSView { TranslatesAutoresizingMaskIntoConstraints = false };
        content.TranslatesAutoresizingMaskIntoConstraints = false;
        row.AddSubview(content);
        NSLayoutConstraint.ActivateConstraints(
        [
            content.LeadingAnchor.ConstraintEqualTo(row.LeadingAnchor, Settings.RowLeading),
            content.TrailingAnchor.ConstraintEqualTo(row.TrailingAnchor, -Settings.RowTrailing),
            content.TopAnchor.ConstraintEqualTo(row.TopAnchor, 12),
            content.BottomAnchor.ConstraintEqualTo(row.BottomAnchor, -12),
        ]);
        return row;
    }

    private static NSTextField WrappingLabel(string text, bool secondary = false, double size = 13)
    {
        var l = NSTextField.CreateLabel(text);
        l.Font = NSFont.SystemFontOfSize((nfloat)size);
        l.LineBreakMode = NSLineBreakMode.ByWordWrapping;
        l.Cell.Wraps = true;
        l.Cell.Scrollable = false;
        if (secondary)
            l.TextColor = NSColor.SecondaryLabel;
        l.TranslatesAutoresizingMaskIntoConstraints = false;
        return l;
    }

    private static NSButton GlassButton(string title, Action handler)
    {
        var b = NSButton.CreateButton(title, handler);
        b.BezelStyle = NSBezelStyle.Glass;
        b.TranslatesAutoresizingMaskIntoConstraints = false;
        return b;
    }
}
