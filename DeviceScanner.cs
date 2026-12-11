
using System;
using System.IO;
using System.Text;
using HidSharp;

namespace WirelessBatteryMonitor
{
    public static class DeviceScanner
    {
        public static void ScanToFile()
        {
            StringBuilder result = new StringBuilder();

            result.AppendLine("Wireless Battery Monitor");
            result.AppendLine("HID 设备详细扫描报告");
            result.AppendLine("扫描时间：" + DateTime.Now);
            result.AppendLine("================================");

            try
            {
                var devices = DeviceList.Local.GetHidDevices();

                foreach (HidDevice device in devices)
                {
                    result.AppendLine();

                    result.AppendLine("厂商：" + SafeGet(() => device.GetManufacturer()));
                    result.AppendLine("产品：" + SafeGet(() => device.GetProductName()));
                    result.AppendLine("序列号：" + SafeGet(() => device.GetSerialNumber()));

                    result.AppendLine(
                        "VID：0x" + device.VendorID.ToString("X4")
                    );

                    result.AppendLine(
                        "PID：0x" + device.ProductID.ToString("X4")
                    );

                    result.AppendLine(
                        "输入报告长度：" +
                        device.GetMaxInputReportLength()
                    );

                    result.AppendLine(
                        "输出报告长度：" +
                        device.GetMaxOutputReportLength()
                    );

                    result.AppendLine(
                        "特征报告长度：" +
                        device.GetMaxFeatureReportLength()
                    );

                    result.AppendLine(
                        "设备路径：" + device.DevicePath
                    );

                    result.AppendLine("--------------------------------");
                }
            }
            catch (Exception ex)
            {
                result.AppendLine("扫描失败：" + ex.Message);
            }

            string filePath = Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.DesktopDirectory
                ),
                "WirelessBatteryMonitor_HID_Detail.txt"
            );

            File.WriteAllText(
                filePath,
                result.ToString(),
                Encoding.UTF8
            );
        }

        private static string SafeGet(Func<string> getter)
        {
            try
            {
                return getter() ?? "(未提供)";
            }
            catch
            {
                return "(无法读取)";
            }
        }
    }
}
