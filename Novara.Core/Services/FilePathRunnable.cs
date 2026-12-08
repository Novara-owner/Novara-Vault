using System.IO;

namespace Novara.Services;


public static class FilePathRunnable
{

    private static readonly HashSet<string> RunnableExtensions = new(StringComparer.OrdinalIgnoreCase)
    {

        ".exe", ".msi", ".msix", ".appx", ".com", ".scr", ".cpl", ".msc", ".jar",

        ".bat", ".cmd", ".ps1", ".vbs", ".vbe", ".js", ".jse", ".wsf", ".wsh", ".sh",
        ".py", ".pyw", ".ahk", ".au3",

        ".lnk", ".url",
    };





    public static bool IsRunnable(string? path, bool isFolder)
    {
        if (isFolder || string.IsNullOrWhiteSpace(path)) return false;
        string extension;
        try { extension = Path.GetExtension(path.Trim()); }
        catch (ArgumentException) { return false; }
        return RunnableExtensions.Contains(extension);
    }
}
