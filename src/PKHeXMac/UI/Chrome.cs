using AppKit;
using CoreGraphics;

namespace PKHeXMac.UI;

/// <summary>Shared page chrome: a vertically scrolling content area with a title or hero header.</summary>
public static class Chrome
{
    private static readonly nfloat Inset = 20;

    public static NSView ScrollPage(string title, NSView page)
        => Build(Theme.Title(title, 24), page);

    public static NSView ScrollPageHero(NSView hero, NSView page)
        => Build(hero, page);

    private static NSView Build(NSView header, NSView page)
    {
        var container = new NSView { TranslatesAutoresizingMaskIntoConstraints = false };
        header.TranslatesAutoresizingMaskIntoConstraints = false;
        page.TranslatesAutoresizingMaskIntoConstraints = false;
        container.AddSubview(header);
        container.AddSubview(page);

        NSLayoutConstraint.ActivateConstraints(
        [
            header.TopAnchor.ConstraintEqualTo(container.TopAnchor, Inset),
            header.LeadingAnchor.ConstraintEqualTo(container.LeadingAnchor, Inset),
            header.TrailingAnchor.ConstraintEqualTo(container.TrailingAnchor, -Inset),

            page.TopAnchor.ConstraintEqualTo(header.BottomAnchor, 18),
            page.LeadingAnchor.ConstraintEqualTo(container.LeadingAnchor, Inset),
            page.TrailingAnchor.ConstraintEqualTo(container.TrailingAnchor, -Inset),
            page.BottomAnchor.ConstraintLessThanOrEqualTo(container.BottomAnchor, -24),
        ]);

        var scroll = new NSScrollView
        {
            DocumentView = container,
            HasVerticalScroller = true,
            DrawsBackground = false,
            AutohidesScrollers = true,
            TranslatesAutoresizingMaskIntoConstraints = false,
        };
        container.WidthAnchor.ConstraintEqualTo(scroll.ContentView.WidthAnchor).Active = true;

        var root = new NSView { TranslatesAutoresizingMaskIntoConstraints = false };
        root.AddSubview(scroll);
        NSLayoutConstraint.ActivateConstraints(
        [
            scroll.TopAnchor.ConstraintEqualTo(root.SafeAreaLayoutGuide.TopAnchor),
            scroll.LeadingAnchor.ConstraintEqualTo(root.LeadingAnchor),
            scroll.TrailingAnchor.ConstraintEqualTo(root.TrailingAnchor),
            scroll.BottomAnchor.ConstraintEqualTo(root.BottomAnchor),
        ]);
        return root;
    }
}
