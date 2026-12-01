using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MonitorTools.Services;

namespace MonitorTools.ViewModels;

public partial class MainViewModel(MonitorService service, Func<string, string, bool> confirm, Func<string, bool> keepDisplayChange) : ObservableObject
{
    public ObservableCollection<MonitorViewModel> Monitors { get; } = [];

    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _hasNoMonitors;
    [ObservableProperty] private string _statusText = string.Empty;

    /// <summary>Monitörleri yeniden tarar ve her birinin değerlerini okur.</summary>
    [RelayCommand]
    public async Task RefreshAsync()
    {
        if (IsBusy)
            return;

        IsBusy = true;
        StatusText = "Monitörler taranıyor…";

        try
        {
            // Eski kartların bekleyen yazmaları, handle'lar yok edilmeden önce iptal edilir.
            foreach (var old in Monitors)
                old.Detach();
            Monitors.Clear();

            var monitors = await service.RefreshAsync();

            var index = 1;
            foreach (var monitor in monitors)
                Monitors.Add(new MonitorViewModel(service, monitor, index++, confirm, keepDisplayChange));

            HasNoMonitors = Monitors.Count == 0;
            StatusText = HasNoMonitors
                ? "Fiziksel monitör bulunamadı."
                : $"{Monitors.Count} monitör bulundu";

            // Her monitör kendi handle'ı ve kendi kilidiyle, birbirinden bağımsız okunur.
            await Task.WhenAll(Monitors.Select(m => m.LoadAsync()));
        }
        catch (Exception ex)
        {
            StatusText = $"Tarama hatası: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    public void Shutdown()
    {
        foreach (var monitor in Monitors)
            monitor.Detach();
    }
}
