using AppKit;
using Foundation;
using ObjCRuntime;
using PKHeXMac.UI;

namespace PKHeXMac;

[Register("AppDelegate")]
public sealed class AppDelegate : NSApplicationDelegate
{
    private readonly EditorState _state = new();
    private MainWindowController? _main;

    public override void DidFinishLaunching(NSNotification notification)
    {
        NSApplication.SharedApplication.ActivationPolicy = NSApplicationActivationPolicy.Regular;
        BuildMenu();

        _main = new MainWindowController(_state);
        _main.ShowWindow(this);
        _main.Window?.MakeKeyAndOrderFront(this);

        NSApplication.SharedApplication.Activate();

        // Convenience: open a save passed via PKHEX_OPEN (terminal launches / smoke tests).
        var preset = Environment.GetEnvironmentVariable("PKHEX_OPEN");
        if (!string.IsNullOrEmpty(preset) && File.Exists(preset))
        {
            try
            {
                _state.Load(preset);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[gui] load failed: {ex.Message}");
            }
        }
    }

    public override bool ApplicationShouldTerminateAfterLastWindowClosed(NSApplication sender) => true;

    // ---- Commands (routed from the menu + toolbar via the responder chain) ----

    [Export("openDocument:")]
    public void OpenDocument(NSObject sender)
    {
        var panel = NSOpenPanel.OpenPanel;
        panel.CanChooseFiles = true;
        panel.CanChooseDirectories = false;
        panel.AllowsMultipleSelection = false;
        panel.Title = "Open Pokémon Save File";
        panel.Prompt = "Open";

        if (panel.RunModal() != 1 || panel.Url?.Path is not { } path)
            return;

        try
        {
            _state.Load(path);
        }
        catch (Exception ex)
        {
            ShowError("Could not open save file", ex.Message);
        }
    }

    [Export("saveDocument:")]
    public void SaveDocument(NSObject sender)
    {
        if (!_state.HasSave)
            return;
        if (_state.FilePath is { } path)
            TrySave(path);
        else
            SaveDocumentAs(sender);
    }

    [Export("saveDocumentAs:")]
    public void SaveDocumentAs(NSObject sender)
    {
        if (!_state.HasSave)
            return;

        var panel = NSSavePanel.SavePanel;
        panel.Title = "Save Pokémon Save File";
        panel.Prompt = "Save";
        if (_state.FilePath is { } current)
            panel.NameFieldStringValue = Path.GetFileName(current);

        if (panel.RunModal() != 1 || panel.Url?.Path is not { } path)
            return;

        TrySave(path);
    }

    private void TrySave(string path)
    {
        try
        {
            _state.SaveTo(path);
        }
        catch (Exception ex)
        {
            ShowError("Could not save file", ex.Message);
        }
    }

    private static void ShowError(string message, string detail)
    {
        var alert = new NSAlert
        {
            AlertStyle = NSAlertStyle.Warning,
            MessageText = message,
            InformativeText = detail,
        };
        alert.RunModal();
    }

    private void BuildMenu()
    {
        var menubar = new NSMenu();

        var appItem = new NSMenuItem();
        menubar.AddItem(appItem);
        var appMenu = new NSMenu();
        appItem.Submenu = appMenu;
        appMenu.AddItem(new NSMenuItem("About PKHeX for macOS", new Selector("orderFrontStandardAboutPanel:"), ""));
        appMenu.AddItem(NSMenuItem.SeparatorItem);
        appMenu.AddItem(new NSMenuItem("Hide PKHeX", new Selector("hide:"), "h"));
        appMenu.AddItem(new NSMenuItem("Quit PKHeX", new Selector("terminate:"), "q"));

        var fileItem = new NSMenuItem();
        menubar.AddItem(fileItem);
        var fileMenu = new NSMenu("File");
        fileItem.Submenu = fileMenu;
        fileMenu.AddItem(new NSMenuItem("Open…", new Selector("openDocument:"), "o"));
        fileMenu.AddItem(NSMenuItem.SeparatorItem);
        fileMenu.AddItem(new NSMenuItem("Save", new Selector("saveDocument:"), "s"));
        var saveAs = new NSMenuItem("Save As…", new Selector("saveDocumentAs:"), "S");
        saveAs.KeyEquivalentModifierMask = NSEventModifierMask.CommandKeyMask | NSEventModifierMask.ShiftKeyMask;
        fileMenu.AddItem(saveAs);

        var editItem = new NSMenuItem();
        menubar.AddItem(editItem);
        var editMenu = new NSMenu("Edit");
        editItem.Submenu = editMenu;
        editMenu.AddItem(new NSMenuItem("Undo", new Selector("undo:"), "z"));
        editMenu.AddItem(new NSMenuItem("Cut", new Selector("cut:"), "x"));
        editMenu.AddItem(new NSMenuItem("Copy", new Selector("copy:"), "c"));
        editMenu.AddItem(new NSMenuItem("Paste", new Selector("paste:"), "v"));
        editMenu.AddItem(new NSMenuItem("Select All", new Selector("selectAll:"), "a"));

        var windowItem = new NSMenuItem();
        menubar.AddItem(windowItem);
        var windowMenu = new NSMenu("Window");
        windowItem.Submenu = windowMenu;
        windowMenu.AddItem(new NSMenuItem("Minimize", new Selector("performMiniaturize:"), "m"));
        windowMenu.AddItem(new NSMenuItem("Zoom", new Selector("performZoom:"), ""));
        NSApplication.SharedApplication.WindowsMenu = windowMenu;

        NSApplication.SharedApplication.MainMenu = menubar;
    }
}
