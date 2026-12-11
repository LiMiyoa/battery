using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using HidSharp;

namespace WirelessBatteryMonitor
{
    internal sealed class DiscoveredHidDevice
    {
        public string Id { get; init; } = "";
        public string Manufacturer { get; init; } = "";
        public string ProductName { get; init; } = "";
        public string SerialNumber { get; init; } = "";
        public ushort VendorId { get; init; }
        public ushort ProductId { get; init; }
        public string DevicePath { get; init; } = "";
        public bool IsReceiver { get; init; }
    }

    internal static class HidDeviceDiscovery
    {
        public static List<DiscoveredHidDevice> Scan()
        {
            var found = new List<DiscoveredHidDevice>();
            var devices = DeviceList.Local.GetHidDevices();

            foreach (HidDevice device in devices)
            {
                try
                {
                    string manufacturer = SafeGet(() => device.GetManufacturer());
                    string product = SafeGet(() => device.GetProductName());
                    string serial = SafeGet(() => device.GetSerialNumber());
                    string path = device.DevicePath ?? "";

                    // 排除明显的软件虚拟输入设备，避免把虚拟键盘/触控设备
                    // 当成用户实际连接的无线硬件。
                    string identityText = (manufacturer + " " + product + " " + path);
                    if (identityText.Contains("Virtual", StringComparison.OrdinalIgnoreCase) ||
                        identityText.Contains("VHF Driver", StringComparison.OrdinalIgnoreCase) ||
                        identityText.Contains("GVInput", StringComparison.OrdinalIgnoreCase) ||
                        identityText.Contains("Virtual Multitouch", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                   int vendorIdValue = device.VendorID;
int productIdValue = device.ProductID;

// 检查 VID 和 PID 是否属于有效的 16 位范围
if (vendorIdValue <= 0 || vendorIdValue > ushort.MaxValue ||
    productIdValue <= 0 || productIdValue > ushort.MaxValue)
{
    continue;
}

// 转换为设备模型使用的 ushort 类型
ushort vendorId = (ushort)vendorIdValue;
ushort productId = (ushort)productIdValue;

string id = BuildStableId(
    vendorId, productId, serial, path);

bool isReceiver = product.Contains("receiver", StringComparison.OrdinalIgnoreCase) ||
                  product.Contains("dongle", StringComparison.OrdinalIgnoreCase) ||
                  product.Contains("接收器", StringComparison.OrdinalIgnoreCase);

found.Add(new DiscoveredHidDevice
{
    Id = id,
    Manufacturer = manufacturer,
    ProductName = product,
    SerialNumber = serial,
    VendorId = vendorId,
    ProductId = productId,
    DevicePath = path,
    IsReceiver = isReceiver
});
                }
                catch
                {
                    // 单个 HID 接口读取失败，不影响其他设备。
                }
            }

            // 同一物理设备通常会暴露多个 HID collection；按物理身份去重。
            return found
                .GroupBy(d => d.Id, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x.ProductName)) ?? g.First())
                .ToList();
        }

        private static string BuildStableId(
            ushort vendorId, ushort productId, string serial, string path)
        {
            string cleanSerial = (serial ?? "").Trim();
            bool serialUseful = !string.IsNullOrWhiteSpace(cleanSerial) &&
                                !cleanSerial.Equals("9999", StringComparison.OrdinalIgnoreCase) &&
                                cleanSerial.Any(c => c != '0');

            if (serialUseful)
                return $"hid:{vendorId:X4}:{productId:X4}:{cleanSerial}";

            // 没有可靠序列号时，从接口路径中移除 MI/COL 编号，
            // 尽量把同一复合 USB 设备的多个 HID collection 合并。
            string normalized = Regex.Replace(path ?? "", @"&mi_[0-9a-f]{2}", "", RegexOptions.IgnoreCase);
            normalized = Regex.Replace(normalized, @"&col[0-9a-f]{2}", "", RegexOptions.IgnoreCase);
            normalized = Regex.Replace(normalized, @"&0&[0-9a-f]{4}(?=#\{)", "", RegexOptions.IgnoreCase);
            return $"hid:{vendorId:X4}:{productId:X4}:{normalized.ToLowerInvariant()}";
        }

        private static string SafeGet(Func<string> getter)
        {
            try { return getter() ?? ""; }
            catch { return ""; }
        }
    }
}
