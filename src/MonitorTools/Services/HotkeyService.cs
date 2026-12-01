using System.Windows.Input;
using System.Windows.Interop;
using MonitorTools.Models;
using MonitorTools.Native;

namespace MonitorTools.Services;

/// <summary>Genel kısayol tuşları (RegisterHotKey). Uygulama arka plandayken de çalışır.</summary>
public sealed class HotkeyService : IDisposable
{
    private const int FirstId = 0x4D54;

    private readonly IntPtr _hwnd;
    private readonly HwndSource? _source;
    private readonly Dictionary<int, HotkeyBinding> _registered = [];

    public HotkeyService(IntPtr hwnd)
    {
        _hwnd = hwnd;
        _source = HwndSource.FromHwnd(hwnd);
        _source?.AddHook(WndProc);
    }

    public event Action<HotkeyBinding>? Pressed;

    /// <summary>Tüm kısayolları yeniden kaydeder; başka bir uygulamanın kullandığı kısayollar döner.</summary>
    public IReadOnlyList<HotkeyBinding> Register(IEnumerable<HotkeyBinding> bindings)
    {
        UnregisterAll();
        var failed = new List<HotkeyBinding>();
        var id = FirstId;

        foreach (var binding in bindings.Where(b => b.Enabled && b.Key != Key.None))
        {
            var vk = (uint)KeyInterop.VirtualKeyFromKey(binding.Key);
            if (NativeMethods.RegisterHotKey(_hwnd, id, ToNative(binding.Modifiers) | NativeMethods.MOD_NOREPEAT, vk))
                _registered[id++] = binding;
            else
                failed.Add(binding);
        }

        return failed;
    }

    public static uint ToNative(ModifierKeys modifiers)
    {
        uint result = 0;
        if (modifiers.HasFlag(ModifierKeys.Alt)) result |= NativeMethods.MOD_ALT;
        if (modifiers.HasFlag(ModifierKeys.Control)) result |= NativeMethods.MOD_CONTROL;
        if (modifiers.HasFlag(ModifierKeys.Shift)) result |= NativeMethods.MOD_SHIFT;
        if (modifiers.HasFlag(ModifierKeys.Windows)) result |= NativeMethods.MOD_WIN;
        return result;
    }

    /// <summary>"Ctrl + Alt + Up" biçiminde gösterim.</summary>
    public static string Describe(ModifierKeys modifiers, Key key)
    {
        if (key == Key.None)
            return string.Empty;

        var parts = new List<string>();
        if (modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
        if (modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
        if (modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
        if (modifiers.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
        parts.Add(key switch
        {
            Key.Up => "↑",
            Key.Down => "↓",
            Key.Left => "←",
            Key.Right => "→",
            >= Key.D0 and <= Key.D9 => ((int)(key - Key.D0)).ToString(),
            _ => key.ToString(),
        });
        return string.Join(" + ", parts);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_HOTKEY && _registered.TryGetValue(wParam.ToInt32(), out var binding))
        {
            handled = true;
            Pressed?.Invoke(binding);
        }

        return IntPtr.Zero;
    }

    private void UnregisterAll()
    {
        foreach (var id in _registered.Keys)
            NativeMethods.UnregisterHotKey(_hwnd, id);
        _registered.Clear();
    }

    public void Dispose()
    {
        UnregisterAll();
        _source?.RemoveHook(WndProc);
    }
}
