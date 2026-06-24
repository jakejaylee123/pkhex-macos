using AppKit;
using CoreGraphics;
using Foundation;

namespace PKHeXMac.UI;

/// <summary>Hosts the unified-toolbar window with a glass sidebar / center / inspector split view.</summary>
public sealed class MainWindowController : NSWindowController
{
    private static readonly NSString OpenId = new("open");
    private static readonly NSString SaveId = new("save");

    private readonly EditorState _state;
    private NSSplitViewItem _inspector = null!;

    public MainWindowController(EditorState state)
        : base(BuildWindow())
    {
        _state = state;

        var split = new NSSplitViewController();

        var sidebar = NSSplitViewItem.CreateSidebar(new SidebarViewController(_state));
        sidebar.MinimumThickness = 210;
        sidebar.MaximumThickness = 300;
        split.AddSplitViewItem(sidebar);

        var center = NSSplitViewItem.FromViewController(new CenterViewController(_state));
        center.MinimumThickness = 420;
        split.AddSplitViewItem(center);

        _inspector = NSSplitViewItem.CreateInspector(new DetailViewController(_state));
        _inspector.MinimumThickness = 320;
        _inspector.MaximumThickness = 420;
        split.AddSplitViewItem(_inspector);

        Window!.ContentViewController = split;

        var toolbar = new NSToolbar("main.toolbar")
        {
            Delegate = new ToolbarDelegate(),
            DisplayMode = NSToolbarDisplayMode.Icon,
            AllowsUserCustomization = false,
        };
        Window.Toolbar = toolbar;

        _state.DirtyChanged += UpdateChrome;
        _state.SaveLoaded += UpdateChrome;
        _state.NavigationChanged += UpdateInspector;
        _state.SaveLoaded += UpdateInspector;
        UpdateChrome();
        UpdateInspector();
    }

    // The inspector only edits Pokémon, so hide it on the non-Pokémon pages.
    private void UpdateInspector()
        => _inspector.Collapsed = _state.Section is NavSection.Trainer or NavSection.Items or NavSection.MysteryGifts or NavSection.EventFlags;

    private static NSWindow BuildWindow()
    {
        // FullSizeContentView lets the NSSplitViewController extend the sidebar up under the
        // title bar / traffic lights (the Finder full-height sidebar look).
        const NSWindowStyle style = NSWindowStyle.Titled | NSWindowStyle.Closable
            | NSWindowStyle.Miniaturizable | NSWindowStyle.Resizable
            | NSWindowStyle.UnifiedTitleAndToolbar | NSWindowStyle.FullSizeContentView;
        var window = new NSWindow(new CGRect(0, 0, 1080, 720), style, NSBackingStore.Buffered, false)
        {
            Title = "PKHeX for macOS",
            ToolbarStyle = NSWindowToolbarStyle.Unified,
            TitlebarAppearsTransparent = true,
            TitlebarSeparatorStyle = NSTitlebarSeparatorStyle.Automatic,
        };
        window.FrameAutosaveName = "PKHeXMacMainWindow";
        window.MinSize = new CGSize(960, 640);
        return window;
    }

    private void UpdateChrome()
    {
        if (Window is null)
            return;
        var name = _state.FilePath is { } p ? Path.GetFileName(p) : null;
        Window.Title = name is null ? "PKHeX for macOS" : $"{name} — PKHeX";
        Window.DocumentEdited = _state.IsDirty;
        if (_state.FilePath is { } path)
            Window.RepresentedFilename = path;
    }

    private sealed class ToolbarDelegate : NSToolbarDelegate
    {
        public override string[] DefaultItemIdentifiers(NSToolbar toolbar)
            => [OpenId, SaveId, NSToolbar.NSToolbarFlexibleSpaceItemIdentifier];

        public override string[] AllowedItemIdentifiers(NSToolbar toolbar)
            => [OpenId, SaveId, NSToolbar.NSToolbarFlexibleSpaceItemIdentifier];

        public override NSToolbarItem? WillInsertItem(NSToolbar toolbar, string itemIdentifier, bool willBeInserted)
        {
            if (itemIdentifier == OpenId)
                return Item(OpenId, "Open", "folder", new ObjCRuntime.Selector("openDocument:"));
            if (itemIdentifier == SaveId)
                return Item(SaveId, "Save", "square.and.arrow.down", new ObjCRuntime.Selector("saveDocument:"));
            return null;
        }

        private static NSToolbarItem Item(NSString id, string label, string symbol, ObjCRuntime.Selector action)
        {
            return new NSToolbarItem(id)
            {
                Label = label,
                ToolTip = label,
                Image = NSImage.GetSystemSymbol(symbol, label),
                Target = null,
                Action = action,
                Bordered = true,
            };
        }
    }
}
