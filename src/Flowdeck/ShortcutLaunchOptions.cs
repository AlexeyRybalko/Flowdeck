using System;
using System.IO;

namespace Flowdeck;

public sealed record ShortcutLaunchOptions(string Arguments, string WorkingDirectory, bool LaunchMinimized)
{
    public static ShortcutLaunchOptions Read(object shortcut)
    {
        dynamic link = shortcut;
        int style = link.WindowStyle;
        return new ShortcutLaunchOptions(link.Arguments ?? string.Empty,
            link.WorkingDirectory ?? string.Empty, style == 7 || style == 2);
    }

    public void ApplyTo(AppItem app)
    {
        app.Arguments = Arguments;
        app.WorkingDirectory = WorkingDirectory;
        app.LaunchMinimized = LaunchMinimized;
    }

    public void Write(object shortcut, string fallbackDirectory)
    {
        dynamic link = shortcut;
        link.Arguments = Arguments ?? string.Empty;
        link.WorkingDirectory = string.IsNullOrWhiteSpace(WorkingDirectory) ? fallbackDirectory : WorkingDirectory;
        link.WindowStyle = LaunchMinimized ? 7 : 1;
    }

    public bool Matches(AppItem app, string targetPath)
    {
        return app.FilePath.Equals(targetPath, StringComparison.OrdinalIgnoreCase)
            && string.Equals(app.Arguments ?? string.Empty, Arguments, StringComparison.Ordinal)
            && string.Equals(EffectiveDirectory(app.WorkingDirectory, app.FilePath),
                EffectiveDirectory(WorkingDirectory, targetPath), StringComparison.OrdinalIgnoreCase);
    }

    private static string EffectiveDirectory(string directory, string target)
    {
        return string.IsNullOrWhiteSpace(directory) ? Path.GetDirectoryName(target) ?? string.Empty : directory;
    }
}
