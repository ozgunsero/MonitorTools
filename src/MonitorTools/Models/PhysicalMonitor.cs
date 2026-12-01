namespace MonitorTools.Models;

/// <summary>Bir VCP okumasının sonucu.</summary>
public readonly record struct VcpReading(uint Current, uint Maximum);

/// <summary>
/// Tek bir fiziksel monitör. Her örnek kendi <see cref="Handle"/> değerini ve
/// kendi kilidini taşır; bu sayede bir monitöre giden DDC/CI komutu diğerine karışmaz.
/// </summary>
public sealed class PhysicalMonitor
{
    internal PhysicalMonitor(IntPtr handle, string description, string deviceName, string friendlyName, int width, int height, bool isPrimary)
    {
        Handle = handle;
        Description = description;
        DeviceName = deviceName;
        FriendlyName = friendlyName;
        Width = width;
        Height = height;
        IsPrimary = isPrimary;
    }

    /// <summary>hPhysicalMonitor — yalnızca bu monitöre ait DDC/CI handle'ı.</summary>
    public IntPtr Handle { get; }

    /// <summary>PHYSICAL_MONITOR.szPhysicalMonitorDescription (ör. "Generic PnP Monitor").</summary>
    public string Description { get; }

    /// <summary>GDI aygıt adı (ör. "\\.\DISPLAY1").</summary>
    public string DeviceName { get; }

    /// <summary>EDID'deki monitör adı (ör. "A32 V1.3", "VG248"); okunamazsa boş.</summary>
    public string FriendlyName { get; }

    public int Width { get; }

    public int Height { get; }

    public bool IsPrimary { get; }

    /// <summary>Ayarlarda monitörü tanımlayan anahtar: ad + GDI aygıtı (ör. "VG248#DISPLAY2").</summary>
    public string Key =>
        $"{(string.IsNullOrWhiteSpace(FriendlyName) ? Description : FriendlyName).Trim()}#{DeviceName.Replace(@"\\.\", string.Empty)}";

    /// <summary>DDC/CI hattı aynı anda tek komut taşır; monitör başına sıralama kilidi.</summary>
    internal SemaphoreSlim Gate { get; } = new(1, 1);

    /// <summary>Handle yok edildikten sonra true olur; sonraki çağrılar sessizce reddedilir.</summary>
    internal bool IsClosed { get; set; }
}
