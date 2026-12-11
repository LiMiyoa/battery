using System;

namespace WirelessBatteryMonitor
{
    public sealed class BatteryDevice
    {
        public string Id { get; set; } = "";
        // Name / Model 保留扫描到的原始设备信息，不因用户改名而改变。
        public string Name { get; set; } = "";
        public string Manufacturer { get; set; } = "";
        public string Model { get; set; } = "";
        public string ConnectionType { get; set; } = "HID";
        public ushort VendorId { get; set; }
        public ushort ProductId { get; set; }
        public string SerialNumber { get; set; } = "";
        public int? BatteryPercent { get; set; }
        public string StatusText { get; set; } = "等待读取";
        public bool IsSupported { get; set; }
        public bool IsReceiver { get; set; }
        public bool IsConnected { get; set; } = true;
        public bool ShowInTaskbar { get; set; }
        public string CustomName { get; set; } = "";
        public string DeviceType { get; set; } = "其他设备";

        public string DisplayName =>
            string.IsNullOrWhiteSpace(CustomName)
                ? (string.IsNullOrWhiteSpace(Name) ? Model : Name)
                : CustomName.Trim();
    }

    public sealed class DevicePreference
    {
        public string DeviceId { get; set; } = "";
        public string CustomName { get; set; } = "";
        public string DeviceType { get; set; } = "其他设备";
        public bool ShowInTaskbar { get; set; }
    }
}
