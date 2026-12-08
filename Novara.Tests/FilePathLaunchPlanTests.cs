using System.Text.Json;
using Novara.Models;
using Novara.Services;
using Xunit;

namespace Novara.Tests;



public class FilePathLaunchPlanTests
{
    private const string ExePath = @"C:\apps\tool.exe";

    private static FilePathEntry Entry(
        string path = ExePath,
        string launchArguments = "",
        string workingDirectory = "",
        bool alwaysAdmin = false,
        bool alwaysUseArguments = false)
        => new()
        {
            Name = "tool",
            Path = path,
            LaunchArguments = launchArguments,
            WorkingDirectory = workingDirectory,
            AlwaysAdmin = alwaysAdmin,
            AlwaysUseArguments = alwaysUseArguments,
        };

    [Fact]
    public void OldJsonWithoutLaunchFields_UsesDefaults()
    {
        var entry = JsonSerializer.Deserialize<FilePathEntry>(
            """{"name":"old","path":"C:\\apps\\old.exe"}""",
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        Assert.NotNull(entry);
        Assert.Equal("", entry.LaunchArguments);
        Assert.Equal("", entry.WorkingDirectory);
        Assert.False(entry.AlwaysAdmin);
        Assert.False(entry.AlwaysUseArguments);
    }

    [Fact]
    public void Launch_UsesSavedArgumentsOnlyWhenAlwaysUseArguments()
    {
        var withArguments = FilePathLaunchPlan.Build(
            Entry(launchArguments: "--flag 1", alwaysUseArguments: true), FilePathLaunchAction.Launch, false);
        var withoutArguments = FilePathLaunchPlan.Build(
            Entry(launchArguments: "--flag 1"), FilePathLaunchAction.Launch, false);

        Assert.Equal("--flag 1", withArguments.Arguments);
        Assert.Equal("", withoutArguments.Arguments);
    }

    [Fact]
    public void Launch_UsesAlwaysAdminFlag()
    {
        var normal = FilePathLaunchPlan.Build(Entry(), FilePathLaunchAction.Launch, false);
        var admin = FilePathLaunchPlan.Build(Entry(alwaysAdmin: true), FilePathLaunchAction.Launch, false);

        Assert.False(normal.RunAsAdministrator);
        Assert.True(admin.RunAsAdministrator);
    }

    [Fact]
    public void RunAsAdministrator_ForcesElevationAndFollowsArgumentRule()
    {
        var withArguments = FilePathLaunchPlan.Build(
            Entry(launchArguments: "/x", alwaysUseArguments: true), FilePathLaunchAction.RunAsAdministrator, false);
        var withoutArguments = FilePathLaunchPlan.Build(
            Entry(launchArguments: "/x"), FilePathLaunchAction.RunAsAdministrator, false);

        Assert.True(withArguments.RunAsAdministrator);
        Assert.Equal("/x", withArguments.Arguments);
        Assert.True(withoutArguments.RunAsAdministrator);
        Assert.Equal("", withoutArguments.Arguments);
    }

    [Fact]
    public void RunWithArguments_UsesSavedArgumentsAndAlwaysAdminFlag()
    {
        var planned = FilePathLaunchPlan.Build(
            Entry(launchArguments: "--model deepseek", alwaysAdmin: true), FilePathLaunchAction.RunWithArguments, false);
        var normal = FilePathLaunchPlan.Build(
            Entry(launchArguments: "--model deepseek"), FilePathLaunchAction.RunWithArguments, false);

        Assert.True(planned.CanLaunch);
        Assert.True(planned.RunAsAdministrator);
        Assert.Equal("--model deepseek", planned.Arguments);
        Assert.False(normal.RunAsAdministrator);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void RunWithArguments_WithoutArguments_IsUnavailable(string arguments)
    {
        var planned = FilePathLaunchPlan.Build(
            Entry(launchArguments: arguments), FilePathLaunchAction.RunWithArguments, false);

        Assert.False(planned.CanLaunch);
        Assert.Equal(FilePathLaunchPlan.ArgumentsMissing, planned.FallbackReason);
        Assert.Equal("", planned.Arguments);
    }

    [Fact]
    public void Folder_IgnoresArgumentsWorkingDirectoryAndAdmin()
    {
        var planned = FilePathLaunchPlan.Build(
            Entry(path: @"C:\apps", launchArguments: "/x", workingDirectory: @"C:\missing", alwaysAdmin: true),
            FilePathLaunchAction.Launch, isFolder: true);

        Assert.True(planned.CanLaunch);
        Assert.True(planned.IsFolder);
        Assert.False(planned.RunAsAdministrator);
        Assert.Equal("", planned.Arguments);
        Assert.Equal("", planned.WorkingDirectory);
        Assert.False(planned.WorkingDirectoryFellBack);
    }

    [Fact]
    public void EmptyWorkingDirectory_UsesFileDirectory()
    {
        var planned = FilePathLaunchPlan.Build(Entry(), FilePathLaunchAction.Launch, false);

        Assert.Equal(@"C:\apps", planned.WorkingDirectory);
        Assert.False(planned.WorkingDirectoryFellBack);
        Assert.Null(planned.FallbackReason);
    }

    [Fact]
    public void ExistingWorkingDirectory_IsKept()
    {
        var planned = FilePathLaunchPlan.Build(
            Entry(workingDirectory: @"D:\work"), FilePathLaunchAction.Launch, false, _ => true);

        Assert.Equal(@"D:\work", planned.WorkingDirectory);
        Assert.False(planned.WorkingDirectoryFellBack);
    }

    [Fact]
    public void MissingWorkingDirectory_FallsBackToFileDirectoryWithReason()
    {
        var planned = FilePathLaunchPlan.Build(
            Entry(workingDirectory: @"D:\gone"), FilePathLaunchAction.Launch, false, _ => false);

        Assert.Equal(@"C:\apps", planned.WorkingDirectory);
        Assert.True(planned.WorkingDirectoryFellBack);
        Assert.Equal(FilePathLaunchPlan.WorkingDirectoryMissing, planned.FallbackReason);
    }

    [Fact]
    public void Arguments_ArePassedThroughVerbatim()
    {
        const string arguments = """--name "a b" --path C:\x""";
        var planned = FilePathLaunchPlan.Build(
            Entry(launchArguments: arguments, alwaysUseArguments: true), FilePathLaunchAction.Launch, false);

        Assert.Equal(arguments, planned.Arguments);
    }

    [Fact]
    public void EmptyPath_IsNotLaunchable()
    {
        var planned = FilePathLaunchPlan.Build(Entry(path: ""), FilePathLaunchAction.Launch, false);

        Assert.False(planned.CanLaunch);
        Assert.Equal("", planned.WorkingDirectory);
    }

    [Fact]
    public void FileNameWithoutDirectory_HasNoWorkingDirectory()
    {
        var planned = FilePathLaunchPlan.Build(Entry(path: "tool.exe"), FilePathLaunchAction.Launch, false);

        Assert.True(planned.CanLaunch);
        Assert.Equal("", planned.WorkingDirectory);
    }
}
