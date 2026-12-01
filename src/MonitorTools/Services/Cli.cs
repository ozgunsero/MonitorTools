using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using MonitorTools.Models;
using MonitorTools.Native;

namespace MonitorTools.Services;

/// <summary>Komut satırı seçenekleri. Arayüz bayrakları: --tray, --updated.</summary>
public sealed partial class CliOptions
{
    public bool Help { get; private set; }
    public bool List { get; private set; }
    public bool Tray { get; private set; }
    public bool Updated { get; private set; }

    /// <summary>"all" (varsayılan), sıra numarası (1, 2…), DISPLAYn ya da ad parçası.</summary>
    public string Monitor { get; private set; } = "all";

    /// <summary>Mutlak (50) ya da göreli (+10 / -10) yüzde.</summary>
    public string? Brightness { get; private set; }
    public string? Contrast { get; private set; }
    public string? Volume { get; private set; }
    public string? Input { get; private set; }
    public string? Power { get; private set; }
    public string? ColorPreset { get; private set; }
    public List<(byte Code, uint Value)> SetVcp { get; } = [];
    public List<byte> GetVcp { get; } = [];
    public string? Profile { get; private set; }
    public DisplayMode? Mode { get; private set; }
    public DisplayTopology? Topology { get; private set; }

    /// <summary>Monitörlere dokunan bir komut var mı (yoksa arayüz açılır).</summary>
    public bool HasCommand =>
        Help || List || Brightness is not null || Contrast is not null || Volume is not null || Input is not null
        || Power is not null || ColorPreset is not null || SetVcp.Count > 0 || GetVcp.Count > 0 || Profile is not null
        || Mode is not null || Topology is not null;

    public static CliOptions Parse(IReadOnlyList<string> args, out string? error)
    {
        var o = new CliOptions();
        error = null;

        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            string Next()
            {
                if (i + 1 >= args.Count)
                    throw new FormatException($"'{arg}' bir değer bekliyor / expects a value");
                return args[++i];
            }

            try
            {
                switch (arg.ToLowerInvariant())
                {
                    case "-h" or "--help" or "/?" or "-?": o.Help = true; break;
                    case "-l" or "--list": o.List = true; break;
                    case "--tray" or "--minimized": o.Tray = true; break;
                    case "--updated": o.Updated = true; break;
                    case "-m" or "--monitor": o.Monitor = Next(); break;
                    case "-b" or "--brightness": o.Brightness = ValidatePercent(Next()); break;
                    case "-c" or "--contrast": o.Contrast = ValidatePercent(Next()); break;
                    case "-v" or "--volume": o.Volume = ValidatePercent(Next()); break;
                    case "-i" or "--input": o.Input = Next(); break;
                    case "--power": o.Power = Next().ToLowerInvariant(); break;
                    case "--color-preset": o.ColorPreset = Next(); break;
                    case "-p" or "--profile": o.Profile = Next(); break;
                    case "--set-vcp":
                    {
                        var parts = Next().Split('=', 2);
                        if (parts.Length != 2 || !TryCode(parts[0], out var code) || !VcpCodes.TryParseNumber(parts[1], out var value))
                            throw new FormatException("--set-vcp KOD=DEĞER (ör. 10=50, 0xE1=1)");
                        o.SetVcp.Add((code, value));
                        break;
                    }
                    case "--get-vcp":
                    {
                        if (!TryCode(Next(), out var code))
                            throw new FormatException("--get-vcp KOD (ör. 10, 0x60)");
                        o.GetVcp.Add(code);
                        break;
                    }
                    case "--mode":
                    {
                        var match = ModeRegex().Match(Next());
                        if (!match.Success)
                            throw new FormatException("--mode GENİŞLİKxYÜKSEKLİK@HZ (ör. 2560x1440@144)");
                        o.Mode = new DisplayMode(int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture),
                            int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture),
                            int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture));
                        break;
                    }
                    case "--topology":
                        o.Topology = Next().ToLowerInvariant() switch
                        {
                            "extend" => DisplayTopology.Extend,
                            "clone" or "duplicate" => DisplayTopology.Clone,
                            "internal" or "first" => DisplayTopology.Internal,
                            "external" or "second" => DisplayTopology.External,
                            var t => throw new FormatException($"--topology: extend | clone | internal | external ('{t}')"),
                        };
                        break;
                    default:
                        throw new FormatException($"Bilinmeyen seçenek / unknown option: {arg}");
                }
            }
            catch (FormatException ex)
            {
                error = ex.Message;
                return o;
            }
        }

        return o;
    }

    /// <summary>VCP kodları komut satırında onaltılıktır: "10" = 0x10.</summary>
    private static bool TryCode(string text, out byte code)
    {
        code = 0;
        text = text.Trim();
        var hex = text.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? text[2..] : text;
        return byte.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code);
    }

    private static string ValidatePercent(string value)
    {
        var digits = value.TrimStart('+', '-');
        if (!int.TryParse(digits, out var n) || n is < 0 or > 100)
            throw new FormatException($"0–100 ya da ±N bekleniyor / expected 0–100 or ±N: {value}");
        return value;
    }

    /// <summary>Mutlak ya da göreli yüzdeyi ham değere çevirir.</summary>
    public static uint ResolvePercent(string spec, uint current, uint maximum)
    {
        var max = maximum is > 0 and <= 0xFFFF ? maximum : 100;
        var currentPercent = current * 100.0 / max;
        var n = int.Parse(spec.TrimStart('+', '-'), CultureInfo.InvariantCulture);
        var percent = spec.StartsWith('+') ? currentPercent + n
            : spec.StartsWith('-') ? currentPercent - n
            : n;
        return (uint)Math.Round(Math.Clamp(percent, 0, 100) * max / 100.0);
    }

    [GeneratedRegex(@"^(\d+)\s*[xX×]\s*(\d+)\s*@\s*(\d+)$")]
    private static partial Regex ModeRegex();

    public const string HelpText = """
        Monitor Tools — komut satırı / command line

          MonitorTools.exe [seçenekler]

          -l, --list                    Monitörleri ve desteklenen kodları listeler
          -m, --monitor <hedef>         all (varsayılan) | 1, 2… | DISPLAY2 | ad parçası
          -b, --brightness <değer>      Parlaklık %: 50 | +10 | -10
          -c, --contrast <değer>        Kontrast %
          -v, --volume <değer>          Ses %
          -i, --input <giriş>           hdmi1 | hdmi2 | dp1 | dp2 | usbc | 0x11 | 17
              --power <mod>             on | standby | off
              --color-preset <değer>    Renk ön ayarı (ör. 0x05 = 6500 K)
              --set-vcp <kod=değer>     Herhangi bir VCP koduna yazar (kod onaltılık: 10=50)
              --get-vcp <kod>           VCP kodunu okur (onaltılık: 60)
          -p, --profile <ad>            Kayıtlı profili uygular
              --mode <WxH@Hz>           Ekran modu (ör. 2560x1440@144)
              --topology <tür>          extend | clone | internal | external
              --tray                    Arayüzü tepside başlatır
          -h, --help                    Bu yardım

        Örnekler / examples:
          MonitorTools.exe -m 2 -i hdmi1
          MonitorTools.exe -b -10
          MonitorTools.exe -p "Gece"
        """;
}

/// <summary>Arayüz açmadan komutları çalıştırır; çıkış kodu 0 = başarılı.</summary>
public static class CliRunner
{
    public static async Task<int> RunAsync(CliOptions o, string? parseError, TextWriter output)
    {
        if (parseError is not null)
        {
            output.WriteLine("Hata / error: " + parseError);
            output.WriteLine();
            output.WriteLine(CliOptions.HelpText);
            return 2;
        }

        if (o.Help)
        {
            output.WriteLine(CliOptions.HelpText);
            return 0;
        }

        var exit = 0;

        if (o.Topology is { } topology)
        {
            var ok = DisplaySettingsService.SetTopology(topology);
            output.WriteLine($"topology {topology}: {(ok ? "OK" : "FAILED")}");
            if (!ok) exit = 1;
            if (!o.HasMonitorCommand())
                return exit;
            await Task.Delay(2500); // topoloji değişince monitörlerin yeniden görünmesini bekle
        }

        using var service = new MonitorService();
        var monitors = await service.RefreshAsync();
        var targets = Select(monitors, o.Monitor);

        if (o.List)
        {
            for (var i = 0; i < monitors.Count; i++)
            {
                var m = monitors[i];
                var caps = await service.GetCapabilitiesAsync(m);
                var brightness = await service.GetVcpAsync(m, VcpCodes.Brightness);
                var input = await service.GetVcpAsync(m, VcpCodes.InputSelect);
                output.WriteLine($"[{i + 1}] {Name(m)}  {m.DeviceName.Replace(@"\\.\", "")}  {m.Width}x{m.Height}{(m.IsPrimary ? "  primary" : "")}");
                output.WriteLine($"    key: {m.Key}");
                if (caps?.Model is { } model) output.WriteLine($"    model: {model}");
                if (brightness is { } b) output.WriteLine($"    brightness: {b.Current}/{b.Maximum}");
                if (input is { } inp) output.WriteLine($"    input: {VcpCodes.GetInputName(inp.Current & 0xFF)} (0x{inp.Current & 0xFF:X2})");
                if (caps is not null) output.WriteLine($"    vcp: {string.Join(' ', caps.Codes.Select(c => c.ToString("X2")))}");
            }
        }

        if (targets.Count == 0 && o.HasMonitorCommand())
        {
            output.WriteLine($"Monitör bulunamadı / no monitor matched: {o.Monitor}");
            return 3;
        }

        if (o.Profile is { } profileName)
        {
            var settings = new SettingsService();
            var profile = settings.Current.Profiles.FirstOrDefault(p => string.Equals(p.Name, profileName, StringComparison.OrdinalIgnoreCase));
            if (profile is null)
            {
                output.WriteLine($"Profil yok / no such profile: {profileName}");
                return 4;
            }

            foreach (var state in profile.Monitors)
            {
                var monitor = monitors.FirstOrDefault(m => m.Key == state.Key)
                              ?? monitors.FirstOrDefault(m => Name(m) == state.Name);
                if (monitor is null)
                    continue;

                async Task Write(byte code, uint? value)
                {
                    if (value is { } v && !await service.SetVcpAsync(monitor, code, v))
                        exit = 1;
                }

                await Write(VcpCodes.Brightness, (uint?)state.Brightness);
                await Write(VcpCodes.Contrast, (uint?)state.Contrast);
                await Write(VcpCodes.AudioVolume, (uint?)state.Volume);
                await Write(VcpCodes.ColorPreset, state.ColorPreset);
                await Write(VcpCodes.InputSelect, state.Input);
                if (profile.IncludeDisplayMode && state is { Width: { } w, Height: { } h, Frequency: { } f })
                    DisplaySettingsService.SetMode(monitor.DeviceName, new DisplayMode(w, h, f));
                if (profile.IncludeDisplayMode && state.Hdr is { } hdr)
                    DisplaySettingsService.SetHdr(monitor.DeviceName, hdr);
                output.WriteLine($"{Name(monitor)}: profile '{profile.Name}' applied");
            }
        }

        foreach (var monitor in targets)
        {
            var name = Name(monitor);

            async Task Percent(byte code, string? spec, string label)
            {
                if (spec is null)
                    return;
                var reading = await service.GetVcpAsync(monitor, code);
                if (reading is not { } r)
                {
                    output.WriteLine($"{name}: {label} not supported");
                    exit = 1;
                    return;
                }

                var value = CliOptions.ResolvePercent(spec, r.Current, r.Maximum);
                var ok = await service.SetVcpAsync(monitor, code, value);
                output.WriteLine($"{name}: {label} = {value}{(ok ? "" : "  FAILED")}");
                if (!ok) exit = 1;
            }

            await Percent(VcpCodes.Brightness, o.Brightness, "brightness");
            await Percent(VcpCodes.Contrast, o.Contrast, "contrast");
            await Percent(VcpCodes.AudioVolume, o.Volume, "volume");

            async Task Raw(byte code, uint value, string label)
            {
                var ok = await service.SetVcpAsync(monitor, code, value);
                output.WriteLine($"{name}: {label} = 0x{value:X2}{(ok ? "" : "  FAILED")}");
                if (!ok) exit = 1;
            }

            if (o.Input is { } inputText)
            {
                if (VcpCodes.TryParseInput(inputText, out var input))
                    await Raw(VcpCodes.InputSelect, input, "input");
                else
                {
                    output.WriteLine($"Bilinmeyen giriş / unknown input: {inputText}");
                    exit = 2;
                }
            }

            if (o.Power is { } power)
            {
                uint? value = power switch { "on" => 1, "standby" => 2, "off" => 4, "hardoff" => 5, _ => null };
                if (value is { } v)
                    await Raw(VcpCodes.PowerMode, v, "power");
                else
                {
                    output.WriteLine("--power: on | standby | off");
                    exit = 2;
                }
            }

            if (o.ColorPreset is { } presetText && VcpCodes.TryParseNumber(presetText, out var preset))
                await Raw(VcpCodes.ColorPreset, preset, "color-preset");

            foreach (var (code, value) in o.SetVcp)
                await Raw(code, value, $"vcp 0x{code:X2}");

            foreach (var code in o.GetVcp)
            {
                var reading = await service.GetVcpAsync(monitor, code);
                output.WriteLine(reading is { } r
                    ? $"{name}: vcp 0x{code:X2} = {r.Current} (max {r.Maximum})"
                    : $"{name}: vcp 0x{code:X2} = no reply");
            }

            if (o.Mode is { } mode)
            {
                var result = DisplaySettingsService.SetMode(monitor.DeviceName, mode);
                output.WriteLine($"{name}: mode {mode} {(result == 0 ? "OK" : $"FAILED ({result})")}");
                if (result != 0) exit = 1;
            }
        }

        return exit;
    }

    private static bool HasMonitorCommand(this CliOptions o) =>
        o.Brightness is not null || o.Contrast is not null || o.Volume is not null || o.Input is not null || o.Power is not null
        || o.ColorPreset is not null || o.SetVcp.Count > 0 || o.GetVcp.Count > 0 || o.Mode is not null || o.Profile is not null || o.List;

    private static string Name(PhysicalMonitor m) =>
        !string.IsNullOrWhiteSpace(m.FriendlyName) ? m.FriendlyName : m.Description;

    /// <summary>"all", sıra numarası, DISPLAYn ya da ad parçasıyla monitör seçer.</summary>
    public static IReadOnlyList<PhysicalMonitor> Select(IReadOnlyList<PhysicalMonitor> monitors, string spec)
    {
        if (string.IsNullOrWhiteSpace(spec) || spec.Equals("all", StringComparison.OrdinalIgnoreCase))
            return monitors;

        if (int.TryParse(spec, out var index))
            return index >= 1 && index <= monitors.Count ? [monitors[index - 1]] : [];

        return monitors.Where(m =>
                m.DeviceName.Replace(@"\\.\", "").Equals(spec, StringComparison.OrdinalIgnoreCase)
                || Name(m).Contains(spec, StringComparison.OrdinalIgnoreCase))
            .ToArray();
    }

    /// <summary>GUI alt sistemli exe'de çıktı için üst konsola bağlanır.</summary>
    public static TextWriter AttachConsole()
    {
        if (NativeMethods.AttachConsole(NativeMethods.ATTACH_PARENT_PROCESS))
        {
            var writer = new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true };
            Console.SetOut(writer);
            writer.WriteLine();
            return writer;
        }

        return TextWriter.Null;
    }
}
