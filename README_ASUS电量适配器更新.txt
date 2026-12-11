Wireless Battery Monitor - ASUS ROG battery adapter update

本次更新：
- 新增 AsusBatteryAdapter.cs。
- ROG Delta II 2.4GHz 接收器（VID 0B05 / PID 1AFA）：只发送 CC 12 07 电量查询和 CC 12 08 充电状态查询。
- ROG OMNI 接收器（VID 0B05 / PID 1ACE）：尝试独立的鼠标 03 12 07 与键盘 02 12 01 电量查询。
- 只有收到对应 report ID + 命令回显且电量在有效范围内，才显示电量。
- 没有响应或响应不符合协议时，不伪造电量。
- 任务栏和设置窗口移除竖线分隔，改为空格间距。

安装：
1. 备份当前项目。
2. 将本包中所有 .cs 文件覆盖项目同名文件；新增 AsusBatteryAdapter.cs。
3. 保留现有 .csproj，不需要添加 NuGet 包。
4. 在项目目录执行 dotnet build。

重要测试说明：
- Delta II 协议针对 2.4GHz 接收器；蓝牙模式不支持这套查询。
- OMNI 接收器使用分开的 HID collection。此版本按返回帧回显筛选正确通道。
- 这份代码尚未在你的 Windows 设备上实机验证。编译成功不等于协议已经实机读数成功。
