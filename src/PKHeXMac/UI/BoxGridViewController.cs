using AppKit;
using CoreGraphics;
using PKHeX.Core;

namespace PKHeXMac.UI;

/// <summary>Center pane: a 6-wide grid of <see cref="SlotView"/> tiles for the current box / party.</summary>
public sealed class BoxGridViewController : NSViewController
{
    private const int Columns = 6;

    private readonly EditorState _state;
    private NSTextField _title = null!;
    private NSButton _prev = null!;
    private NSButton _next = null!;
    private NSStackView _grid = null!;
    private SlotView[] _slots = [];

    public BoxGridViewController(EditorState state)
    {
        _state = state;
        _state.SaveLoaded += Rebuild;
        _state.NavigationChanged += Rebuild;
        _state.SelectionChanged += SyncSelection;
        _state.SlotChanged += RefreshSlot;
    }

    public override void LoadView()
    {
        var root = new NSView { TranslatesAutoresizingMaskIntoConstraints = false };

        _prev = NSButton.CreateButton(NSImage.GetSystemSymbol("chevron.left", null)!, () => Step(-1));
        _next = NSButton.CreateButton(NSImage.GetSystemSymbol("chevron.right", null)!, () => Step(+1));
        _prev.BezelStyle = NSBezelStyle.Glass;
        _next.BezelStyle = NSBezelStyle.Glass;

        _title = Theme.Title("—", 17);
        var header = Theme.HStack(10);
        header.AddArrangedSubview(_prev);
        header.AddArrangedSubview(_title);
        header.AddArrangedSubview(_next);

        _grid = Theme.VStack(6);

        var stack = Theme.VStack(16);
        stack.Alignment = NSLayoutAttribute.CenterX;
        stack.AddArrangedSubview(header);
        stack.AddArrangedSubview(_grid);

        root.AddSubview(stack);
        NSLayoutConstraint.ActivateConstraints(
        [
            stack.TopAnchor.ConstraintEqualTo(root.SafeAreaLayoutGuide.TopAnchor, 24),
            stack.CenterXAnchor.ConstraintEqualTo(root.CenterXAnchor),
        ]);

        View = root;
        Rebuild();
    }

    private void Step(int delta)
    {
        if (!_state.HasSave || _state.Section != NavSection.Box)
            return;
        var box = Math.Clamp(_state.BoxIndex + delta, 0, _state.BoxCount - 1);
        if (box != _state.BoxIndex)
            _state.Navigate(NavSection.Box, box);
    }

    private void Rebuild()
    {
        if (_grid is null)
            return;

        foreach (var v in _grid.ArrangedSubviews.ToArray())
        {
            _grid.RemoveArrangedSubview(v);
            v.RemoveFromSuperview();
        }

        var isBox = _state.Section == NavSection.Box;
        _prev.Hidden = _next.Hidden = !isBox;
        _title.StringValue = _state.Section switch
        {
            NavSection.Party => "Party",
            NavSection.Box => _state.HasSave ? _state.BoxName(_state.BoxIndex) : "Box",
            _ => "—",
        };

        if (!_state.HasSave)
        {
            _slots = [];
            return;
        }

        var count = _state.GridSlotCount;
        _slots = new SlotView[count];
        NSStackView? row = null;
        for (int i = 0; i < count; i++)
        {
            if (i % Columns == 0)
            {
                row = Theme.HStack(6);
                _grid.AddArrangedSubview(row);
            }
            var slot = new SlotView(i) { OnClick = HandleSlotClick };
            slot.SetPokemon(_state.GetGridSlot(i));
            _slots[i] = slot;
            row!.AddArrangedSubview(slot);
        }

        SyncSelection();
    }

    private void HandleSlotClick(int index) => _state.SelectSlot(index);

    private void RefreshSlot(int index)
    {
        if ((uint)index < (uint)_slots.Length)
            _slots[index].SetPokemon(_state.GetGridSlot(index));
    }

    private void SyncSelection()
    {
        for (int i = 0; i < _slots.Length; i++)
            _slots[i].Selected = i == _state.SelectedSlot;
    }
}
