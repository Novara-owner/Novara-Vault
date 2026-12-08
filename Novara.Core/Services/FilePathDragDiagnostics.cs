namespace Novara.Services;


public static class FilePathDragDiagnostics
{
    public const string DialogOpen = "dialog-open";
    public const string Elevated = "elevated";
    public const string ShellFormats = "shell-formats";
    public const string Environment = "environment";


    public static bool IsElevatedLevel(string? integrityLevel)
        => string.Equals(integrityLevel, "High", StringComparison.OrdinalIgnoreCase)
           || string.Equals(integrityLevel, "System", StringComparison.OrdinalIgnoreCase)
           || string.Equals(integrityLevel, "Protected", StringComparison.OrdinalIgnoreCase);


    public static string LevelFromRid(uint rid) => rid switch
    {
        >= 0x5000 => "Protected",
        >= 0x4000 => "System",
        >= 0x3000 => "High",
        >= 0x2000 => "Medium",
        >= 0x1000 => "Low",
        _ => "Untrusted",
    };







    public static string? Classify(bool dialogOpen, bool hasStorageItems, bool hasAnyFormats, string? integrityLevel)
    {
        if (hasStorageItems) return dialogOpen ? DialogOpen : null;
        if (dialogOpen) return DialogOpen;
        if (IsElevatedLevel(integrityLevel)) return Elevated;
        return hasAnyFormats ? ShellFormats : Environment;
    }
}
