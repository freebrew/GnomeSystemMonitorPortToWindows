using System.Reflection;
using System.Windows;
using System.Windows.Input;
using SystemMonitor.Services;

namespace SystemMonitor;

public partial class SettingsWindow : Window
{
    private readonly SettingsService _settingsService;

    internal SettingsWindow(SettingsService settingsService, bool hasNpu)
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
        ShowNpuCheckBox.IsChecked = settings.ShowNpu;
        ShowNpuCheckBox.Visibility = hasNpu ? Visibility.Visible : Visibility.Collapsed;
        VersionText.Text = $"Version {Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)}";
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        // Start from what is on disk so that settings the dialog does not show are kept.
        var settings = _settingsService.Load();
        settings.UpdateInterval = (int)UpdateIntervalSlider.Value;
        settings.ShowCpu = ShowCpuCheckBox.IsChecked == true;
        settings.ShowMemory = ShowMemoryCheckBox.IsChecked == true;
        settings.ShowNetwork = ShowNetworkCheckBox.IsChecked == true;
        settings.ShowDisk = ShowDiskCheckBox.IsChecked == true;
        settings.ShowGpu = ShowGpuCheckBox.IsChecked == true;
        settings.ShowNpu = ShowNpuCheckBox.IsChecked == true;
        var saved = _settingsService.Save(settings);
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
