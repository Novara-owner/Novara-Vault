using System.ComponentModel;
using Novara.Models;
using Novara.Services;
using Xunit;

namespace Novara.Tests;


public class FilePathLauncherTests
{
    private const string ExePath = @"C:\apps\tool.exe";
    private const string ShortcutPath = @"C:\apps\tool.lnk";
    private const string Ps1Path = @"C:\apps\script.ps1";


    private static string ExpectedPowerShellPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32",
        "WindowsPowerShell", "v1.0", "powershell.exe");

    private static FilePathEntry Entry(string path, string launchArguments = "",
        string workingDirectory = "", bool alwaysAdmin = false, bool alwaysUseArguments = false)
        => new()
        {
            Name = "tool",
            Path = path,
            LaunchArguments = launchArguments,
            WorkingDirectory = workingDirectory,
            AlwaysAdmin = alwaysAdmin,
            AlwaysUseArguments = alwaysUseArguments,
        };

    private static FilePathLaunchResult Plan(FilePathEntry entry, FilePathLaunchAction action,
        bool isFolder = false, bool directoryExists = true)
        => FilePathLaunchPlan.Build(entry, action, isFolder, _ => directoryExists);

    [Fact]
    public void Launch_BuildsShellStartInfo()
    {
        var entry = Entry(ExePath);
        var info = FilePathLauncher.BuildStartInfo(entry, Plan(entry, FilePathLaunchAction.Launch));

        Assert.Equal(ExePath, info.FileName);
        Assert.True(info.UseShellExecute);
        Assert.Equal("", info.Arguments);
        Assert.Equal(@"C:\apps", info.WorkingDirectory);
        Assert.Equal("", info.Verb);
    }

    [Fact]
    public void Launch_WithArgumentsAndAdmin_SetsArgumentsAndRunAsVerb()
    {
        var entry = Entry(ExePath, launchArguments: "--flag 1", alwaysAdmin: true, alwaysUseArguments: true);
        var info = FilePathLauncher.BuildStartInfo(entry, Plan(entry, FilePathLaunchAction.Launch));

        Assert.Equal("--flag 1", info.Arguments);
        Assert.Equal(FilePathLauncher.AdminVerb, info.Verb);
    }

    [Fact]
    public void RunAsAdministrator_SetsRunAsVerb()
    {
        var entry = Entry(ExePath);
        var info = FilePathLauncher.BuildStartInfo(entry, Plan(entry, FilePathLaunchAction.RunAsAdministrator));

        Assert.Equal(FilePathLauncher.AdminVerb, info.Verb);
        Assert.Equal("", info.Arguments);
    }

    [Fact]
    public void RunWithArguments_UsesArgumentsAndAlwaysAdmin()
    {
        var entry = Entry(ExePath, launchArguments: "--model x", alwaysAdmin: true);
        var info = FilePathLauncher.BuildStartInfo(entry, Plan(entry, FilePathLaunchAction.RunWithArguments));

        Assert.Equal("--model x", info.Arguments);
        Assert.Equal(FilePathLauncher.AdminVerb, info.Verb);
    }

    [Fact]
    public void Shortcut_DoesNotOverrideItsOwnWorkingDirectory()
    {
        var entry = Entry(ShortcutPath, workingDirectory: @"D:\work");
        var info = FilePathLauncher.BuildStartInfo(entry, Plan(entry, FilePathLaunchAction.Launch));

        Assert.Equal("", info.WorkingDirectory);
        Assert.Equal(ShortcutPath, info.FileName);
    }

    [Fact]
    public void Folder_LaunchesThroughShellWithoutArguments()
    {
        var entry = Entry(@"C:\apps", launchArguments: "/x", alwaysAdmin: true);
        var info = FilePathLauncher.BuildStartInfo(entry, Plan(entry, FilePathLaunchAction.Launch, isFolder: true));

        Assert.Equal(@"C:\apps", info.FileName);
        Assert.Equal("", info.Arguments);
        Assert.Equal("", info.WorkingDirectory);
        Assert.Equal("", info.Verb);
    }

    [Fact]
    public void PowerShellScript_Launch_UsesPowerShellFileInvocation()
    {
        var entry = Entry(Ps1Path);
        var info = FilePathLauncher.BuildStartInfo(entry, Plan(entry, FilePathLaunchAction.Launch));


        Assert.Equal(ExpectedPowerShellPath, info.FileName, ignoreCase: true);
        Assert.True(info.UseShellExecute);
        Assert.Equal("-NoProfile -ExecutionPolicy Bypass -File \"C:\\apps\\script.ps1\"", info.Arguments);
        Assert.Equal(@"C:\apps", info.WorkingDirectory);
        Assert.Equal("", info.Verb);
    }

    [Fact]
    public void PowerShellScript_PathWithSpaces_IsQuoted()
    {
        var entry = Entry(@"C:\my apps\my script.ps1");
        var info = FilePathLauncher.BuildStartInfo(entry, Plan(entry, FilePathLaunchAction.Launch));

        Assert.Equal("-NoProfile -ExecutionPolicy Bypass -File \"C:\\my apps\\my script.ps1\"", info.Arguments);
        Assert.Equal(@"C:\my apps", info.WorkingDirectory);
    }

    [Fact]
    public void PowerShellScript_WithArgumentsAndAdmin_AppendsArgumentsAndRunAsVerb()
    {
        var entry = Entry(Ps1Path, launchArguments: "--mode fast", workingDirectory: @"D:\work",
            alwaysAdmin: true, alwaysUseArguments: true);
        var info = FilePathLauncher.BuildStartInfo(entry, Plan(entry, FilePathLaunchAction.Launch));

        Assert.Equal(ExpectedPowerShellPath, info.FileName, ignoreCase: true);
        Assert.Equal("-NoProfile -ExecutionPolicy Bypass -File \"C:\\apps\\script.ps1\" --mode fast", info.Arguments);
        Assert.Equal(@"D:\work", info.WorkingDirectory);
        Assert.Equal(FilePathLauncher.AdminVerb, info.Verb);
    }

    [Fact]
    public void PowerShellScript_RunWithArguments_AppendsArgumentsOnDemand()
    {
        var entry = Entry(Ps1Path, launchArguments: "-x 1");
        var info = FilePathLauncher.BuildStartInfo(entry, Plan(entry, FilePathLaunchAction.RunWithArguments));

        Assert.Equal("-NoProfile -ExecutionPolicy Bypass -File \"C:\\apps\\script.ps1\" -x 1", info.Arguments);
    }

    [Fact]
    public void PowerShellScript_ExtensionMatchIsCaseInsensitive()
    {
        var entry = Entry(@"C:\apps\SCRIPT.PS1");
        var info = FilePathLauncher.BuildStartInfo(entry, Plan(entry, FilePathLaunchAction.Launch));

        Assert.Equal(ExpectedPowerShellPath, info.FileName, ignoreCase: true);
    }

    [Fact]
    public void PowerShellScript_TrailingWhitespace_IsTrimmedInInvocation()
    {

        var entry = Entry(@"C:\apps\script.ps1   ");
        var info = FilePathLauncher.BuildStartInfo(entry, Plan(entry, FilePathLaunchAction.Launch));

        Assert.Equal(ExpectedPowerShellPath, info.FileName, ignoreCase: true);
        Assert.Equal("-NoProfile -ExecutionPolicy Bypass -File \"C:\\apps\\script.ps1\"", info.Arguments);
    }

    [Fact]
    public void FolderNamedLikePowerShellScript_IsNotIntercepted()
    {
        var entry = Entry(@"C:\apps\folder.ps1");
        var info = FilePathLauncher.BuildStartInfo(entry, Plan(entry, FilePathLaunchAction.Launch, isFolder: true));

        Assert.Equal(@"C:\apps\folder.ps1", info.FileName);
        Assert.Equal("", info.Arguments);
    }

    [Theory]
    [InlineData(2, FilePathLaunchOutcome.FileMissing)]
    [InlineData(3, FilePathLaunchOutcome.FileMissing)]
    [InlineData(1155, FilePathLaunchOutcome.NoAssociation)]
    [InlineData(1223, FilePathLaunchOutcome.ElevationCancelled)]
    [InlineData(5, FilePathLaunchOutcome.Failed)]
    public void Classify_MapsWin32Codes(int code, FilePathLaunchOutcome expected)
    {
        var result = FilePathLauncher.Classify(new Win32Exception(code));

        Assert.Equal(expected, result.Outcome);
        Assert.Equal(code, result.Win32Error);
    }

    [Fact]
    public void Run_MissingPath_IsRejectedBeforeProcessStart()
    {
        var entry = Entry(@"C:\does-not-exist\tool.exe");

        var result = FilePathLauncher.Run(entry, FilePathLaunchAction.Launch, isFolder: false);

        Assert.Equal(FilePathLaunchOutcome.FileMissing, result.Outcome);
    }

    [Fact]
    public void Run_WithArgumentsWithoutArguments_IsNotLaunchable()
    {
        var entry = Entry(ExePath);

        var result = FilePathLauncher.Run(entry, FilePathLaunchAction.RunWithArguments, isFolder: false);

        Assert.Equal(FilePathLaunchOutcome.NotLaunchable, result.Outcome);
    }
}
