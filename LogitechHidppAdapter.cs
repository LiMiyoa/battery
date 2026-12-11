using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HidSharp;

namespace WirelessBatteryMonitor
{
    // 可扩展的厂商协议适配器：此处实现 Logitech HID++ 2.0 接收器。
    // UI 和设备管理中心不需要知道 HID++ 数据包细节。
    internal static class LogitechHidppAdapter
    {
        public static List<BatteryDevice> ReadDevices()
        {
            var result = new List<BatteryDevice>();

            try
            {
                HidDevice hid = DeviceList.Local.GetHidDevices().FirstOrDefault(d =>
                    d.VendorID == 0x046D &&
                    d.ProductID == 0xC54D &&
                    d.DevicePath.Contains("mi_02&col02", StringComparison.OrdinalIgnoreCase));

                if (hid == null || !hid.TryOpen(out HidStream stream))
                    return result;

                using (stream)
                {
                    stream.ReadTimeout = 100;
                    stream.WriteTimeout = 1000;

                    for (byte slot = 1; slot <= 6; slot++)
                    {
                        int? percent = ReadSlotBattery(stream, slot);
                        if (!percent.HasValue)
                            continue;

                        result.Add(new BatteryDevice
                        {
                            Id = $"logitech-hidpp:{hid.DevicePath}:slot:{slot}",
                            Name = $"Logitech 无线设备 {slot}",
                            Manufacturer = "Logitech",
                            Model = "HID++ 设备（接收器槽位 " + slot + "）",
                            ConnectionType = "LIGHTSPEED / HID++",
                            VendorId = 0x046D,
                            ProductId = 0xC54D,
                            BatteryPercent = percent.Value,
                            StatusText = "电量读取正常",
                            IsSupported = true,
                            IsConnected = true,
                            IsReceiver = false
                        });
                    }
                }
            }
            catch
            {
                // 接收器不可访问时返回空列表，不影响其他设备扫描。
            }

            return result;
        }

        private static int? ReadSlotBattery(HidStream stream, byte slot)
        {
            byte feature = GetFeatureIndex(stream, slot, 0x1004);
            if (feature != 0)
            {
                byte[] response = SendAndWait(stream, slot, feature, 0x11);
                if (response != null && response[4] <= 100)
                    return response[4];
                return null;
            }

            feature = GetFeatureIndex(stream, slot, 0x1000);
            if (feature != 0)
            {
                byte[] response = SendAndWait(stream, slot, feature, 0x01);
                if (response != null && response[4] <= 100)
                    return response[4];
            }

            return null;
        }

        private static byte GetFeatureIndex(HidStream stream, byte slot, ushort featureId)
        {
            byte[] response = SendAndWait(
                stream, slot, 0x00, 0x01,
                (byte)(featureId >> 8), (byte)(featureId & 0xFF));
            return response == null ? (byte)0 : response[4];
        }

        private static byte[] SendAndWait(
            HidStream stream, byte slot, byte featureIndex, byte function,
            byte param1 = 0, byte param2 = 0)
        {
            byte[] request = new byte[20];
            request[0] = 0x11;
            request[1] = slot;
            request[2] = featureIndex;
            request[3] = function;
            request[4] = param1;
            request[5] = param2;
            stream.Write(request);

            Stopwatch timer = Stopwatch.StartNew();
            while (timer.ElapsedMilliseconds < 550)
            {
                try
                {
                    byte[] response = new byte[20];
                    int count = stream.Read(response);
                    if (count < 6 || response[0] != 0x11 || response[1] != slot)
                        continue;

                    if (response[2] == featureIndex && response[3] == function)
                        return response;

                    // HID++ 错误响应：不能把错误包解释成电量。
                    if (response[2] == 0xFF &&
                        response[3] == featureIndex && response[4] == function)
                        return null;
                }
                catch (TimeoutException) { }
            }

            return null;
        }
    }
}
