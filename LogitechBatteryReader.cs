using System;
using System.Diagnostics;
using System.Linq;
using HidSharp;

namespace WirelessBatteryMonitor
{
    public static class LogitechBatteryReader
    {
        // 读取接收器 1 号槽位的 GPW 电量。
        // 读取失败返回 null，不会伪造电量。
        public static int? ReadBatteryPercent()
        {
            try
            {
                HidDevice device = DeviceList.Local.GetHidDevices()
                    .FirstOrDefault(d =>
                        d.VendorID == 0x046D &&
                        d.ProductID == 0xC54D &&
                        d.DevicePath.Contains(
                            "mi_02&col02",
                            StringComparison.OrdinalIgnoreCase
                        )
                    );

                if (device == null || !device.TryOpen(out HidStream stream))
                    return null;

                using (stream)
                {
                    stream.ReadTimeout = 300;
                    stream.WriteTimeout = 1000;

                    const byte receiverSlot = 1;

                    // 优先查询新版 Unified Battery 功能 0x1004。
                    byte featureIndex = GetFeatureIndex(
                        stream, receiverSlot, 0x1004
                    );

                    if (featureIndex != 0)
                    {
                        // Unified Battery：GetStatus，功能号 0x11。
                        byte[] response = SendAndWait(
                            stream,
                            receiverSlot,
                            featureIndex,
                            0x11
                        );

                        if (response != null)
                            return ValidatePercent(response[4]);

                        return null;
                    }

                    // 兼容旧版 Battery Status 功能 0x1000。
                    featureIndex = GetFeatureIndex(
                        stream, receiverSlot, 0x1000
                    );

                    if (featureIndex != 0)
                    {
                        byte[] response = SendAndWait(
                            stream,
                            receiverSlot,
                            featureIndex,
                            0x01
                        );

                        if (response != null)
                            return ValidatePercent(response[4]);
                    }
                }
            }
            catch
            {
                // 设备暂时不可用、超时或被占用时返回 null。
            }

            return null;
        }

        private static int? ValidatePercent(byte value)
        {
            return value <= 100 ? value : null;
        }

        private static byte GetFeatureIndex(
            HidStream stream,
            byte slot,
            ushort featureId)
        {
            byte[] response = SendAndWait(
                stream,
                slot,
                0x00,
                0x01,
                (byte)(featureId >> 8),
                (byte)(featureId & 0xFF)
            );

            if (response == null)
                return 0;

            return response[4];
        }

        private static byte[] SendAndWait(
            HidStream stream,
            byte slot,
            byte featureIndex,
            byte function,
            byte param1 = 0,
            byte param2 = 0)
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

            while (timer.ElapsedMilliseconds < 1800)
            {
                try
                {
                    byte[] response = new byte[20];
                    int count = stream.Read(response);

                    if (count < 6)
                        continue;

                    if (response[0] != 0x11 ||
                        response[1] != slot)
                    {
                        continue;
                    }

                    // 正常响应。
                    if (response[2] == featureIndex &&
                        response[3] == function)
                    {
                        return response;
                    }

                    // HID++ 协议错误响应，不作为电量数据使用。
                    if (response[2] == 0xFF &&
                        response[3] == featureIndex &&
                        response[4] == function)
                    {
                        return null;
                    }
                }
                catch (TimeoutException)
                {
                    // 在总等待时间内继续等待。
                }
            }

            return null;
        }
    }
}
