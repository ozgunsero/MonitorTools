using MonitorTools.Models;
using MonitorTools.Services;

namespace MonitorTools.Tests;

public class VcpCapabilitiesTests
{
    [Fact]
    public void ParsesCodesValuesAndModel()
    {
        var caps = VcpCapabilities.Parse("(prot(monitor)type(lcd)model(VG248)cmds(01 02 03)vcp(10 12 14(05 06 08 0B) 60(03 11 0F) 62)mccs_ver(2.1))");

        Assert.NotNull(caps);
        Assert.Equal("VG248", caps!.Model);
        Assert.Equal(new byte[] { 0x10, 0x12, 0x14, 0x60, 0x62 }, caps.Codes);
        Assert.Equal(new uint[] { 0x05, 0x06, 0x08, 0x0B }, caps.GetValues(0x14));
        Assert.Equal(new uint[] { 0x03, 0x11, 0x0F }, caps.GetValues(0x60));
        Assert.Empty(caps.GetValues(0x10));
        Assert.False(caps.Supports(0x16));
    }

    [Fact]
    public void ParsesWithoutSpaces()
    {
        var caps = VcpCapabilities.Parse("(vcp(101214(0506)60(0F11))model(A32))");

        Assert.NotNull(caps);
        Assert.Equal(new byte[] { 0x10, 0x12, 0x14, 0x60 }, caps!.Codes);
        Assert.Equal(new uint[] { 0x05, 0x06 }, caps.GetValues(0x14));
        Assert.Equal("A32", caps.Model);
    }

    [Fact]
    public void IgnoresSimilarlyNamedSections()
    {
        var caps = VcpCapabilities.Parse("(vcpname(10(Brightness))vcp(10 12))");
        Assert.Equal(new byte[] { 0x10, 0x12 }, caps!.Codes);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("(prot(monitor)model(X))")]
    public void ReturnsNullWithoutVcpSection(string? raw) => Assert.Null(VcpCapabilities.Parse(raw));

    [Fact]
    public void ToleratesUnclosedParenthesis()
    {
        var caps = VcpCapabilities.Parse("(vcp(10 12 60(11 0F");
        Assert.Equal(new byte[] { 0x10, 0x12, 0x60 }, caps!.Codes);
        Assert.Equal(new uint[] { 0x11, 0x0F }, caps.GetValues(0x60));
    }
}

public class VcpCodesTests
{
    [Theory]
    [InlineData("15", 15u)]
    [InlineData("0x0F", 15u)]
    [InlineData("0Fh", 15u)]
    [InlineData(" 255 ", 255u)]
    public void ParsesNumbers(string text, uint expected)
    {
        Assert.True(VcpCodes.TryParseNumber(text, out var value));
        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("0xZZ")]
    public void RejectsInvalidNumbers(string text) => Assert.False(VcpCodes.TryParseNumber(text, out _));

    [Theory]
    [InlineData("HDMI 1", 0x11u)]
    [InlineData("hdmi1", 0x11u)]
    [InlineData("dp2", 0x10u)]
    [InlineData("DisplayPort 1", 0x0Fu)]
    [InlineData("usbc", 0x1Bu)]
    [InlineData("0x12", 0x12u)]
    public void ParsesInputNames(string text, uint expected)
    {
        Assert.True(VcpCodes.TryParseInput(text, out var value));
        Assert.Equal(expected, value);
    }

    [Fact]
    public void FactoryResetAndPowerAreDangerous()
    {
        Assert.True(VcpCodes.IsDangerous(VcpCodes.FactoryReset));
        Assert.True(VcpCodes.IsDangerous(VcpCodes.PowerMode));
        Assert.False(VcpCodes.IsDangerous(VcpCodes.Brightness));
    }
}

public class UpdateServiceTests
{
    [Theory]
    [InlineData("v2.1.0", 2, 1, 0)]
    [InlineData("2.1", 2, 1, 0)]
    [InlineData("V3.0.0-beta.1", 3, 0, 0)]
    [InlineData("v10", 10, 0, 0)]
    public void ParsesTags(string tag, int major, int minor, int build)
    {
        Assert.True(UpdateService.TryParseVersion(tag, out var version));
        Assert.Equal(new Version(major, minor, build), version);
    }

    [Theory]
    [InlineData("")]
    [InlineData("latest")]
    public void RejectsBadTags(string tag) => Assert.False(UpdateService.TryParseVersion(tag, out _));

    [Fact]
    public void NewerVersionIsDetected()
    {
        var info = new UpdateInfo(new Version(2, 0, 1), "v2.0.1", "", "", "", null);
        Assert.True(info.IsNewerThan(new Version(2, 0, 0)));
        Assert.False(info.IsNewerThan(new Version(2, 0, 1)));
    }

    [Fact]
    public void PrefersWinX64Executable()
    {
        var asset = UpdateService.PickAsset(
        [
            new ReleaseAsset("source.zip", 1, "a", null),
            new ReleaseAsset("MonitorTools.exe", 1, "b", null),
            new ReleaseAsset("MonitorTools-win-x64.exe", 1, "c", null),
        ]);
        Assert.Equal("MonitorTools-win-x64.exe", asset?.Name);
        Assert.Null(UpdateService.PickAsset([new ReleaseAsset("notes.txt", 1, "a", null)]));
    }
}

public class CliTests
{
    [Fact]
    public void ParsesMonitorCommands()
    {
        var o = CliOptions.Parse(["-m", "2", "-i", "hdmi1", "-b", "+10", "--set-vcp", "E1=1", "--get-vcp", "60", "--mode", "2560x1440@144"], out var error);

        Assert.Null(error);
        Assert.True(o.HasCommand);
        Assert.Equal("2", o.Monitor);
        Assert.Equal("hdmi1", o.Input);
        Assert.Equal("+10", o.Brightness);
        Assert.Equal((byte)0xE1, o.SetVcp[0].Code);
        Assert.Equal(1u, o.SetVcp[0].Value);
        Assert.Equal((byte)0x60, o.GetVcp[0]);
        Assert.Equal(new DisplayMode(2560, 1440, 144), o.Mode);
    }

    [Fact]
    public void GuiFlagsAreNotCommands()
    {
        var o = CliOptions.Parse(["--tray"], out var error);
        Assert.Null(error);
        Assert.True(o.Tray);
        Assert.False(o.HasCommand);
    }

    [Theory]
    [InlineData("--brightness", "150")]
    [InlineData("--bogus", "1")]
    [InlineData("--mode", "big")]
    [InlineData("--topology", "sideways")]
    public void ReportsErrors(string option, string value)
    {
        CliOptions.Parse([option, value], out var error);
        Assert.NotNull(error);
    }

    [Theory]
    [InlineData("50", 30u, 100u, 50u)]
    [InlineData("+10", 30u, 100u, 40u)]
    [InlineData("-50", 30u, 100u, 0u)]
    [InlineData("50", 0u, 200u, 100u)]
    public void ResolvesPercent(string spec, uint current, uint max, uint expected) =>
        Assert.Equal(expected, CliOptions.ResolvePercent(spec, current, max));
}
