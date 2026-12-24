using System;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ModernFlyouts.Core
{
    public enum DeviceFormFactor
    {
        Unknown = 0,
        Laptop = 1,
        Desktop = 2
    }

    /// <summary>
    /// Automatically detects whether SwiftFlyouts is running on a Laptop or a Desktop PC
    /// using Windows chassis type (SMBIOS Win32_SystemEnclosure), PCSystemType, battery status,
    /// and Precision Touchpad hardware presence.
    /// </summary>
    public static class DeviceDetector
    {
        private const uint SPI_GETTOUCHPADPARAMETERS = 0x00AE;
        private const int TouchpadParamsSizeV1 = 44;
        private const int BitTouchpadPresent = 0x01;
        private const int BitLegacyPresent = 0x02;

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, IntPtr pvParam, uint fWinIni);

        private static bool _initialized;
        private static bool _wmiEnrichmentStarted;
        private static DeviceFormFactor _formFactor = DeviceFormFactor.Unknown;
        private static bool _hasBattery;
        private static bool _hasTouchpad;
        private static string _deviceModel = string.Empty;

        public static DeviceFormFactor FormFactor
        {
            get { EnsureInitialized(); return _formFactor; }
        }

        public static bool IsLaptop
        {
            get { return FormFactor == DeviceFormFactor.Laptop; }
        }

        public static bool IsDesktop
        {
            get { return FormFactor == DeviceFormFactor.Desktop; }
        }

        public static bool HasBattery
        {
            get { EnsureInitialized(); return _hasBattery; }
        }

        public static bool HasTouchpad
        {
            get { EnsureInitialized(); return _hasTouchpad; }
        }

        public static string DeviceModel
        {
            get { EnsureInitialized(); return _deviceModel; }
        }

        public static bool ShouldShowTouchpadControls
        {
            get
            {
                EnsureInitialized();
                if (_hasTouchpad || _formFactor == DeviceFormFactor.Laptop) return true;
                return AppSettings.Current != null && AppSettings.Current.TouchpadModuleEnabled;
            }
        }

        public static string GetLocalizedDeviceLabel()
        {
            EnsureInitialized();
            string kind = _formFactor == DeviceFormFactor.Laptop
                ? LocalizationManager.Get("DeviceTypeLaptop")
                : LocalizationManager.Get("DeviceTypeDesktop");

            if (!string.IsNullOrWhiteSpace(_deviceModel))
            {
                return kind + " \u00B7 " + _deviceModel;
            }
            return kind;
        }

        private static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            // Fast (<1ms) Win32 checks run synchronously; slow WMI SMBIOS/model queries run asynchronously
            // so Windows autostart never stalls waiting for the WMI service at logon.
            _hasBattery = DetectBattery();
            _hasTouchpad = DetectTouchpadHardware();
            _formFactor = (_hasBattery || _hasTouchpad) ? DeviceFormFactor.Laptop : DeviceFormFactor.Desktop;

            if (!_wmiEnrichmentStarted)
            {
                _wmiEnrichmentStarted = true;
                Task.Run(() =>
                {
                    try
                    {
                        string model;
                        DeviceFormFactor chassisType = DetectChassisFormFactor();
                        DeviceFormFactor pcSysType = DetectComputerSystemInfo(out model);

                        if (!string.IsNullOrEmpty(model))
                        {
                            _deviceModel = model;
                        }

                        if (chassisType != DeviceFormFactor.Unknown)
                        {
                            _formFactor = (chassisType == DeviceFormFactor.Desktop && _hasBattery && _hasTouchpad)
                                ? DeviceFormFactor.Laptop
                                : chassisType;
                        }
                        else if (pcSysType != DeviceFormFactor.Unknown)
                        {
                            _formFactor = pcSysType;
                        }
                    }
                    catch { }
                });
            }
        }

        private static bool DetectBattery()
        {
            try
            {
                BatteryChargeStatus status = SystemInformation.PowerStatus.BatteryChargeStatus;
                return (status & BatteryChargeStatus.NoSystemBattery) == 0
                    && status != BatteryChargeStatus.Unknown;
            }
            catch
            {
                return false;
            }
        }

        private static bool DetectTouchpadHardware()
        {
            IntPtr ptr = IntPtr.Zero;
            try
            {
                ptr = Marshal.AllocHGlobal(TouchpadParamsSizeV1);
                for (int i = 0; i < TouchpadParamsSizeV1; i++) Marshal.WriteByte(ptr, i, 0);
                Marshal.WriteInt32(ptr, 0, 1);

                if (SystemParametersInfo(SPI_GETTOUCHPADPARAMETERS, (uint)TouchpadParamsSizeV1, ptr, 0))
                {
                    int flags1 = Marshal.ReadInt32(ptr, 12);
                    return (flags1 & (BitTouchpadPresent | BitLegacyPresent)) != 0;
                }
            }
            catch { }
            finally
            {
                if (ptr != IntPtr.Zero) Marshal.FreeHGlobal(ptr);
            }
            return false;
        }

        private static DeviceFormFactor DetectChassisFormFactor()
        {
            try
            {
                using (var searcher = new ManagementObjectSearcher("SELECT ChassisTypes FROM Win32_SystemEnclosure"))
                using (var results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            ushort[] types = obj["ChassisTypes"] as ushort[];
                            if (types == null) continue;
                            foreach (ushort t in types)
                            {
                                // SMBIOS portable/laptop/tablet/convertible chassis types
                                if (t == 8 || t == 9 || t == 10 || t == 11 || t == 14 || t == 30 || t == 31 || t == 32)
                                {
                                    return DeviceFormFactor.Laptop;
                                }
                                // SMBIOS desktop/tower/all-in-one/mini-PC chassis types
                                if (t == 3 || t == 4 || t == 5 || t == 6 || t == 7 || t == 13 || t == 15 || t == 24 || t == 35 || t == 36)
                                {
                                    return DeviceFormFactor.Desktop;
                                }
                            }
                        }
                    }
                }
            }
            catch { }
            return DeviceFormFactor.Unknown;
        }

        private static DeviceFormFactor DetectComputerSystemInfo(out string modelLabel)
        {
            modelLabel = string.Empty;
            DeviceFormFactor detected = DeviceFormFactor.Unknown;
            try
            {
                using (var searcher = new ManagementObjectSearcher("SELECT Manufacturer, Model, SystemFamily, PCSystemType FROM Win32_ComputerSystem"))
                using (var results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            object pcTypeObj = obj["PCSystemType"];
                            if (pcTypeObj != null)
                            {
                                int pcType = Convert.ToInt32(pcTypeObj);
                                if (pcType == 2 || pcType == 8) detected = DeviceFormFactor.Laptop;
                                else if (pcType == 1 || pcType == 3) detected = DeviceFormFactor.Desktop;
                            }

                            string mfr = CleanHardwareName(obj["Manufacturer"] as string);
                            string family = CleanHardwareName(obj["SystemFamily"] as string);
                            string model = CleanHardwareName(obj["Model"] as string);

                            string primary = !string.IsNullOrEmpty(family) ? family : model;
                            if (!string.IsNullOrEmpty(mfr) && !string.IsNullOrEmpty(primary))
                            {
                                if (primary.IndexOf(mfr, StringComparison.OrdinalIgnoreCase) >= 0)
                                    modelLabel = primary;
                                else
                                    modelLabel = mfr + " " + primary;
                            }
                            else if (!string.IsNullOrEmpty(primary))
                            {
                                modelLabel = primary;
                            }
                            else if (!string.IsNullOrEmpty(mfr))
                            {
                                modelLabel = mfr;
                            }
                            break;
                        }
                    }
                }
            }
            catch { }
            return detected;
        }

        private static string CleanHardwareName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            string s = raw.Trim();
            if (s.IndexOf("To Be Filled", StringComparison.OrdinalIgnoreCase) >= 0 ||
                s.IndexOf("System Product", StringComparison.OrdinalIgnoreCase) >= 0 ||
                s.IndexOf("System manufacturer", StringComparison.OrdinalIgnoreCase) >= 0 ||
                string.Equals(s, "Default string", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(s, "None", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(s, "O.E.M.", StringComparison.OrdinalIgnoreCase))
            {
                return string.Empty;
            }
            return s;
        }
    }
}
