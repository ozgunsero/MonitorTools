using System.Text;
using MonitorTools.Models;
using MonitorTools.Native;

namespace MonitorTools.Services;

/// <summary>
/// Fiziksel monitörleri tarar ve DDC/CI üzerinden VCP okuma/yazma yapar.
/// Tüm DDC/CI çağrıları <see cref="Task.Run(Action)"/> ile arka planda ve
/// monitör başına sıralı (seri) çalışır.
/// </summary>
public sealed class MonitorService : IDisposable
{
    private const int ReadAttempts = 3;
    private const int WriteAttempts = 2;

    /// <summary>MCCS, ardışık komutlar arasında ~40-50 ms bekleme önerir.</summary>
    private static readonly TimeSpan CommandGap = TimeSpan.FromMilliseconds(50);

    private readonly object _sync = new();

    /// <summary>Her HMONITOR için alınan dizi; DestroyPhysicalMonitors'a aynen geri verilir.</summary>
    private readonly List<NativeMethods.PHYSICAL_MONITOR[]> _nativeArrays = [];
    private readonly List<PhysicalMonitor> _monitors = [];
    private bool _disposed;

    /// <summary>
    /// Önceki handle'ları serbest bırakıp bağlı tüm fiziksel monitörleri yeniden tarar.
    /// </summary>
    public Task<IReadOnlyList<PhysicalMonitor>> RefreshAsync() => Task.Run(Refresh);

    private IReadOnlyList<PhysicalMonitor> Refresh()
    {
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            ReleaseHandles();

            // Callback yalnızca HMONITOR'ları toplar; asıl iş enum bittikten sonra yapılır.
            var logicalMonitors = new List<IntPtr>();
            NativeMethods.MonitorEnumProc callback = (IntPtr hMonitor, IntPtr _, ref NativeMethods.RECT _, IntPtr _) =>
            {
                logicalMonitors.Add(hMonitor);
                return true;
            };
            NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, callback, IntPtr.Zero);
            GC.KeepAlive(callback);

            var friendlyNames = GetFriendlyNames();

            foreach (var hMonitor in logicalMonitors)
            {
                var info = new NativeMethods.MONITORINFOEX
                {
                    cbSize = System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.MONITORINFOEX>(),
                    szDevice = string.Empty,
                };
                var hasInfo = NativeMethods.GetMonitorInfo(hMonitor, ref info);

                if (!NativeMethods.GetNumberOfPhysicalMonitorsFromHMONITOR(hMonitor, out var count) || count == 0)
                    continue;

                var array = new NativeMethods.PHYSICAL_MONITOR[count];
                if (!NativeMethods.GetPhysicalMonitorsFromHMONITOR(hMonitor, count, array))
                    continue;

                _nativeArrays.Add(array);

                foreach (var native in array)
                {
                    _monitors.Add(new PhysicalMonitor(
                        native.hPhysicalMonitor,
                        native.szPhysicalMonitorDescription ?? string.Empty,
                        hasInfo ? info.szDevice : string.Empty,
                        hasInfo && friendlyNames.TryGetValue(info.szDevice, out var friendly) ? friendly : string.Empty,
                        hasInfo ? info.rcMonitor.Width : 0,
                        hasInfo ? info.rcMonitor.Height : 0,
                        hasInfo && (info.dwFlags & NativeMethods.MONITORINFOF_PRIMARY) != 0));
                }
            }

            return _monitors.ToArray();
        }
    }

    /// <summary>
    /// GDI aygıt adı ("\\.\DISPLAY1") → EDID'deki monitör adı eşlemesi.
    /// "Generic PnP Monitor" yerine gerçek model adını verir.
    /// </summary>
    internal static Dictionary<string, string> GetFriendlyNames()
    {
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (NativeMethods.GetDisplayConfigBufferSizes(NativeMethods.QDC_ONLY_ACTIVE_PATHS, out var pathCount, out var modeCount) != 0)
            return names;

        var paths = new NativeMethods.DISPLAYCONFIG_PATH_INFO[pathCount];
        var modes = new NativeMethods.DISPLAYCONFIG_MODE_INFO[modeCount];
        if (NativeMethods.QueryDisplayConfig(NativeMethods.QDC_ONLY_ACTIVE_PATHS, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero) != 0)
            return names;

        for (var i = 0; i < pathCount; i++)
        {
            var source = new NativeMethods.DISPLAYCONFIG_SOURCE_DEVICE_NAME();
            source.header.type = NativeMethods.DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME;
            source.header.size = (uint)System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.DISPLAYCONFIG_SOURCE_DEVICE_NAME>();
            source.header.adapterId = paths[i].sourceInfo.adapterId;
            source.header.id = paths[i].sourceInfo.id;

            var target = new NativeMethods.DISPLAYCONFIG_TARGET_DEVICE_NAME();
            target.header.type = NativeMethods.DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME;
            target.header.size = (uint)System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.DISPLAYCONFIG_TARGET_DEVICE_NAME>();
            target.header.adapterId = paths[i].targetInfo.adapterId;
            target.header.id = paths[i].targetInfo.id;

            if (NativeMethods.DisplayConfigGetDeviceInfo(ref source) == 0
                && NativeMethods.DisplayConfigGetDeviceInfo(ref target) == 0
                && !string.IsNullOrWhiteSpace(target.monitorFriendlyDeviceName))
            {
                names.TryAdd(source.viewGdiDeviceName, target.monitorFriendlyDeviceName.Trim());
            }
        }

        return names;
    }

    /// <summary>
    /// Bağlı ekranların hızlı imzası (handle açmadan). Monitör takılıp çıkarıldığında değişir;
    /// yalnızca çözünürlük değiştiyse aynı kalır.
    /// </summary>
    public static string GetTopologySignature()
    {
        var devices = new List<string>();
        NativeMethods.MonitorEnumProc callback = (IntPtr hMonitor, IntPtr _, ref NativeMethods.RECT _, IntPtr _) =>
        {
            var info = new NativeMethods.MONITORINFOEX
            {
                cbSize = System.Runtime.InteropServices.Marshal.SizeOf<NativeMethods.MONITORINFOEX>(),
                szDevice = string.Empty,
            };
            if (NativeMethods.GetMonitorInfo(hMonitor, ref info))
                devices.Add(info.szDevice);
            return true;
        };
        NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, callback, IntPtr.Zero);
        GC.KeepAlive(callback);

        var names = GetFriendlyNames();
        return string.Join("|", devices.Order(StringComparer.OrdinalIgnoreCase)
            .Select(d => d + "=" + (names.TryGetValue(d, out var n) ? n : string.Empty)));
    }

    /// <summary>VCP kodunun mevcut ve maksimum değerini okur. Desteklenmiyorsa null döner.</summary>
    public Task<VcpReading?> GetVcpAsync(PhysicalMonitor monitor, byte code, int attempts = ReadAttempts) =>
        RunExclusiveAsync<VcpReading?>(monitor, () =>
        {
            for (var attempt = 0; attempt < attempts; attempt++)
            {
                if (NativeMethods.GetVCPFeatureAndVCPFeatureReply(monitor.Handle, code, out _, out var current, out var maximum))
                    return new VcpReading(current, maximum);

                Thread.Sleep(CommandGap);
            }

            return null;
        });

    /// <summary>VCP koduna değer yazar (SetVCPFeature).</summary>
    public Task<bool> SetVcpAsync(PhysicalMonitor monitor, byte code, uint value) =>
        RunExclusiveAsync(monitor, () =>
        {
            // Tanılama: MONITORTOOLS_LOG ortam değişkeni bir dosya yolu ise her yazma oraya kaydedilir.
            if (Environment.GetEnvironmentVariable("MONITORTOOLS_LOG") is { Length: > 0 } logPath)
            {
                System.IO.File.AppendAllText(logPath,
                    $"{DateTime.Now:HH:mm:ss.fff} SET {monitor.DeviceName} 0x{code:X2} = {value}{Environment.NewLine}");
            }

            for (var attempt = 0; attempt < WriteAttempts; attempt++)
            {
                if (NativeMethods.SetVCPFeature(monitor.Handle, code, value))
                    return true;

                Thread.Sleep(CommandGap);
            }

            return false;
        });

    /// <summary>
    /// Monitörün capabilities string'ini okur ve ayrıştırır (ControlMyMonitor'daki
    /// "Possible Values" sütununun kaynağı). Bu çağrı 1-2 saniye sürebilir.
    /// </summary>
    public Task<VcpCapabilities?> GetCapabilitiesAsync(PhysicalMonitor monitor) =>
        RunExclusiveAsync(monitor, () =>
        {
            for (var attempt = 0; attempt < 2; attempt++)
            {
                if (NativeMethods.GetCapabilitiesStringLength(monitor.Handle, out var length) && length > 1)
                {
                    var buffer = new byte[length];
                    if (NativeMethods.CapabilitiesRequestAndCapabilitiesReply(monitor.Handle, buffer, length))
                    {
                        var raw = Encoding.ASCII.GetString(buffer).TrimEnd('\0');
                        return VcpCapabilities.Parse(raw);
                    }
                }

                Thread.Sleep(CommandGap);
            }

            return null;
        });

    /// <summary>
    /// İşi arka plan thread'inde, monitörün kendi kilidi altında çalıştırır.
    /// Handle kapatılmışsa işi hiç başlatmadan varsayılan değeri döndürür.
    /// </summary>
    private static async Task<T?> RunExclusiveAsync<T>(PhysicalMonitor monitor, Func<T?> work)
    {
        await monitor.Gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (monitor.IsClosed)
                return default;

            return await Task.Run(() =>
            {
                var result = work();
                Thread.Sleep(CommandGap); // bir sonraki komuttan önce monitöre nefes aldır
                return result;
            }).ConfigureAwait(false);
        }
        finally
        {
            monitor.Gate.Release();
        }
    }

    /// <summary>
    /// Devam eden komutların bitmesini bekleyip tüm handle'ları
    /// DestroyPhysicalMonitors ile serbest bırakır.
    /// </summary>
    private void ReleaseHandles()
    {
        foreach (var monitor in _monitors)
        {
            // Uçuştaki DDC/CI komutu varsa bitmesini bekle (en fazla 3 sn), sonra kapat.
            var acquired = monitor.Gate.Wait(TimeSpan.FromSeconds(3));
            monitor.IsClosed = true;
            if (acquired)
                monitor.Gate.Release();
        }

        foreach (var array in _nativeArrays)
            NativeMethods.DestroyPhysicalMonitors((uint)array.Length, array);

        _monitors.Clear();
        _nativeArrays.Clear();
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
                return;

            _disposed = true;
            ReleaseHandles();
        }
    }
}
