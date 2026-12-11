using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace WirelessBatteryMonitor
{
    internal sealed class DeviceSettingsData
    {
        public List<string> SelectedDeviceIds { get; set; } = new();
        public List<string> KnownDeviceIds { get; set; } = new();
        public Dictionary<string, DevicePreferenceData> DevicePreferences { get; set; }
            = new(StringComparer.OrdinalIgnoreCase);
    }

    internal sealed class DevicePreferenceData
    {
        public string CustomName { get; set; } = "";
        public string DeviceType { get; set; } = "其他设备";
    }

    internal static class DeviceSettingsStore
    {
        private static readonly string SettingsDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "WirelessBatteryMonitor");

        private static readonly string SettingsPath = Path.Combine(
            SettingsDirectory, "settings.json");

        public static DeviceSettingsData Load()
        {
            try
            {
                if (!File.Exists(SettingsPath))
                    return new DeviceSettingsData();

                string json = File.ReadAllText(SettingsPath);
                DeviceSettingsData data = JsonSerializer.Deserialize<DeviceSettingsData>(json)
                    ?? new DeviceSettingsData();
                data.SelectedDeviceIds ??= new List<string>();
                data.KnownDeviceIds ??= new List<string>();
                data.DevicePreferences ??= new Dictionary<string, DevicePreferenceData>(
                    StringComparer.OrdinalIgnoreCase);
                return data;
            }
            catch
            {
                return new DeviceSettingsData();
            }
        }

        public static void Save(DeviceSettingsData data)
        {
            Directory.CreateDirectory(SettingsDirectory);
            string json = JsonSerializer.Serialize(data, new JsonSerializerOptions
            {
                WriteIndented = true
            });
            File.WriteAllText(SettingsPath, json);
        }
    }
}
