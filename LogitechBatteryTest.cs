
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using HidSharp;

namespace WirelessBatteryMonitor
{
    public static class LogitechBatteryTest
    {
        public static void ScanToFile()
        {
            StringBuilder log = new StringBuilder();

            log.AppendLine("Wireless Battery Monitor");
            log.AppendLine("Logitech HID++ 电量读取测试");
            log.AppendLine("时间：" + DateTime.Now);
            log.AppendLine("================================");

            try
            {
                var device = DeviceList.Local.GetHidDevices()
                    .FirstOrDefault(d =>
                        d.VendorID == 0x046D &&
                        d.ProductID == 0xC54D &&
                        d.DevicePath.Contains(
                            "mi_02&col02",
                            StringComparison.OrdinalIgnoreCase
                        )
                    );

                if (device == null)
                {
                    log.AppendLine("没有找到 Logitech 20 字节 HID++ 接口。");
                    Save(log);
                    return;
                }

                log.AppendLine("找到 Logitech 接收器 HID++ 接口。");
                log.AppendLine("正在打开设备……");

                if (!device.TryOpen(out HidStream stream))
                {
                    log.AppendLine("无法打开设备。");
                    log.AppendLine("可能被其他软件占用，或系统拒绝访问。");
                    Save(log);
                    return;
                }

                using (stream)
                {
                    stream.ReadTimeout = 300;
                    stream.WriteTimeout = 1000;

                    // 接收器下可能有多个配对设备。
                    // 逐个查询 1～6 号设备槽位。
                    for (byte slot = 1; slot <= 6; slot++)
                    {
                        log.AppendLine();
                        log.AppendLine("----- 接收器槽位 " + slot + " -----");

                        byte feature = GetFeatureIndex(
                            stream, slot, 0x1004, log
                        );

                        if (feature != 0)
                        {
                            log.AppendLine(
                                "发现 Unified Battery，功能索引：0x" +
                                feature.ToString("X2")
                            );

                            byte[] capabilities = SendAndWait(
                                stream, slot, feature, 0x01
                            );

                            if (capabilities != null)
                            {
                                log.AppendLine(
                                    "电池能力响应：" + ToHex(capabilities)
                                );
                            }

                            byte[] status = SendAndWait(
                                stream, slot, feature, 0x11
                            );

                            if (status != null)
                            {
                                int percent = status[4];

                                log.AppendLine(
                                    "电量响应：" + ToHex(status)
                                );

                                if (percent <= 100)
                                {
                                    log.AppendLine(
                                        "读取到电量：" + percent + "%"
                                    );
                                }
                                else
                                {
                                    log.AppendLine(
                                        "电量数值异常，暂不采用。"
                                    );
                                }
                            }
                            else
                            {
                                log.AppendLine("读取电量状态超时。");
                            }

                            continue;
                        }

                        // 如果不支持 0x1004，再尝试旧版 0x1000。
                        feature = GetFeatureIndex(
                            stream, slot, 0x1000, log
                        );

                        if (feature != 0)
                        {
                            log.AppendLine(
                                "发现旧版 Battery Status，功能索引：0x" +
                                feature.ToString("X2")
                            );

                            byte[] status = SendAndWait(
                                stream, slot, feature, 0x01
                            );

                            if (status != null)
                            {
                                log.AppendLine(
                                    "旧版电量响应：" + ToHex(status)
                                );

                                log.AppendLine(
                                    "电量：" + status[4] + "%"
                                );
                            }
                            else
                            {
                                log.AppendLine("旧版电量读取超时。");
                            }
                        }
                        else
                        {
                            log.AppendLine(
                                "该槽位没有发现支持的电池功能。"
                            );
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                log.AppendLine("测试异常：" + ex);
            }

            Save(log);
        }

        private static byte GetFeatureIndex(
            HidStream stream,
            byte slot,
            ushort featureId,
            StringBuilder log)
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
            {
                log.AppendLine(
                    "查询功能 0x" + featureId.ToString("X4") +
                    "：没有响应。"
                );
                return 0;
            }

            byte index = response[4];

            log.AppendLine(
                "功能 0x" + featureId.ToString("X4") +
                " 响应：" + ToHex(response)
            );

            return index;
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

                    if (response[0] != 0x11)
                        continue;

                    if (response[1] != slot)
                        continue;

                    // 正常响应
                    if (response[2] == featureIndex &&
                        response[3] == function)
                    {
                        return response;
                    }

                    // HID++ 2.0 协议错误响应
                    if (response[2] == 0xFF &&
                        response[3] == featureIndex &&
                        response[4] == function)
                    {
                        return response;
                    }
                }
                catch (TimeoutException)
                {
                    // 继续等待，直到总等待时间结束。
                }
            }

            return null;
        }

        private static string ToHex(byte[] data)
        {
            return BitConverter.ToString(data);
        }

        private static void Save(StringBuilder log)
        {
            string path = Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.DesktopDirectory
                ),
                "LogitechBatteryTest.txt"
            );

            File.WriteAllText(path, log.ToString(), Encoding.UTF8);
        }
    }
}
