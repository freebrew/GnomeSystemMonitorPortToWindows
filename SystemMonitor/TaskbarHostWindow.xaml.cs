using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using SystemMonitor.Interop;

namespace SystemMonitor;

/// <summary>An off-screen window that exists to own one taskbar button.</summary>
public partial class TaskbarHostWindow : Window
{
    private readonly string _appUserModelId;

    public TaskbarHostWindow(string appUserModelId)
    {
        _appUserModelId = appUserModelId;
        InitializeComponent();
    }

    /// <summary>Set before closing on exit; otherwise "Close window" on the taskbar is ignored.</summary>
    public bool AllowClose { get; set; }

    public void Update(ImageSource icon, ImageSource preview)
    {
        Icon = icon;
        PreviewImage.Source = preview;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        TaskbarIdentity.SetAppUserModelId(new WindowInteropHelper(this).Handle, _appUserModelId);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        e.Cancel = !AllowClose;
        base.OnClosing(e);
    }
}
