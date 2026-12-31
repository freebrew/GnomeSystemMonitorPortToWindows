using System.Reflection;
using System.Windows;
using System.Windows.Input;
using SystemMonitor.Models;
using SystemMonitor.Services;

namespace SystemMonitor;

public partial class SettingsWindow : Window
{
    private readonly SettingsService _settingsService;

    internal SettingsWindow(SettingsService settingsService)
    {
        InitializeComponent();
        _settingsService = settingsService;

        var settings = settingsService.Load();
        StartWithWindowsCheckBox.IsChecked = StartupRegistration.IsEnabled();
        UpdateIntervalSlider.Value = settings.UpdateInterval;
        ShowCpuCheckBox.IsChecked = settings.ShowCpu;
        ShowMemoryCheckBox.IsChecked = settings.ShowMemory;
        ShowNetworkCheckBox.IsChecked = settings.ShowNetwork;
        ShowDiskCheckBox.IsChecked = settings.ShowDisk;
        ShowGpuCheckBox.IsChecked = settings.ShowGpu;
        VersionText.Text = $"Version {Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)}";
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        var saved = _settingsService.Save(new AppSettings
        {
            UpdateInterval = (int)UpdateIntervalSlider.Value,
            ShowCpu = ShowCpuCheckBox.IsChecked == true,
            ShowMemory = ShowMemoryCheckBox.IsChecked == true,
            ShowNetwork = ShowNetworkCheckBox.IsChecked == true,
            ShowDisk = ShowDiskCheckBox.IsChecked == true,
            ShowGpu = ShowGpuCheckBox.IsChecked == true,
        });
        var startupSet = StartupRegistration.TrySet(StartWithWindowsCheckBox.IsChecked == true);

        if (!saved || !startupSet)
        {
            MessageBox.Show(
                this,
                $"Some settings could not be saved. Details are in {Log.FilePath}",
                "System Monitor",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }

        // If the file was written, the app must apply it even when the startup entry failed.
        if (saved)
        {
            DialogResult = true;
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => DragMove();
}
