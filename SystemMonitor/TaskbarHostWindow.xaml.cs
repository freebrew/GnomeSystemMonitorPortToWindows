using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace SystemMonitor
{
    public partial class TaskbarHostWindow : Window
    {
        private string _appUserModelId;

        public TaskbarHostWindow()
        {
            InitializeComponent();
        }

        public void UpdatePreviewImage(BitmapSource source)
        {
            if (source == null)
                return;

            PreviewImage.Source = source;
        }

        public void SetAppUserModelId(string appUserModelId)
        {
            _appUserModelId = appUserModelId;
            ApplyAppUserModelId();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            ApplyAppUserModelId();
        }

        private void ApplyAppUserModelId()
        {
            if (string.IsNullOrWhiteSpace(_appUserModelId))
                return;

            var handle = new WindowInteropHelper(this).Handle;
            if (handle == IntPtr.Zero)
                return;

            var propertyStoreGuid = new Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99");
            var hr = SHGetPropertyStoreForWindow(handle, ref propertyStoreGuid, out var propertyStore);
            if (hr != 0 || propertyStore == null)
                return;

            try
            {
                var key = PropertyKey.AppUserModelId;
                using var pv = PropVariant.FromString(_appUserModelId);
                propertyStore.SetValue(ref key, pv);
                propertyStore.Commit();
            }
            finally
            {
                Marshal.ReleaseComObject(propertyStore);
            }
        }

        [DllImport("shell32.dll")]
        private static extern int SHGetPropertyStoreForWindow(IntPtr hwnd, ref Guid iid, out IPropertyStore propertyStore);

        [ComImport]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        [Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
        private interface IPropertyStore
        {
            uint GetCount(out uint cProps);
            uint GetAt(uint iProp, out PropertyKey pkey);
            uint GetValue(ref PropertyKey key, out PropVariant pv);
            uint SetValue(ref PropertyKey key, PropVariant pv);
            uint Commit();
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        private struct PropertyKey
        {
            public Guid formatId;
            public uint propertyId;

            public static PropertyKey AppUserModelId => new PropertyKey
            {
                formatId = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"),
                propertyId = 5
            };
        }

        [StructLayout(LayoutKind.Sequential)]
        private sealed class PropVariant : IDisposable
        {
            private ushort valueType;
            private ushort reserved1;
            private ushort reserved2;
            private ushort reserved3;
            private IntPtr ptr;
            private int int32;

            public static PropVariant FromString(string value)
            {
                var pv = new PropVariant
                {
                    valueType = 31, // VT_LPWSTR
                    ptr = Marshal.StringToCoTaskMemUni(value)
                };
                return pv;
            }

            public void Dispose()
            {
                PropVariantClear(this);
                GC.SuppressFinalize(this);
            }

            ~PropVariant()
            {
                PropVariantClear(this);
            }

            [DllImport("ole32.dll")]
            private static extern int PropVariantClear(PropVariant pvar);
        }
    }
}
