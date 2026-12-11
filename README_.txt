Wireless Battery Monitor - 第一阶段：通用设备管理中心 + 设备显示设置

本阶段新增：
1. HID 设备自动扫描与物理设备去重。
2. 设备显示设置窗口，可勾选任务栏显示的设备。
3. 选择结果保存到 %AppData%\WirelessBatteryMonitor\settings.json。
4. 已接入 Logitech HID++ 2.0 作为第一个协议适配器，可扫描接收器 1-6 号槽位。
5. 任务栏根据勾选的设备动态排列；未读到电量显示 --%。
6. 保留原有透明悬浮窗、任务栏定位、全屏隐藏逻辑。

安装步骤：
1. 先退出 WirelessBatteryMonitor。
2. 备份项目中的 MainForm.cs。
3. 将本压缩包内 MainForm.cs 覆盖项目原文件。
4. 将以下新增文件放到 .csproj 所在目录（与 MainForm.cs 同级）：
   - DeviceModels.cs
   - DeviceSettingsStore.cs
   - HidDeviceDiscovery.cs
   - LogitechHidppAdapter.cs
   - DeviceManager.cs
   - DeviceSettingsForm.cs
5. 不要删除项目原来的 LogitechBatteryReader.cs、DeviceScanner.cs、LogitechBatteryTest.cs；本阶段 MainForm 不再调用旧诊断扫描和旧单设备读取类。
6. 确认项目已经安装 HidSharp 2.6.4（此前安装过则不需要重复安装）。
7. 在 VS Code 终端执行：
   dotnet build
8. 编译成功后执行：
   Start-Process .\bin\Debug\net10.0-windows\WirelessBatteryMonitor.exe
9. 右键系统托盘图标，选择“设备显示设置...”。

重要说明：
- 当前通用扫描阶段枚举 Windows 可见的 HID 设备，并按物理身份尽量去重。
- “已识别”不等于“已支持读取电量”。未知协议设备会列出，电量显示 --%，可以取消勾选。
- 当前真正接入的电量协议适配器是 Logitech HID++ 2.0。
- BLE GATT Battery Service、更多厂商私有协议、接收器配对槽位的具体子设备名称，将在后续阶段增加。
- 某些 USB/2.4GHz 接收器目前只能被识别为接收器，尚不能通用地枚举其下所有配对设备。
- 本阶段代码尚未在用户 Windows 电脑上编译验证；请以本机 dotnet build 结果为准。
