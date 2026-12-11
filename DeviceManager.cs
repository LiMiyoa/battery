using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace WirelessBatteryMonitor
{
    public sealed class DeviceManager
    {
        private readonly object sync = new();
        private readonly DeviceSettingsData settings;
        private List<BatteryDevice> devices = new();

        public DeviceManager()
        {
            settings = DeviceSettingsStore.Load();
        }

        public IReadOnlyList<BatteryDevice> GetAllDevices()
        {
            lock (sync)
                return devices.Select(Clone).ToList();
        }

        public IReadOnlyList<BatteryDevice> GetSelectedDevices()
        {
            lock (sync)
                return devices.Where(d => d.ShowInTaskbar).Select(Clone).ToList();
        }

        public async Task RefreshAsync()
        {
            var discovered = await Task.Run(() =>
            {
                var physical = HidDeviceDiscovery.Scan();
                var readings = LogitechHidppAdapter.ReadDevices();
                var asusReadings = AsusBatteryAdapter.ReadDevices();
                var output = new List<BatteryDevice>();

                foreach (var item in physical)
                {
                    bool hasLogicalChildren =
                        (item.VendorId == 0x046D && item.ProductId == 0xC54D && readings.Count > 0) ||
                        (item.VendorId == 0x0B05 && item.ProductId == 0x1ACE &&
                         asusReadings.Any(d => d.VendorId == 0x0B05 && d.ProductId == 0x1ACE));
                    if (hasLogicalChildren)
                        continue;

                    string originalName = string.IsNullOrWhiteSpace(item.ProductName)
                        ? (string.IsNullOrWhiteSpace(item.Manufacturer) ? "未知 HID 设备" : item.Manufacturer + " 设备")
                        : item.ProductName;

                    output.Add(new BatteryDevice
                    {
                        Id = item.Id,
                        Name = originalName,
                        Manufacturer = item.Manufacturer,
                        Model = item.ProductName,
                        ConnectionType = "HID",
                        VendorId = item.VendorId,
                        ProductId = item.ProductId,
                        SerialNumber = item.SerialNumber,
                        StatusText = item.IsReceiver
                            ? "接收器已识别，尚未枚举出电池设备"
                            : "已识别，暂未找到通用电量接口",
                        IsSupported = false,
                        IsReceiver = item.IsReceiver,
                        IsConnected = true,
                        DeviceType = GuessDeviceType(originalName, item.IsReceiver)
                    });
                }

                output.AddRange(readings);
                output.AddRange(asusReadings);
                return output.GroupBy(d => d.Id, StringComparer.OrdinalIgnoreCase)
                    .Select(g => g.First()).ToList();
            });

            lock (sync)
            {
                var known = new HashSet<string>(settings.KnownDeviceIds, StringComparer.OrdinalIgnoreCase);
                var selected = new HashSet<string>(settings.SelectedDeviceIds, StringComparer.OrdinalIgnoreCase);

                foreach (var device in discovered)
                {
                    if (settings.DevicePreferences.TryGetValue(device.Id, out var preference))
                    {
                        device.CustomName = preference.CustomName ?? "";
                        if (!string.IsNullOrWhiteSpace(preference.DeviceType))
                            device.DeviceType = preference.DeviceType;
                    }

                    if (known.Contains(device.Id))
                    {
                        device.ShowInTaskbar = selected.Contains(device.Id);
                    }
                    else
                    {
                        device.ShowInTaskbar = device.IsSupported;
                        settings.KnownDeviceIds.Add(device.Id);
                        known.Add(device.Id);
                        if (device.ShowInTaskbar)
                            settings.SelectedDeviceIds.Add(device.Id);
                    }
                }

                devices = discovered;
                DeviceSettingsStore.Save(settings);
            }
        }

        public void SaveDevicePreferences(IEnumerable<DevicePreference> preferences)
        {
            var items = preferences?.ToList() ?? new List<DevicePreference>();

            lock (sync)
            {
                var selected = new HashSet<string>(
                    items.Where(p => p.ShowInTaskbar).Select(p => p.DeviceId),
                    StringComparer.OrdinalIgnoreCase);

                foreach (var preference in items)
                {
                    if (string.IsNullOrWhiteSpace(preference.DeviceId))
                        continue;

                    settings.DevicePreferences[preference.DeviceId] = new DevicePreferenceData
                    {
                        CustomName = (preference.CustomName ?? "").Trim(),
                        DeviceType = string.IsNullOrWhiteSpace(preference.DeviceType)
                            ? "其他设备"
                            : preference.DeviceType
                    };

                    if (!settings.KnownDeviceIds.Contains(
                        preference.DeviceId, StringComparer.OrdinalIgnoreCase))
                        settings.KnownDeviceIds.Add(preference.DeviceId);
                }

                foreach (var device in devices)
                {
                    var saved = items.FirstOrDefault(p =>
                        string.Equals(p.DeviceId, device.Id, StringComparison.OrdinalIgnoreCase));

                    if (saved != null)
                    {
                        device.CustomName = (saved.CustomName ?? "").Trim();
                        device.DeviceType = saved.DeviceType;
                        device.ShowInTaskbar = saved.ShowInTaskbar;
                    }
                }

                var presentIds = new HashSet<string>(
                    devices.Select(d => d.Id), StringComparer.OrdinalIgnoreCase);
                var preservedDisconnectedSelections = settings.SelectedDeviceIds
                    .Where(id => !presentIds.Contains(id));

                settings.SelectedDeviceIds = selected.Concat(preservedDisconnectedSelections)
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

                DeviceSettingsStore.Save(settings);
            }
        }

        private static string GuessDeviceType(string name, bool isReceiver)
        {
            if (isReceiver) return "无线接收器";
            string text = (name ?? "").ToLowerInvariant();

            if (text.Contains("mouse") || text.Contains("鼠标") ||
                text.Contains("gpw") || text.Contains("g pro"))
                return "无线鼠标";
            if (text.Contains("keyboard") || text.Contains("键盘"))
                return "无线键盘";
            if (text.Contains("headset") || text.Contains("headphone") ||
                text.Contains("耳机") || text.Contains("delta ii"))
                return "无线耳机";
            if (text.Contains("controller") || text.Contains("gamepad") ||
                text.Contains("dualsense") || text.Contains("手柄"))
                return "游戏手柄";

            return "其他设备";
        }

        private static BatteryDevice Clone(BatteryDevice d) => new()
        {
            Id = d.Id, Name = d.Name, Manufacturer = d.Manufacturer, Model = d.Model,
            ConnectionType = d.ConnectionType, VendorId = d.VendorId, ProductId = d.ProductId,
            SerialNumber = d.SerialNumber, BatteryPercent = d.BatteryPercent,
            StatusText = d.StatusText, IsSupported = d.IsSupported, IsReceiver = d.IsReceiver,
            IsConnected = d.IsConnected, ShowInTaskbar = d.ShowInTaskbar,
            CustomName = d.CustomName, DeviceType = d.DeviceType
        };
    }
}
