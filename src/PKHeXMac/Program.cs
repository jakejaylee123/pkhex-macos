using AppKit;

namespace PKHeXMac;

internal static class Program
{
    private static int Main(string[] args)
    {
        if (Cli.IsCommand(args))
            return Cli.Run(args);

        NSApplication.Init();
        NSApplication.SharedApplication.Delegate = new AppDelegate();
        NSApplication.Main(args);
        return 0;
    }
}
