using System.Runtime.InteropServices;
using MonitorTools.Localization;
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

/// <summary>Ekran ölçeği (%): geçerli, Windows'un önerdiği ve seçilebilir değerler.</summary>
public sealed record DpiScaleInfo(int Current, int Recommended, IReadOnlyList<int> Available);

public enum DisplayTopology
{
    Extend,
    Clone,
    Internal,
    External,
}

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
        DISP_CHANGE_SUCCESSFUL => Loc.T("DispOk"),
        DISP_CHANGE_RESTART => Loc.T("DispRestart"),
        DISP_CHANGE_BADMODE => Loc.T("DispBadMode"),
        -1 => Loc.T("DispFailed"),
        -3 => Loc.T("DispNotSaved"),
        _ => Loc.F("DispErrorCode", code),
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

    // ───────────────────────────── SDR içerik parlaklığı (HDR açıkken) ─────────────────────────────

    /// <summary>HDR açıkken SDR içeriğin beyaz seviyesi (nit); okunamazsa null.</summary>
    public static int? GetSdrWhiteNits(string deviceName)
    {
        if (!TryGetTarget(deviceName, out var adapterId, out var targetId))
            return null;

        var packet = new DISPLAYCONFIG_SDR_WHITE_LEVEL();
        packet.header = Header(DISPLAYCONFIG_DEVICE_INFO_GET_SDR_WHITE_LEVEL,
            Marshal.SizeOf<DISPLAYCONFIG_SDR_WHITE_LEVEL>(), adapterId, targetId);
        return DisplayConfigGetDeviceInfo(ref packet) == 0 ? (int)Math.Round(packet.SDRWhiteLevel * 80.0 / 1000) : null;
    }

    /// <summary>SDR içerik parlaklığını ayarlar (80–480 nit). Belgelenmemiş API; desteklenmezse false.</summary>
    public static bool SetSdrWhiteNits(string deviceName, int nits)
    {
        if (!TryGetTarget(deviceName, out var adapterId, out var targetId))
            return false;

        var packet = new DISPLAYCONFIG_SET_SDR_WHITE_LEVEL
        {
            SDRWhiteLevel = (uint)Math.Round(Math.Clamp(nits, 80, 480) * 1000.0 / 80),
            finalValue = 1,
        };
        packet.header = Header(DISPLAYCONFIG_DEVICE_INFO_SET_SDR_WHITE_LEVEL,
            Marshal.SizeOf<DISPLAYCONFIG_SET_SDR_WHITE_LEVEL>(), adapterId, targetId);
        return DisplayConfigSetDeviceInfo(ref packet) == 0;
    }

    // ───────────────────────────── Ölçekleme (DPI) ─────────────────────────────

    /// <summary>Windows'un ölçek adımları (%); önerilen değer bu listede bir indekstir.</summary>
    public static readonly int[] DpiSteps = [100, 125, 150, 175, 200, 225, 250, 300, 350, 400, 450, 500];

    /// <summary>Geçerli ve önerilen ölçek ile seçilebilir değerler; okunamazsa null.</summary>
    public static DpiScaleInfo? GetDpiScale(string deviceName)
    {
        if (!TryGetSource(deviceName, out var adapterId, out var sourceId))
            return null;

        var packet = new DISPLAYCONFIG_SOURCE_DPI_SCALE_GET();
        packet.header = Header(DISPLAYCONFIG_DEVICE_INFO_GET_DPI_SCALE,
            Marshal.SizeOf<DISPLAYCONFIG_SOURCE_DPI_SCALE_GET>(), adapterId, sourceId);
        if (DisplayConfigGetDeviceInfo(ref packet) != 0)
            return null;

        var recommended = Math.Abs(packet.minScaleRel);
        int Clamp(int index) => Math.Clamp(index, 0, DpiSteps.Length - 1);
        var current = Clamp(recommended + packet.curScaleRel);
        var max = Clamp(recommended + packet.maxScaleRel);
        var available = DpiSteps[..(max + 1)];
        return new DpiScaleInfo(DpiSteps[current], DpiSteps[Clamp(recommended)], available);
    }

    public static bool SetDpiScale(string deviceName, int percent)
    {
        if (!TryGetSource(deviceName, out var adapterId, out var sourceId))
            return false;

        var get = new DISPLAYCONFIG_SOURCE_DPI_SCALE_GET();
        get.header = Header(DISPLAYCONFIG_DEVICE_INFO_GET_DPI_SCALE,
            Marshal.SizeOf<DISPLAYCONFIG_SOURCE_DPI_SCALE_GET>(), adapterId, sourceId);
        if (DisplayConfigGetDeviceInfo(ref get) != 0)
            return false;

        var target = Array.IndexOf(DpiSteps, percent);
        if (target < 0)
            return false;

        var recommended = Math.Abs(get.minScaleRel);
        var set = new DISPLAYCONFIG_SOURCE_DPI_SCALE_SET { scaleRel = target - recommended };
        set.header = Header(DISPLAYCONFIG_DEVICE_INFO_SET_DPI_SCALE,
            Marshal.SizeOf<DISPLAYCONFIG_SOURCE_DPI_SCALE_SET>(), adapterId, sourceId);
        return DisplayConfigSetDeviceInfo(ref set) == 0;
    }

    // ───────────────────────────── Yön ─────────────────────────────

    /// <summary>0 = yatay, 1 = dikey (90°), 2 = ters yatay, 3 = ters dikey; okunamazsa null.</summary>
    public static int? GetOrientation(string deviceName)
    {
        var dm = NewDevMode();
        return EnumDisplaySettingsEx(deviceName, ENUM_CURRENT_SETTINGS, ref dm, 0) ? (int)dm.dmDisplayOrientation : null;
    }

    public static int SetOrientation(string deviceName, int orientation)
    {
        var dm = NewDevMode();
        if (!EnumDisplaySettingsEx(deviceName, ENUM_CURRENT_SETTINGS, ref dm, 0))
            return DISP_CHANGE_BADMODE;

        var wasPortrait = dm.dmDisplayOrientation % 2 == 1;
        var willBePortrait = orientation % 2 == 1;
        if (wasPortrait != willBePortrait)
            (dm.dmPelsWidth, dm.dmPelsHeight) = (dm.dmPelsHeight, dm.dmPelsWidth);

        dm.dmDisplayOrientation = (uint)Math.Clamp(orientation, 0, 3);
        dm.dmFields = DM_DISPLAYORIENTATION | DM_PELSWIDTH | DM_PELSHEIGHT;
        return ChangeDisplaySettingsEx(deviceName, ref dm, IntPtr.Zero, CDS_UPDATEREGISTRY, IntPtr.Zero);
    }

    // ───────────────────────────── Birincil ekran, devre dışı bırakma, topoloji ─────────────────────────────

    /// <summary>Masaüstüne bağlı ekranların GDI adları.</summary>
    public static IReadOnlyList<string> GetAttachedDevices()
    {
        var result = new List<string>();
        var device = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
        for (uint i = 0; EnumDisplayDevices(null, i, ref device, 0); i++)
        {
            if ((device.StateFlags & DISPLAY_DEVICE_ATTACHED_TO_DESKTOP) != 0)
                result.Add(device.DeviceName);
            device.cb = Marshal.SizeOf<DISPLAY_DEVICE>();
        }

        return result;
    }

    /// <summary>
    /// Ekranı birincil yapar: tüm ekranlar, hedefin sol üst köşesi (0,0) olacak biçimde kaydırılır.
    /// </summary>
    public static int SetPrimary(string deviceName)
    {
        var target = NewDevMode();
        if (!EnumDisplaySettingsEx(deviceName, ENUM_CURRENT_SETTINGS, ref target, 0))
            return DISP_CHANGE_BADMODE;

        var offsetX = target.dmPositionX;
        var offsetY = target.dmPositionY;

        foreach (var name in GetAttachedDevices())
        {
            var dm = NewDevMode();
            if (!EnumDisplaySettingsEx(name, ENUM_CURRENT_SETTINGS, ref dm, 0))
                continue;

            dm.dmPositionX -= offsetX;
            dm.dmPositionY -= offsetY;
            dm.dmFields = DM_POSITION;
            var flags = CDS_UPDATEREGISTRY | CDS_NORESET;
            if (string.Equals(name, deviceName, StringComparison.OrdinalIgnoreCase))
                flags |= CDS_SET_PRIMARY;

            var result = ChangeDisplaySettingsEx(name, ref dm, IntPtr.Zero, flags, IntPtr.Zero);
            if (result != DISP_CHANGE_SUCCESSFUL)
                return result;
        }

        return ChangeDisplaySettingsExApply(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero);
    }

    /// <summary>Ekranı masaüstünden ayırır. Birincil ya da tek ekran ayrılamaz.</summary>
    public static int Detach(string deviceName)
    {
        if (GetAttachedDevices().Count < 2)
            return DISP_CHANGE_BADMODE;

        var dm = NewDevMode();
        dm.dmFields = DM_POSITION | DM_PELSWIDTH | DM_PELSHEIGHT;
        var result = ChangeDisplaySettingsEx(deviceName, ref dm, IntPtr.Zero, CDS_UPDATEREGISTRY | CDS_NORESET, IntPtr.Zero);
        return result != DISP_CHANGE_SUCCESSFUL
            ? result
            : ChangeDisplaySettingsExApply(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero);
    }

    /// <summary>Win+P eşdeğeri: Genişlet / Çoğalt / Yalnızca birinci / Yalnızca ikinci ekran.</summary>
    public static bool SetTopology(DisplayTopology topology)
    {
        var flag = topology switch
        {
            DisplayTopology.Clone => SDC_TOPOLOGY_CLONE,
            DisplayTopology.Internal => SDC_TOPOLOGY_INTERNAL,
            DisplayTopology.External => SDC_TOPOLOGY_EXTERNAL,
            _ => SDC_TOPOLOGY_EXTEND,
        };
        return SetDisplayConfig(0, IntPtr.Zero, 0, IntPtr.Zero, SDC_APPLY | flag) == 0;
    }

    /// <summary>GDI aygıt adını DisplayConfig kaynağına (bağdaştırıcı + kaynak kimliği) çevirir.</summary>
    private static bool TryGetSource(string deviceName, out NativeMethods.LUID adapterId, out uint sourceId)
    {
        adapterId = default;
        sourceId = 0;
        if (!TryFindPath(deviceName, out var path))
            return false;

        adapterId = path.sourceInfo.adapterId;
        sourceId = path.sourceInfo.id;
        return true;
    }

    /// <summary>GDI aygıt adını ("\\.\DISPLAY1") DisplayConfig hedefine (bağdaştırıcı + hedef kimliği) çevirir.</summary>
    private static bool TryGetTarget(string deviceName, out NativeMethods.LUID adapterId, out uint targetId)
    {
        adapterId = default;
        targetId = 0;
        if (!TryFindPath(deviceName, out var path))
            return false;

        adapterId = path.targetInfo.adapterId;
        targetId = path.targetInfo.id;
        return true;
    }

    private static bool TryFindPath(string deviceName, out NativeMethods.DISPLAYCONFIG_PATH_INFO found)
    {
        found = default;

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
                found = paths[i];
                return true;
            }
        }

        return false;
    }
}
