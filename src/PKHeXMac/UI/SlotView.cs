using AppKit;
using CoreGraphics;
using PKHeX.Core;

namespace PKHeXMac.UI;

/// <summary>A single box/party slot: sprite, level, shiny badge, and selection highlight.</summary>
public sealed class SlotView : NSView
{
    public const int TileWidth = 78;
    public const int TileHeight = 70;

    private readonly NSImageView _sprite;
    private readonly NSTextField _level;
    private readonly NSTextField _shiny;
    private bool _selected;
    private bool _occupied;

    public int SlotIndex { get; }
    public Action<int>? OnClick { get; set; }

    public SlotView(int slotIndex)
    {
        SlotIndex = slotIndex;
        WantsLayer = true;
        Layer!.CornerRadius = 10;
        TranslatesAutoresizingMaskIntoConstraints = false;

        _sprite = new NSImageView
        {
            ImageScaling = NSImageScale.ProportionallyDown,
            TranslatesAutoresizingMaskIntoConstraints = false,
        };
        _level = NSTextField.CreateLabel(string.Empty);
        _level.Font = NSFont.SystemFontOfSize(9, NSFontWeight.Semibold);
        _level.TextColor = NSColor.SecondaryLabel;
        _level.Alignment = NSTextAlignment.Center;
        _level.TranslatesAutoresizingMaskIntoConstraints = false;

        _shiny = NSTextField.CreateLabel("★");
        _shiny.Font = NSFont.SystemFontOfSize(11);
        _shiny.TextColor = NSColor.SystemYellow;
        _shiny.Hidden = true;
        _shiny.TranslatesAutoresizingMaskIntoConstraints = false;

        AddSubview(_sprite);
        AddSubview(_level);
        AddSubview(_shiny);

        NSLayoutConstraint.ActivateConstraints(
        [
            WidthAnchor.ConstraintEqualTo(TileWidth),
            HeightAnchor.ConstraintEqualTo(TileHeight),

            _sprite.TopAnchor.ConstraintEqualTo(TopAnchor, 2),
            _sprite.CenterXAnchor.ConstraintEqualTo(CenterXAnchor),
            _sprite.WidthAnchor.ConstraintEqualTo(68),
            _sprite.HeightAnchor.ConstraintEqualTo(50),

            _level.BottomAnchor.ConstraintEqualTo(BottomAnchor, -2),
            _level.CenterXAnchor.ConstraintEqualTo(CenterXAnchor),

            _shiny.TopAnchor.ConstraintEqualTo(TopAnchor, 2),
            _shiny.TrailingAnchor.ConstraintEqualTo(TrailingAnchor, -4),
        ]);

        UpdateBackground();
    }

    public void SetPokemon(PKM? pk)
    {
        _occupied = pk is { Species: > 0 };
        _sprite.Image = SpriteProvider.ForEntity(pk);
        if (_occupied)
        {
            _level.StringValue = pk!.IsEgg ? "EGG" : $"Lv{pk.CurrentLevel}";
            _shiny.Hidden = !pk.IsShiny;
        }
        else
        {
            _level.StringValue = string.Empty;
            _shiny.Hidden = true;
        }
        UpdateBackground();
    }

    public bool Selected
    {
        get => _selected;
        set { _selected = value; UpdateBackground(); }
    }

    private void UpdateBackground()
    {
        CGColor bg;
        if (_selected)
            bg = NSColor.SelectedContentBackground.ColorWithAlphaComponent(0.85f).CGColor;
        else if (_occupied)
            bg = NSColor.QuaternaryLabel.ColorWithAlphaComponent(0.18f).CGColor;
        else
            bg = NSColor.QuaternaryLabel.ColorWithAlphaComponent(0.07f).CGColor;
        Layer!.BackgroundColor = bg;
    }

    public override void MouseDown(NSEvent theEvent) => OnClick?.Invoke(SlotIndex);
}
