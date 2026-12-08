using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using Novara.Models;

namespace Novara.Services;


public enum FilePathLaunchOutcome
{
    Started = 0,
    FileMissing = 1,
    NoAssociation = 2,
    ElevationCancelled = 3,
    NotLaunchable = 4,
    Failed = 5,
}


public sealed record FilePathLaunchExecution(FilePathLaunchOutcome Outcome, int? Win32Error = null);

public static class FilePathLauncher
{
    public const string AdminVerb = "runas";





    public static ProcessStartInfo BuildStartInfo(FilePathEntry entry, FilePathLaunchResult plan)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(plan);

        var startInfo = new ProcessStartInfo
        {
            FileName = entry.Path,
            UseShellExecute = true,
        };

        if (!string.IsNullOrEmpty(plan.Arguments))
            startInfo.Arguments = plan.Arguments;

        if (!IsShortcut(entry.Path) && !string.IsNullOrEmpty(plan.WorkingDirectory))
            startInfo.WorkingDirectory = plan.WorkingDirectory;

        if (plan.RunAsAdministrator)
            startInfo.Verb = AdminVerb;

        return startInfo;
    }





    public static FilePathLaunchExecution Run(FilePathEntry entry, FilePathLaunchAction action, bool isFolder)
        => Run(entry, FilePathLaunchPlan.Build(entry, action, isFolder), isFolder);



    public static FilePathLaunchExecution Run(FilePathEntry entry, FilePathLaunchResult plan, bool isFolder)
    {
        if (!plan.CanLaunch)
            return new FilePathLaunchExecution(FilePathLaunchOutcome.NotLaunchable);

        if (string.IsNullOrWhiteSpace(entry.Path) ||
            (!File.Exists(entry.Path) && !Directory.Exists(entry.Path)))
        {
            return new FilePathLaunchExecution(FilePathLaunchOutcome.FileMissing);
        }

        try
        {
            using var process = Process.Start(BuildStartInfo(entry, plan));
            return new FilePathLaunchExecution(FilePathLaunchOutcome.Started);
        }
        catch (Win32Exception ex)
        {
            return Classify(ex);
        }
        catch (Exception)
        {
            return new FilePathLaunchExecution(FilePathLaunchOutcome.Failed);
        }
    }





    public static FilePathLaunchExecution Classify(Win32Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        var code = exception.NativeErrorCode;
        var outcome = code switch
        {
            2 or 3 => FilePathLaunchOutcome.FileMissing,
            1155 => FilePathLaunchOutcome.NoAssociation,
            1223 => FilePathLaunchOutcome.ElevationCancelled,
            _ => FilePathLaunchOutcome.Failed,
        };
        return new FilePathLaunchExecution(outcome, code);
    }



    public static bool IsShortcut(string path)
        => path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase);
}
