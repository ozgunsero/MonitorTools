using System.Runtime.InteropServices;
using MonitorTools.Native;
using static MonitorTools.Native.DisplayNativeMethods;

namespace MonitorTools.Services;

/// <summary>Bir ekran modu: çözünürlük + yenileme hızı.</summary>
public sealed record DisplayMode(int Width, int Height, int Frequency)
{
    public override string ToString() => $"{Width} × {Height} · {Frequency} Hz";
}

/// <summary>Windows'un bildirdiği HDR durumu.</summary>
public readonly record struct HdrState(bool Supported, bool Enabled);

/// <summary>
/// Windows tarafındaki ekran ayarları: çözünürlük, yenileme hızı ve HDR.
/// Bunlar DDC/CI ile değil işletim sistemi üzerinden değişir ve ekran (\\.\DISPLAYn) başına geçerlidir.
/// </summary>
public static class DisplaySettingsService
{
    /// <summary>Monitörün desteklediği modlar (32 bit renk, interlace olmayan), tekrarsız.</summary>
    public static IReadOnlyList<DisplayMode> GetModes(string deviceName)
    {
        var modes = new HashSet<DisplayMode>();
        var dm = NewDevMode();

        for (var i = 0; EnumDisplaySettingsEx(deviceName, i, ref dm, 0); i++)
        {
            if (IsUsable(dm))
                modes.Add(ToMode(dm));
        }

        return modes
            .OrderByDescending(m => m.Width)
            .ThenByDescending(m => m.Height)
            .ThenByDescending(m => m.Frequency)
            .ToArray();
    }

    public static DisplayMode? GetCurrentMode(string deviceName)
    {
        var dm = NewDevMode();
        return EnumDisplaySettingsEx(deviceName, ENUM_CURRENT_SETTINGS, ref dm, 0) ? ToMode(dm) : null;
    }

    /// <summary>
    /// Modu önce CDS_TEST ile dener, geçerliyse uygular ve kalıcı yapar.
    /// Dönen değer DISP_CHANGE_* kodudur (0 = başarılı).
    /// </summary>
    public static int SetMode(string deviceName, DisplayMode mode, bool testOnly = false)
    {
        var dm = NewDevMode();
        var found = false;

        for (var i = 0; EnumDisplaySettingsEx(deviceName, i, ref dm, 0); i++)
        {
            if (IsUsable(dm) && ToMode(dm) == mode)
            {
                found = true;
                break;
            }
        }

        if (!found)
            return DISP_CHANGE_BADMODE;

        dm.dmFields = DM_PELSWIDTH | DM_PELSHEIGHT | DM_DISPLAYFREQUENCY | DM_BITSPERPEL;

        var test = ChangeDisplaySettingsEx(deviceName, ref dm, IntPtr.Zero, CDS_TEST, IntPtr.Zero);
        if (test != DISP_CHANGE_SUCCESSFUL || testOnly)
            return test;

        return ChangeDisplaySettingsEx(deviceName, ref dm, IntPtr.Zero, CDS_UPDATEREGISTRY, IntPtr.Zero);
    }

    public static string DescribeResult(int code) => code switch
    {
        DISP_CHANGE_SUCCESSFUL => "başarılı",
        DISP_CHANGE_RESTART => "yeniden başlatma gerekiyor",
        DISP_CHANGE_BADMODE => "mod desteklenmiyor",
        -1 => "sürücü modu uygulayamadı",
        -3 => "ayar kaydedilemedi",
        _ => $"hata kodu {code}",
    };

    private static bool IsUsable(DEVMODE dm) =>
        dm.dmBitsPerPel == 32 && (dm.dmDisplayFlags & DM_INTERLACED) == 0 && dm.dmDisplayFrequency > 1;

    private static DisplayMode ToMode(DEVMODE dm) =>
        new((int)dm.dmPelsWidth, (int)dm.dmPelsHeight, (int)dm.dmDisplayFrequency);

    // ───────────────────────────── HDR ─────────────────────────────

    /// <summary>Ekranın HDR desteğini ve açık olup olmadığını okur; bilgi alınamazsa null.</summary>
    public static HdrState? GetHdrState(string deviceName)
    {
        if (!TryGetTarget(deviceName, out var adapterId, out var targetId))
            return null;

        // Windows 11 24H2+: HDR'yi geniş renk gamından ayrı bildirir.
        var info2 = new DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO_2();
        info2.header = Header(DISPLAYCONFIG_DEVICE_INFO_GET_ADVANCED_COLOR_INFO_2,
            Marshal.SizeOf<DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO_2>(), adapterId, targetId);
        if (DisplayConfigGetDeviceInfo(ref info2) == 0)
            return new HdrState((info2.value & 0x10) != 0, (info2.value & 0x20) != 0);

        var info = new DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO();
        info.header = Header(DISPLAYCONFIG_DEVICE_INFO_GET_ADVANCED_COLOR_INFO,
            Marshal.SizeOf<DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO>(), adapterId, targetId);
        if (DisplayConfigGetDeviceInfo(ref info) == 0)
            return new HdrState((info.value & 0x1) != 0, (info.value & 0x2) != 0);

        return null;
    }

    public static bool SetHdr(string deviceName, bool enable)
    {
        if (!TryGetTarget(deviceName, out var adapterId, out var targetId))
            return false;

        var packet = new DISPLAYCONFIG_SET_COLOR_STATE { value = enable ? 1u : 0u };
        var size = Marshal.SizeOf<DISPLAYCONFIG_SET_COLOR_STATE>();

        packet.header = Header(DISPLAYCONFIG_DEVICE_INFO_SET_HDR_STATE, size, adapterId, targetId);
        if (DisplayConfigSetDeviceInfo(ref packet) == 0)
            return true;

        packet.header = Header(DISPLAYCONFIG_DEVICE_INFO_SET_ADVANCED_COLOR_STATE, size, adapterId, targetId);
        return DisplayConfigSetDeviceInfo(ref packet) == 0;
    }

    private static NativeMethods.DISPLAYCONFIG_DEVICE_INFO_HEADER Header(uint type, int size, NativeMethods.LUID adapterId, uint id) =>
        new() { type = type, size = (uint)size, adapterId = adapterId, id = id };

    /// <summary>GDI aygıt adını ("\\.\DISPLAY1") DisplayConfig hedefine (bağdaştırıcı + hedef kimliği) çevirir.</summary>
    private static bool TryGetTarget(string deviceName, out NativeMethods.LUID adapterId, out uint targetId)
    {
        adapterId = default;
        targetId = 0;

        if (NativeMethods.GetDisplayConfigBufferSizes(NativeMethods.QDC_ONLY_ACTIVE_PATHS, out var pathCount, out var modeCount) != 0)
            return false;

        var paths = new NativeMethods.DISPLAYCONFIG_PATH_INFO[pathCount];
        var modes = new NativeMethods.DISPLAYCONFIG_MODE_INFO[modeCount];
        if (NativeMethods.QueryDisplayConfig(NativeMethods.QDC_ONLY_ACTIVE_PATHS, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero) != 0)
            return false;

        for (var i = 0; i < pathCount; i++)
        {
            var source = new NativeMethods.DISPLAYCONFIG_SOURCE_DEVICE_NAME();
            source.header.type = NativeMethods.DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME;
            source.header.size = (uint)Marshal.SizeOf<NativeMethods.DISPLAYCONFIG_SOURCE_DEVICE_NAME>();
            source.header.adapterId = paths[i].sourceInfo.adapterId;
            source.header.id = paths[i].sourceInfo.id;

            if (NativeMethods.DisplayConfigGetDeviceInfo(ref source) == 0
                && string.Equals(source.viewGdiDeviceName, deviceName, StringComparison.OrdinalIgnoreCase))
            {
                adapterId = paths[i].targetInfo.adapterId;
                targetId = paths[i].targetInfo.id;
                return true;
            }
        }

        return false;
    }
}
