using AppKit;
using CoreGraphics;
using PKHeX.Core;

namespace PKHeXMac.UI;

/// <summary>
/// Inspector pane styled like macOS System Settings: a hero (sprite + name) over grouped cards.
/// Edits apply immediately to the selected slot (working clone → save), updating tile + preview.
/// </summary>
public sealed class DetailViewController : NSViewController
{
    private readonly EditorState _state;

    private PKM? _working;
    private bool _loading;

    private NSView _formView = null!;
    private NSTextField _emptyLabel = null!;

    private NSImageView _preview = null!;
    private NSTextField _headline = null!;
    private NSTextField _subline = null!;

    private ComboField _species = null!;
    private NSTextField _nickname = null!;
    private NSSwitch _nicknamed = null!;
    private NSTextField _level = null!;
    private NSPopUpButton _nature = null!;
    private NSPopUpButton _ability = null!;
    private ComboField _item = null!;
    private NSSwitch _shiny = null!;
    private readonly ComboField[] _moves = new ComboField[4];
    private readonly NSTextField[] _ivs = new NSTextField[6];
    private readonly NSTextField[] _evs = new NSTextField[6];

    private static readonly string[] StatLabels = ["HP", "Attack", "Defense", "Sp. Atk", "Sp. Def", "Speed"];

    public DetailViewController(EditorState state)
    {
        _state = state;
        _state.SelectionChanged += Reload;
        _state.SaveLoaded += Reload;
    }

    public override void LoadView()
    {
        // Hero
        _preview = new NSImageView { ImageScaling = NSImageScale.ProportionallyUpOrDown, TranslatesAutoresizingMaskIntoConstraints = false };
        _preview.WidthAnchor.ConstraintEqualTo(112).Active = true;
        _preview.HeightAnchor.ConstraintEqualTo(86).Active = true;
        _headline = Theme.Title("—", 22);
        _headline.Alignment = NSTextAlignment.Center;
        _subline = Theme.Label("", 13, secondary: true);
        _subline.Alignment = NSTextAlignment.Center;

        var hero = Theme.VStack(6);
        hero.Alignment = NSLayoutAttribute.CenterX;
        hero.AddArrangedSubview(_preview);
        hero.AddArrangedSubview(_headline);
        hero.AddArrangedSubview(_subline);

        // Controls
        _species = new ComboField(Db.SpeciesItems);
        _species.Changed += (_, _) => OnSpeciesChanged();
        _species.SelectionChanged += (_, _) => OnSpeciesChanged();

        _nickname = Theme.TextField();
        _nickname.Changed += (_, _) => Apply(p => { if (_nicknamed.State != 0) p.Nickname = _nickname.StringValue; });

        _nicknamed = Switch(OnNicknamedToggled);
        _level = Theme.IntField(1, 1, 100, 64);
        _level.Changed += (_, _) => Apply(p => p.CurrentLevel = (byte)Math.Clamp(_level.IntValue, 1, 100));

        _nature = Popup(Db.NatureItems, idx => Apply(p => p.Nature = (Nature)idx));
        _ability = Theme.PopUp();
        _ability.Activated += (_, _) => Apply(p => p.RefreshAbility((int)_ability.IndexOfSelectedItem));

        _item = new ComboField(Db.ItemItems);
        _item.Changed += (_, _) => Apply(p => p.HeldItem = _item.SelectedId);
        _item.SelectionChanged += (_, _) => Apply(p => p.HeldItem = _item.SelectedId);

        _shiny = Switch(OnShinyToggled);

        for (int i = 0; i < 4; i++)
        {
            var combo = new ComboField(Db.MoveItems);
            combo.SelectionChanged += (_, _) => CommitMoves();
            combo.Changed += (_, _) => CommitMoves();
            _moves[i] = combo;
        }

        var general = Settings.Group("General",
            Settings.Row("Species", _species),
            Settings.Row("Nickname", _nickname),
            Settings.Row("Nicknamed", _nicknamed),
            Settings.Row("Level", _level),
            Settings.Row("Nature", _nature),
            Settings.Row("Ability", _ability),
            Settings.Row("Held Item", _item),
            Settings.Row("Shiny", _shiny));

        var moves = Settings.Group("Moves",
            Settings.Row("Move 1", _moves[0]),
            Settings.Row("Move 2", _moves[1]),
            Settings.Row("Move 3", _moves[2]),
            Settings.Row("Move 4", _moves[3]));

        var statRows = new NSView[7];
        statRows[0] = Settings.Row("", StatHeader());
        for (int i = 0; i < 6; i++)
        {
            _ivs[i] = Theme.IntField(0, 0, 31, 54);
            _evs[i] = Theme.IntField(0, 0, 252, 54);
            int idx = i;
            _ivs[i].Changed += (_, _) => Apply(p => SetIv(p, idx, _ivs[idx].IntValue));
            _evs[i].Changed += (_, _) => Apply(p => SetEv(p, idx, _evs[idx].IntValue));
            statRows[i + 1] = Settings.Row(StatLabels[i], StatPair(_ivs[i], _evs[i]));
        }
        var stats = Settings.Group("Stats — IV / EV", statRows);

        var page = Settings.Page(general, moves, stats);
        _formView = Chrome.ScrollPageHero(hero, page);

        _emptyLabel = Theme.Label("Select a Pokémon to edit its details.", 13, secondary: true);

        var root = new NSView { TranslatesAutoresizingMaskIntoConstraints = false };
        root.AddSubview(_formView);
        root.AddSubview(_emptyLabel);
        Theme.Fill(_formView, root);
        NSLayoutConstraint.ActivateConstraints(
        [
            _emptyLabel.CenterXAnchor.ConstraintEqualTo(root.CenterXAnchor),
            _emptyLabel.CenterYAnchor.ConstraintEqualTo(root.CenterYAnchor),
        ]);

        View = root;
        Reload();
    }

    private static NSSwitch Switch(Action onToggle)
    {
        var s = new NSSwitch { TranslatesAutoresizingMaskIntoConstraints = false };
        s.Activated += (_, _) => onToggle();
        return s;
    }

    private static NSView StatPair(NSView iv, NSView ev)
    {
        var h = Theme.HStack(8);
        h.AddArrangedSubview(iv);
        h.AddArrangedSubview(ev);
        return h;
    }

    private static NSView StatHeader()
    {
        var h = Theme.HStack(8);
        h.AddArrangedSubview(ColumnCaption("IV"));
        h.AddArrangedSubview(ColumnCaption("EV"));
        return h;
    }

    private static NSTextField ColumnCaption(string text)
    {
        var l = NSTextField.CreateLabel(text);
        l.Font = NSFont.SystemFontOfSize(11, NSFontWeight.Semibold);
        l.TextColor = NSColor.SecondaryLabel;
        l.Alignment = NSTextAlignment.Center;
        l.TranslatesAutoresizingMaskIntoConstraints = false;
        l.WidthAnchor.ConstraintEqualTo(54).Active = true;
        return l;
    }

    private NSPopUpButton Popup(IReadOnlyList<ComboItem> items, Action<int> onPick)
    {
        var pop = Theme.PopUp();
        foreach (var it in items)
            pop.AddItem(it.Text);
        pop.Activated += (_, _) =>
        {
            var i = (int)pop.IndexOfSelectedItem;
            if (i >= 0 && i < items.Count)
                onPick(items[i].Value);
        };
        return pop;
    }

    // ---- editing (immediate apply) ----

    private void Apply(Action<PKM> mutate)
    {
        if (_loading || _working is null)
            return;
        mutate(_working);
        UpdatePreview();
        Commit();
    }

    private void Commit()
    {
        if (_loading || _working is null || _state.SelectedSlot < 0)
            return;
        _state.CommitGridSlot(_working, _state.SelectedSlot);
    }

    private void OnSpeciesChanged()
    {
        if (_loading || _working is null)
            return;
        var id = _species.SelectedId;
        if (id < 0)
            return;
        _working.Species = (ushort)id;
        if (_working.Form >= _working.PersonalInfo.FormCount)
            _working.Form = 0;
        RebuildAbilityOptions();
        UpdatePreview();
        Commit();
    }

    private void OnNicknamedToggled()
    {
        if (_loading || _working is null)
            return;
        var on = _nicknamed.State != 0;
        _working.IsNicknamed = on;
        _nickname.Enabled = on;
        _working.Nickname = on ? _nickname.StringValue : Db.Species(_working.Species);
        _nickname.StringValue = _working.Nickname;
        Commit();
    }

    private void OnShinyToggled()
    {
        if (_loading || _working is null)
            return;
        if (_shiny.State != 0)
            _working.SetShiny();
        else if (_working.IsShiny)
            _working.SetPIDGender(_working.Gender);
        UpdatePreview();
        Commit();
    }

    private void CommitMoves()
    {
        if (_loading || _working is null)
            return;
        _working.Move1 = (ushort)Math.Max(0, _moves[0].SelectedId);
        _working.Move2 = (ushort)Math.Max(0, _moves[1].SelectedId);
        _working.Move3 = (ushort)Math.Max(0, _moves[2].SelectedId);
        _working.Move4 = (ushort)Math.Max(0, _moves[3].SelectedId);
        _working.HealPP();
        Commit();
    }

    private static void SetIv(PKM p, int index, int v)
    {
        v = Math.Clamp(v, 0, 31);
        switch (index)
        {
            case 0: p.IV_HP = v; break;
            case 1: p.IV_ATK = v; break;
            case 2: p.IV_DEF = v; break;
            case 3: p.IV_SPA = v; break;
            case 4: p.IV_SPD = v; break;
            case 5: p.IV_SPE = v; break;
        }
    }

    private static void SetEv(PKM p, int index, int v)
    {
        v = Math.Clamp(v, 0, 252);
        switch (index)
        {
            case 0: p.EV_HP = v; break;
            case 1: p.EV_ATK = v; break;
            case 2: p.EV_DEF = v; break;
            case 3: p.EV_SPA = v; break;
            case 4: p.EV_SPD = v; break;
            case 5: p.EV_SPE = v; break;
        }
    }

    // ---- population ----

    private void Reload()
    {
        if (!ViewLoaded)
            return;

        var slot = _state.SelectedSlot;
        var src = slot >= 0 && _state.Section != NavSection.Trainer ? _state.GetGridSlot(slot) : null;
        var hasMon = src is not null;

        _formView.Hidden = !hasMon;
        _emptyLabel.Hidden = hasMon;
        if (!hasMon)
        {
            _working = null;
            return;
        }

        _loading = true;
        _working = src!.Clone();

        _species.SelectedId = _working.Species;
        _nickname.StringValue = _working.Nickname;
        _nicknamed.State = _working.IsNicknamed ? 1 : 0;
        _nickname.Enabled = _working.IsNicknamed;
        _level.IntValue = _working.CurrentLevel;
        SelectPopup(_nature, Db.NatureItems, (int)_working.Nature);
        _item.SelectedId = _working.HeldItem;
        _shiny.State = _working.IsShiny ? 1 : 0;

        _moves[0].SelectedId = _working.Move1;
        _moves[1].SelectedId = _working.Move2;
        _moves[2].SelectedId = _working.Move3;
        _moves[3].SelectedId = _working.Move4;

        _ivs[0].IntValue = _working.IV_HP; _ivs[1].IntValue = _working.IV_ATK; _ivs[2].IntValue = _working.IV_DEF;
        _ivs[3].IntValue = _working.IV_SPA; _ivs[4].IntValue = _working.IV_SPD; _ivs[5].IntValue = _working.IV_SPE;
        _evs[0].IntValue = _working.EV_HP; _evs[1].IntValue = _working.EV_ATK; _evs[2].IntValue = _working.EV_DEF;
        _evs[3].IntValue = _working.EV_SPA; _evs[4].IntValue = _working.EV_SPD; _evs[5].IntValue = _working.EV_SPE;

        RebuildAbilityOptions();
        UpdatePreview();
        _loading = false;
    }

    private void RebuildAbilityOptions()
    {
        if (_working is null)
            return;
        _ability.RemoveAllItems();
        var pi = _working.PersonalInfo;
        for (int i = 0; i < pi.AbilityCount; i++)
            _ability.AddItem(Db.Ability(pi.GetAbilityAtIndex(i)));
        var current = _working.AbilityNumber switch { 4 => 2, 2 => 1, _ => 0 };
        if (current < pi.AbilityCount)
            _ability.SelectItem(current);
    }

    private void UpdatePreview()
    {
        if (_working is null)
            return;
        _preview.Image = SpriteProvider.ForEntity(_working);
        _headline.StringValue = _working.IsShiny ? $"{Db.Species(_working.Species)}  ★" : Db.Species(_working.Species);
        _subline.StringValue = $"Lv. {_working.CurrentLevel}  ·  {Db.Nature((int)_working.Nature)}";
    }

    private static void SelectPopup(NSPopUpButton pop, IReadOnlyList<ComboItem> items, int value)
    {
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].Value == value)
            {
                pop.SelectItem(i);
                return;
            }
        }
    }
}
