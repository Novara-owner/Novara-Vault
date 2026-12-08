using Novara.Services;
using Xunit;

namespace Novara.Tests;


public class FilePathDragDiagnosticsTests
{
    [Fact]
    public void StorageItems_AreAccepted()
        => Assert.Null(FilePathDragDiagnostics.Classify(false, true, true, "Medium"));

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    public void OpenDialog_BlocksTheDrop(bool hasStorageItems, bool hasAnyFormats)
        => Assert.Equal(FilePathDragDiagnostics.DialogOpen,
            FilePathDragDiagnostics.Classify(true, hasStorageItems, hasAnyFormats, "Medium"));

    [Theory]
    [InlineData("High")]
    [InlineData("System")]
    [InlineData("Protected")]
    [InlineData("high")]
    public void ElevatedProcess_IsReportedAsUipi(string level)
        => Assert.Equal(FilePathDragDiagnostics.Elevated,
            FilePathDragDiagnostics.Classify(false, false, true, level));

    [Fact]
    public void OtherShellFormats_AreReportedAsShell()
        => Assert.Equal(FilePathDragDiagnostics.ShellFormats,
            FilePathDragDiagnostics.Classify(false, false, true, "Medium"));

    [Fact]
    public void NoFormats_IsReportedAsEnvironment()
        => Assert.Equal(FilePathDragDiagnostics.Environment,
            FilePathDragDiagnostics.Classify(false, false, false, "Medium"));

    [Theory]
    [InlineData("High", true)]
    [InlineData("System", true)]
    [InlineData("Protected", true)]
    [InlineData("Medium", false)]
    [InlineData("Low", false)]
    [InlineData("Unknown", false)]
    [InlineData(null, false)]
    public void IntegrityLevels_AreClassified(string? level, bool elevated)
        => Assert.Equal(elevated, FilePathDragDiagnostics.IsElevatedLevel(level));

    [Theory]
    [InlineData(0x0000u, "Untrusted")]
    [InlineData(0x1000u, "Low")]
    [InlineData(0x2000u, "Medium")]
    [InlineData(0x2100u, "Medium")]
    [InlineData(0x3000u, "High")]
    [InlineData(0x4000u, "System")]
    [InlineData(0x5000u, "Protected")]
    public void IntegrityRids_MapToWindowsLevels(uint rid, string expected)
        => Assert.Equal(expected, FilePathDragDiagnostics.LevelFromRid(rid));
}
