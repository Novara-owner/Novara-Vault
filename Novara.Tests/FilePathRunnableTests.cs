using Novara.Services;
using Xunit;

namespace Novara.Tests;


public class FilePathRunnableTests
{
    [Theory]
    [InlineData(@"C:\apps\tool.exe")]
    [InlineData(@"C:\apps\setup.msi")]
    [InlineData(@"C:\apps\pkg.msix")]
    [InlineData(@"C:\apps\pkg.appx")]
    [InlineData(@"C:\apps\legacy.com")]
    [InlineData(@"C:\apps\screensaver.scr")]
    [InlineData(@"C:\apps\panel.cpl")]
    [InlineData(@"C:\apps\console.msc")]
    [InlineData(@"C:\apps\tool.jar")]
    [InlineData(@"C:\apps\run.bat")]
    [InlineData(@"C:\apps\run.cmd")]
    [InlineData(@"C:\apps\run.ps1")]
    [InlineData(@"C:\apps\run.vbs")]
    [InlineData(@"C:\apps\run.vbe")]
    [InlineData(@"C:\apps\run.js")]
    [InlineData(@"C:\apps\run.jse")]
    [InlineData(@"C:\apps\run.wsf")]
    [InlineData(@"C:\apps\run.wsh")]
    [InlineData(@"C:\apps\run.sh")]
    [InlineData(@"C:\apps\run.py")]
    [InlineData(@"C:\apps\run.pyw")]
    [InlineData(@"C:\apps\run.ahk")]
    [InlineData(@"C:\apps\run.au3")]
    [InlineData(@"C:\apps\link.lnk")]
    [InlineData(@"C:\apps\link.url")]
    public void RunnableExtensions_AreRunnable(string path)
        => Assert.True(FilePathRunnable.IsRunnable(path, isFolder: false));

    [Theory]
    [InlineData(@"C:\apps\TOOL.EXE")]
    [InlineData(@"C:\apps\Run.Ps1")]
    [InlineData(@"C:\apps\Link.LNK")]
    public void Matching_IsCaseInsensitive(string path)
        => Assert.True(FilePathRunnable.IsRunnable(path, isFolder: false));

    [Theory]
    [InlineData(@"C:\docs\readme.txt")]
    [InlineData(@"C:\docs\image.png")]
    [InlineData(@"C:\docs\archive.zip")]
    [InlineData(@"C:\docs\server.reg")]
    [InlineData(@"C:\docs\module.psm1")]
    [InlineData(@"C:\docs\library.dll")]
    [InlineData(@"C:\docs\app.apk")]
    [InlineData(@"C:\docs\app.ipa")]
    [InlineData(@"C:\docs\disc.iso")]
    [InlineData(@"C:\docs\no-extension")]
    public void NonRunnableTypes_StayHidden(string path)
        => Assert.False(FilePathRunnable.IsRunnable(path, isFolder: false));

    [Theory]
    [InlineData(@"C:\apps\tool.exe")]
    [InlineData(@"C:\apps\run.ps1")]
    public void Folder_IsNeverRunnable(string path)
        => Assert.False(FilePathRunnable.IsRunnable(path, isFolder: true));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void EmptyPath_IsNotRunnable(string path)
        => Assert.False(FilePathRunnable.IsRunnable(path, isFolder: false));

    [Fact]
    public void TrailingWhitespace_IsTrimmed()
        => Assert.True(FilePathRunnable.IsRunnable(@"C:\apps\tool.exe  ", isFolder: false));
}
