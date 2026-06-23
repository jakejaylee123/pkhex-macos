using AppKit;
using Foundation;

namespace PKHeXMac.UI;

/// <summary>Center pane host: shows the trainer panel or the box/party grid per navigation.</summary>
public sealed class CenterViewController : NSViewController
{
    private readonly EditorState _state;
    private readonly TrainerViewController _trainer;
    private readonly BoxGridViewController _grid;
    private NSView _host = null!;
    private NSViewController? _current;

    public CenterViewController(EditorState state)
    {
        _state = state;
        _trainer = new TrainerViewController(state);
        _grid = new BoxGridViewController(state);
        AddChildViewController(_trainer);
        AddChildViewController(_grid);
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

        var target = _state.Section == NavSection.Trainer ? (NSViewController)_trainer : _grid;
        if (ReferenceEquals(_current, target))
            return;

        _current?.View.RemoveFromSuperview();
        _host.AddSubview(target.View);
        Theme.Fill(target.View, _host);
        _current = target;
    }
}
