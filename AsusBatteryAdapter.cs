using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HidSharp;

namespace WirelessBatteryMonitor
{
    /// <summary>
    /// ASUS ROG read-only battery protocol adapter.
    /// Supports ROG Delta II 2.4 GHz receiver and ROG OMNI receiver paired devices.
    /// All commands in this adapter are battery/status queries only.
    /// </summary>
    internal static class AsusBatteryAdapter
    {
        private const int AsusVendorId = 0x0B05;
        private const int DeltaIiProductId = 0x1AFA;
        private const int OmniReceiverProductId = 0x1ACE;

        public static List<BatteryDevice> ReadDevices()
        {
            var result = new List<BatteryDevice>();

            try
            {
                var hidDevices = DeviceList.Local.GetHidDevices()
                    .Where(d => d.VendorID == AsusVendorId)
                    .ToList();

                result.AddRange(ReadDeltaIi(hidDevices));
                result.AddRange(ReadOmniReceiver(hidDevices));
            }
            catch
            {
                // ASUS adapter failures must not interrupt other providers.
            }

            return result
                .GroupBy(d => d.Id, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .ToList();
        }

        private static List<BatteryDevice> ReadDeltaIi(List<HidDevice> devices)
        {
            var result = new List<BatteryDevice>();

            // Do not rely on a fixed COL number. Try only the Delta II receiver's
            // sufficiently large HID report channels; accept a channel only if it
            // returns the exact read-only command header.
            var candidates = devices
                .Where(d => d.ProductID == DeltaIiProductId &&
                            d.GetMaxOutputReportLength() >= 64 &&
                            d.GetMaxInputReportLength() >= 64)
                .OrderByDescending(d => d.DevicePath.Contains("mi_02", StringComparison.OrdinalIgnoreCase))
                .ToList();

            foreach (var candidate in candidates)
            {
                if (!candidate.TryOpen(out HidStream stream))
                    continue;

                using (stream)
                {
                    stream.ReadTimeout = 90;
                    stream.WriteTimeout = 700;

                    byte[] battery = SendAsusQuery(stream, candidate, 0xCC, 0x12, 0x07);
                    if (battery == null || battery.Length <= 5)
                        continue;
                    
                    int percent = battery[6];
                    if (percent < 0 || percent > 100)
                        continue;

                    bool? charging = null;
                    byte[] charge = SendAsusQuery(stream, candidate, 0xCC, 0x12, 0x08);
                    if (charge != null && charge.Length > 4)
                        charging = charge[4] == 1;

                    string receiverKey = GetPhysicalKey(candidate);
                    result.Add(new BatteryDevice
                    {
                        Id = "asus-delta2:" + receiverKey,
                        Name = "ASUS ROG Delta II",
                        Manufacturer = "ASUS",
                        Model = "ROG Delta II",
                        ConnectionType = "2.4GHz 接收器",
                        VendorId = AsusVendorId,
                        ProductId = DeltaIiProductId,
                        SerialNumber = SafeSerial(candidate),
                        BatteryPercent = percent,
                        StatusText = charging == true ? "正在充电" :
                                     charging == false ? "电池供电" : "电量读取正常",
                        IsSupported = true,
                        IsReceiver = false,
                        IsConnected = true,
                        DeviceType = "无线耳机"
                    });

                    // A successful exact response identifies the correct collection.
                    break;
                }
            }

            return result;
        }

        private static List<BatteryDevice> ReadOmniReceiver(List<HidDevice> devices)
        {
            var result = new List<BatteryDevice>();

            var candidates = devices
                .Where(d => d.ProductID == OmniReceiverProductId &&
                            d.GetMaxOutputReportLength() >= 16 &&
                            d.GetMaxInputReportLength() >= 16)
                .OrderByDescending(d => d.DevicePath.Contains("mi_02", StringComparison.OrdinalIgnoreCase))
                .ToList();

            // The OMNI receiver exposes separate vendor collections for the paired
            // mouse and keyboard. Try the documented report IDs and accept only an
            // echoed command response with a sane battery field.
            foreach (var candidate in candidates)
            {
                if (!candidate.TryOpen(out HidStream stream))
                    continue;

                using (stream)
                {
                    stream.ReadTimeout = 80;
                    stream.WriteTimeout = 500;

                    byte[] mouse = SendAsusQuery(stream, candidate, 0x03, 0x12, 0x07);
                    if (mouse != null && mouse.Length > 10)
                    {
                        int percent = mouse[5];
                        if (percent >= 1 && percent <= 100)
                        {
                            bool charging = mouse[10] > 0;
                            result.Add(new BatteryDevice
                            {
                                Id = "asus-omni:" + GetPhysicalKey(candidate) + ":mouse",
                                Name = "ASUS ROG 无线鼠标",
                                Manufacturer = "ASUS",
                                Model = "ROG OMNI 配对鼠标",
                                ConnectionType = "ROG OMNI 2.4GHz",
                                VendorId = AsusVendorId,
                                ProductId = OmniReceiverProductId,
                                SerialNumber = SafeSerial(candidate),
                                BatteryPercent = percent,
                                StatusText = charging ? "正在充电" : "电量读取正常",
                                IsSupported = true,
                                IsReceiver = false,
                                IsConnected = true,
                                DeviceType = "无线鼠标"
                            });
                        }
                    }

                    byte[] keyboard = SendAsusQuery(stream, candidate, 0x02, 0x12, 0x01);
                    if (keyboard != null && keyboard.Length > 9)
                    {
                        int percent = keyboard[6];
                        // The common OMNI keyboard layout is a direct percentage.
                        // Ignore the known 0..10 gauge layout here rather than
                        // presenting a misleading percentage.
                        if (percent >= 1 && percent <= 100)
                        {
                            bool charging = keyboard[9] == 1;
                            result.Add(new BatteryDevice
                            {
                                Id = "asus-omni:" + GetPhysicalKey(candidate) + ":keyboard",
                                Name = "ASUS ROG 无线键盘",
                                Manufacturer = "ASUS",
                                Model = "ROG OMNI 配对键盘",
                                ConnectionType = "ROG OMNI 2.4GHz",
                                VendorId = AsusVendorId,
                                ProductId = OmniReceiverProductId,
                                SerialNumber = SafeSerial(candidate),
                                BatteryPercent = percent,
                                StatusText = charging ? "正在充电" : "电量读取正常",
                                IsSupported = true,
                                IsReceiver = false,
                                IsConnected = true,
                                DeviceType = "无线键盘"
                            });
                        }
                    }
                }
            }

            return result;
        }

        private static byte[] SendAsusQuery(
            HidStream stream, HidDevice device, byte reportId, byte command1, byte command2)
        {
            int outputLength = device.GetMaxOutputReportLength();
            int inputLength = device.GetMaxInputReportLength();

            if (outputLength < 3 || inputLength < 3)
                return null;

            // HidSharp report buffers include the report ID as byte zero.
            byte[] request = new byte[outputLength];
            request[0] = reportId;
            request[1] = command1;
            request[2] = command2;

            // Drop stale input reports before sending the query.
            try
            {
                stream.ReadTimeout = 5;
                for (int i = 0; i < 8; i++)
                {
                    byte[] stale = new byte[inputLength];
                    int staleCount = stream.Read(stale);
                    if (staleCount <= 0) break;
                }
            }
            catch { }

            try
            {
                stream.ReadTimeout = 90;
                stream.Write(request);

                Stopwatch timer = Stopwatch.StartNew();
                while (timer.ElapsedMilliseconds < 650)
                {
                    try
                    {
                        byte[] response = new byte[inputLength];
                        int count = stream.Read(response);
                        if (count < 3)
                            continue;

                        // Exact report ID and command echo required. Error/async frames
                        // and packets from another command are never parsed as battery.
                        if (response[0] != reportId ||
                            response[1] != command1 ||
                            response[2] != command2)
                            continue;

                        return response;
                    }
                    catch (TimeoutException) { }
                    catch { return null; }
                }
            }
            catch { }

            return null;
        }

        private static string GetPhysicalKey(HidDevice device)
        {
            string serial = SafeSerial(device);
            if (!string.IsNullOrWhiteSpace(serial))
                return serial;

            string path = device.DevicePath ?? "";
            int collectionIndex = path.IndexOf("&col", StringComparison.OrdinalIgnoreCase);
            if (collectionIndex >= 0)
                path = path.Substring(0, collectionIndex);

            int guidIndex = path.IndexOf("#{", StringComparison.OrdinalIgnoreCase);
            if (guidIndex >= 0)
                path = path.Substring(0, guidIndex);

            return path.ToLowerInvariant();
        }

        private static string SafeSerial(HidDevice device)
        {
            try { return device.GetSerialNumber() ?? ""; }
            catch { return ""; }
        }
    }
}
