using System.Windows;
using SystemMonitor.Models;
using SystemMonitor.Services;

namespace SystemMonitor
{
    public partial class SettingsWindow : Window
    {
        private readonly SettingsService _settingsService;
        private AppSettings _settings;

        public SettingsWindow(SettingsService settingsService)
        {
            InitializeComponent();
            _settingsService = settingsService;
            LoadCurrentSettings();
        }

        private void LoadCurrentSettings()
        {
            _settings = _settingsService.LoadSettings();
            
            StartWithWindowsCheckBox.IsChecked = _settings.StartWithWindows;
            UpdateIntervalSlider.Value = _settings.UpdateInterval;
            ShowCpuCheckBox.IsChecked = _settings.ShowCpu;
            ShowMemoryCheckBox.IsChecked = _settings.ShowMemory;
            ShowNetworkCheckBox.IsChecked = _settings.ShowNetwork;
            ShowDiskCheckBox.IsChecked = _settings.ShowDisk;
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            _settings.StartWithWindows = StartWithWindowsCheckBox.IsChecked ?? false;
            _settings.UpdateInterval = (int)UpdateIntervalSlider.Value;
            _settings.ShowCpu = ShowCpuCheckBox.IsChecked ?? true;
            _settings.ShowMemory = ShowMemoryCheckBox.IsChecked ?? true;
            _settings.ShowNetwork = ShowNetworkCheckBox.IsChecked ?? true;
            _settings.ShowDisk = ShowDiskCheckBox.IsChecked ?? true;

            _settingsService.SaveSettings(_settings);
            
            DialogResult = true;
            Close();
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
