using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Input;
using MonitorTools.Localization;
using MonitorTools.Models;
using MonitorTools.Services;

namespace MonitorTools.Tests;

public class SunCalculatorTests
{
    [Fact]
    public void IstanbulSummerSolstice()
    {
        var zone = TimeZoneInfo.CreateCustomTimeZone("TRT", TimeSpan.FromHours(3), "TRT", "TRT");
        var (rise, set) = SunCalculator.Calculate(new DateOnly(2026, 6, 21), 41.01, 28.98, zone);

        // Referans: gün doğumu ~05:33, gün batımı ~20:39 (TRT)
        Assert.InRange(rise!.Value.TimeOfDay, new TimeSpan(5, 28, 0), new TimeSpan(5, 38, 0));
        Assert.InRange(set!.Value.TimeOfDay, new TimeSpan(20, 34, 0), new TimeSpan(20, 44, 0));
    }

    [Fact]
    public void PolarNightHasNoSunrise()
    {
        var (rise, set) = SunCalculator.Calculate(new DateOnly(2026, 12, 21), 78.2, 15.6, TimeZoneInfo.Utc);
        Assert.Null(rise);
        Assert.Null(set);
    }

    [Fact]
    public void TimeRuleTriggersAtGivenTime()
    {
        var rule = new ScheduleRule { Trigger = ScheduleTrigger.Time, Time = "21:30" };
        Assert.Equal(new DateTime(2026, 3, 1, 21, 30, 0), SchedulerService.GetTriggerTime(rule, new DateOnly(2026, 3, 1), 0, 0));
    }

    [Fact]
    public void SunsetRuleAppliesOffset()
    {
        var date = new DateOnly(2026, 3, 1);
        var rule = new ScheduleRule { Trigger = ScheduleTrigger.Sunset, OffsetMinutes = -30 };
        var sunset = SunCalculator.Calculate(date, 41, 29).Sunset!.Value;
        Assert.Equal(sunset.AddMinutes(-30), SchedulerService.GetTriggerTime(rule, date, 41, 29));
    }
}

public class StringsTests
{
    private static string SourceRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "MonitorTools")))
            dir = dir.Parent;
        return Path.Combine(dir!.FullName, "src", "MonitorTools");
    }

    [Fact]
    public void EveryKeyUsedInSourceExists()
    {
        var root = SourceRoot();
        var obj = Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar;
        var used = new HashSet<string>();

        foreach (var file in Directory.EnumerateFiles(root, "*.xaml", SearchOption.AllDirectories))
            foreach (Match m in Regex.Matches(File.ReadAllText(file), @"\{l:T ([A-Za-z0-9]+)\}"))
                used.Add(m.Groups[1].Value);

        foreach (var file in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains(obj)))
            foreach (Match m in Regex.Matches(File.ReadAllText(file), "Loc\\.(?:T|F)\\(\"([A-Za-z0-9]+)\""))
                used.Add(m.Groups[1].Value);

        // Çalışma anında oluşturulan anahtarlar
        foreach (var t in Enum.GetNames<ScheduleTrigger>()) used.Add("Trigger" + t);
        foreach (var a in Enum.GetNames<HotkeyAction>()) used.Add("Action" + a);
        for (var i = 0; i < 4; i++) used.Add("Orientation" + i);
        used.Add("HdrOn");
        used.Add("HdrOff");

        Assert.True(used.Count > 100);
        Assert.Empty(used.Where(k => !Strings.Contains(k)).Order());
    }

    [Fact]
    public void BothLanguagesHaveSamePlaceholders()
    {
        foreach (var (key, (tr, en)) in Strings.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(tr), key);
            Assert.False(string.IsNullOrWhiteSpace(en), key);
            var a = Regex.Matches(tr, @"\{\d\}").Select(m => m.Value).Order();
            var b = Regex.Matches(en, @"\{\d\}").Select(m => m.Value).Order();
            Assert.True(a.SequenceEqual(b), $"{key}: placeholders differ");
        }
    }
}

public class LicensingTests
{
    [Fact]
    public void AllLicenseTextsAreEmbedded()
    {
        Assert.Contains("Apache License", Licensing.ProjectLicenseText);
        Assert.Contains("Version 2.0, January 2004", Licensing.ProjectLicenseText);
        Assert.NotEmpty(Licensing.Components);
        foreach (var component in Licensing.Components)
            Assert.Contains("Permission is hereby granted", component.LicenseText);
    }

    [Fact]
    public void ReflowJoinsParagraphLinesButKeepsBreaks()
    {
        var text = Licensing.Reflow("Line one\ncontinues here.\n\nSecond paragraph\n   (a) item\n   (b) item");
        var lines = text.Split(Environment.NewLine);
        Assert.Equal("Line one continues here.", lines[0]);
        Assert.Equal("", lines[1]);
        Assert.Equal("Second paragraph", lines[2]);
        Assert.Equal("   (a) item", lines[3]);
        Assert.Equal("   (b) item", lines[4]);
    }
}

public sealed class SettingsAndCacheTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mt-tests-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void SettingsRoundTrip()
    {
        var service = new SettingsService(_dir);
        service.Current.Theme = AppTheme.Light;
        service.Current.Language = "en";
        service.Current.Profiles.Add(new Profile { Name = "Gece", Monitors = [new MonitorState { Key = "A#DISPLAY1", Brightness = 20, Input = 0x11 }] });
        service.Current.Hotkeys.Add(new HotkeyBinding { Modifiers = ModifierKeys.Control | ModifierKeys.Shift, Key = Key.F5, Action = HotkeyAction.ApplyProfile, Argument = "Gece" });
        service.Save();

        Assert.Contains("\"Light\"", File.ReadAllText(service.FilePath));

        var loaded = new SettingsService(_dir).Current;
        Assert.Equal(AppTheme.Light, loaded.Theme);
        Assert.Equal("en", loaded.Language);
        Assert.Equal(20, loaded.Profiles[0].Monitors[0].Brightness);
        Assert.Equal(0x11u, loaded.Profiles[0].Monitors[0].Input);
        var hotkey = loaded.Hotkeys.Last();
        Assert.Equal(Key.F5, hotkey.Key);
        Assert.Equal(ModifierKeys.Control | ModifierKeys.Shift, hotkey.Modifiers);
        Assert.Equal(HotkeyAction.ApplyProfile, hotkey.Action);
    }

    [Fact]
    public void CorruptSettingsFallBackToDefaults()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, "settings.json"), "{ not json");
        var service = new SettingsService(_dir);
        Assert.Equal(AppTheme.System, service.Current.Theme);
        Assert.True(File.Exists(Path.Combine(_dir, "settings.json.bad")));
    }

    [Fact]
    public void TokenIsEncrypted()
    {
        var service = new SettingsService(_dir);
        service.SetToken("github_pat_secret");
        Assert.DoesNotContain("github_pat_secret", service.Current.Update.EncryptedToken);
        Assert.Equal("github_pat_secret", service.GetToken());
        service.SetToken(null);
        Assert.Null(service.GetToken());
    }

    [Fact]
    public void VcpCacheRoundTrip()
    {
        var cache = new VcpCache(_dir);
        Assert.Null(cache.Load("VG248 / rev:2"));
        cache.Save("VG248 / rev:2", [0x60, 0x10, 0xE1]);
        Assert.Equal(new byte[] { 0x10, 0x60, 0xE1 }, cache.Load("VG248 / rev:2"));
        cache.Clear("VG248 / rev:2");
        Assert.Null(cache.Load("VG248 / rev:2"));
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, true);
        }
        catch (IOException)
        {
        }
    }
}
