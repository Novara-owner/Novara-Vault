using System.IO;
using Novara.Models;

namespace Novara.Services;


public enum FilePathLaunchAction
{

    Launch = 0,

    RunAsAdministrator = 1,

    RunWithArguments = 2,
}









public sealed record FilePathLaunchResult(
    bool CanLaunch,
    bool IsFolder,
    bool RunAsAdministrator,
    string Arguments,
    string WorkingDirectory,
    bool WorkingDirectoryFellBack,
    string? FallbackReason);




public static class FilePathLaunchPlan
{

    public const string WorkingDirectoryMissing = "working-directory-missing";


    public const string ArgumentsMissing = "arguments-missing";






    public static FilePathLaunchResult Build(
        FilePathEntry entry,
        FilePathLaunchAction action,
        bool isFolder,
        Func<string, bool>? directoryExists = null)
    {
        ArgumentNullException.ThrowIfNull(entry);
        directoryExists ??= Directory.Exists;

        if (isFolder)
        {
            return new FilePathLaunchResult(
                CanLaunch: !string.IsNullOrWhiteSpace(entry.Path),
                IsFolder: true,
                RunAsAdministrator: false,
                Arguments: "",
                WorkingDirectory: "",
                WorkingDirectoryFellBack: false,
                FallbackReason: null);
        }

        var savedArguments = entry.LaunchArguments ?? "";
        var arguments = action switch
        {
            FilePathLaunchAction.RunWithArguments => savedArguments,
            _ => entry.AlwaysUseArguments ? savedArguments : "",
        };

        if (action == FilePathLaunchAction.RunWithArguments && string.IsNullOrWhiteSpace(arguments))
        {
            return new FilePathLaunchResult(
                CanLaunch: false,
                IsFolder: false,
                RunAsAdministrator: entry.AlwaysAdmin,
                Arguments: "",
                WorkingDirectory: "",
                WorkingDirectoryFellBack: false,
                FallbackReason: ArgumentsMissing);
        }

        var fileDirectory = GetDirectoryOrEmpty(entry.Path);
        var configuredDirectory = entry.WorkingDirectory ?? "";
        var fellBack = false;
        string? fallbackReason = null;
        var workingDirectory = configuredDirectory;

        if (string.IsNullOrWhiteSpace(configuredDirectory))
        {
            workingDirectory = fileDirectory;
        }
        else if (!directoryExists(configuredDirectory))
        {
            workingDirectory = fileDirectory;
            fellBack = true;
            fallbackReason = WorkingDirectoryMissing;
        }

        return new FilePathLaunchResult(
            CanLaunch: !string.IsNullOrWhiteSpace(entry.Path),
            IsFolder: false,
            RunAsAdministrator: action == FilePathLaunchAction.RunAsAdministrator || entry.AlwaysAdmin,
            Arguments: arguments,
            WorkingDirectory: workingDirectory,
            WorkingDirectoryFellBack: fellBack,
            FallbackReason: fallbackReason);
    }

    private static string GetDirectoryOrEmpty(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";
        try
        {
            return Path.GetDirectoryName(path) ?? "";
        }
        catch (ArgumentException)
        {
            return "";
        }
    }
}
