using AppKit;
using Foundation;

namespace PKHeXMac.UI;

/// <summary>Center pane host: shows the trainer panel or the box/party grid per navigation.</summary>
public sealed class CenterViewController : NSViewController
{
    private readonly EditorState _state;
    private readonly TrainerViewController _trainer;
    private readonly BoxGridViewController _grid;
    private readonly MysteryGiftViewController _gifts;
    private readonly GiftInjectViewController _giftInject;
    private readonly ItemsViewController _items;
    private readonly EventFlagsViewController _eventFlags;
    private NSView _host = null!;
    private NSViewController? _current;

    public CenterViewController(EditorState state)
    {
        _state = state;
        _trainer = new TrainerViewController(state);
        _grid = new BoxGridViewController(state);
        _gifts = new MysteryGiftViewController(state);
        _giftInject = new GiftInjectViewController(state);
        _items = new ItemsViewController(state);
        _eventFlags = new EventFlagsViewController(state);
        AddChildViewController(_trainer);
        AddChildViewController(_grid);
        AddChildViewController(_gifts);
        AddChildViewController(_giftInject);
        AddChildViewController(_items);
        AddChildViewController(_eventFlags);
        _state.NavigationChanged += Update;
        _state.SaveLoaded += Update;
    }

    public override void LoadView()
    {
        var root = new NSView { TranslatesAutoresizingMaskIntoConstraints = false };
        var bg = Theme.Material(NSVisualEffectMaterial.UnderWindowBackground);
        root.AddSubview(bg);
        Theme.Fill(bg, root);

        _host = new NSView { TranslatesAutoresizingMaskIntoConstraints = false };
        root.AddSubview(_host);
        Theme.Fill(_host, root);

        View = root;
        Update();
    }

    private void Update()
    {
        if (_host is null)
            return;

        NSViewController target = _state.Section switch
        {
            NavSection.Trainer => _trainer,
            NavSection.Items => _items,
            NavSection.EventFlags => _eventFlags,
            // Gen 4–7 use the album editor; Gen 8/9 have no album, so use the convert-and-inject page.
            NavSection.MysteryGifts => _state.SupportsMysteryGifts ? _gifts : _giftInject,
            _ => _grid,
        };
        if (ReferenceEquals(_current, target))
            return;

        _current?.View.RemoveFromSuperview();
        _host.AddSubview(target.View);
        Theme.Fill(target.View, _host);
        _current = target;
    }
}
