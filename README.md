# Wireless Battery Monitor

**Windows 无线设备电量监控工具**

一款基于 C# 和 .NET 10 开发的 Windows 桌面应用，用于自动识别已连接的无线设备、读取设备电量，并在任务栏区域实时展示多个设备的电量状态。

项目采用可扩展的设备协议适配架构，致力于兼容不同品牌、不同连接方式的无线设备。

## 项目简介

Wireless Battery Monitor 是一个面向 Windows 用户的无线设备电量监控工具。

针对 Windows 系统中不同品牌无线设备电量信息分散、缺少统一查看入口的问题，实现了统一的设备识别、电量读取和任务栏展示功能。

项目不仅关注当前设备的兼容性，也注重底层架构的可扩展性，方便后续接入更多品牌和设备协议。

## 核心功能

- **设备自动识别**：枚举系统中已连接的 HID 设备，获取设备基本信息。
- **多设备监控**：支持同时监控多个无线设备的电量。
- **设备电量读取**：通过设备协议读取真实电量，不支持读取的设备明确标记状态。
- **品牌协议适配**：已实现 Logitech HID++ 和 ASUS ROG Delta II 私有协议的电量读取。
- **设备热插拔**：支持设备连接、断开后的识别与列表更新。
- **自定义设备管理**：支持选择需要显示的设备、自定义设备名称和设备类型。
- **任务栏显示**：通过轻量级悬浮窗口展示多个设备的电量信息。
- **独立部署**：支持 Windows x64 单文件、自包含发布。

## 技术栈

| 技术 | 用途 |
|---|---|
| C# | 主要开发语言 |
| .NET 10 | 应用程序运行框架 |
| WinForms | Windows 桌面界面 |
| HidSharp | HID 设备枚举与通信 |
| HID / HID++ | 无线设备数据读取 |
| ASUS 私有协议 | ASUS 设备电量读取 |
| Windows API | Windows 系统及设备交互相关能力 |
| Git | 版本管理 |

## 项目架构

项目采用分层和协议适配的设计思路，将设备发现、设备身份管理、电量读取与界面展示分离。

```text
Wireless Battery Monitor
│
├── MainForm
│   └── 主界面与任务栏显示
│
├── DeviceManager
│   └── 设备发现、识别、管理
│
├── BatteryAdapters
│   ├── Logitech HID++ Adapter
│   ├── ASUS Battery Adapter
│   ├── Standard HID Adapter
│   └── BLE GATT Adapter（扩展方向）
│
├── DeviceSettings
│   └── 设备选择、类型和名称设置
│
└── BatteryDevice
    └── 统一设备数据模型
```

*注：以上为项目逻辑架构示意，具体目录和类名以仓库实际代码为准。*

## 设备兼容性

目前已完成的协议适配：

### Logitech

- Logitech HID++ 协议。
- 支持通过兼容的 Logitech 接收器读取设备电量。
- 已实现真实电量读取。

### ASUS

- ASUS ROG Delta II。
- 通过 2.4GHz 接收器进行 HID 私有协议通信。
- 已实现电量及充电状态读取。

### 其他设备

项目采用可扩展协议适配架构，后续计划逐步支持：

- 标准 HID 电池报告。
- BLE GATT Battery Service。
- 更多品牌的私有设备协议。
- 无线键盘、鼠标、耳机及游戏手柄等设备。

**注意：** 不同设备的电量读取能力取决于其硬件、连接方式及厂商协议。并非所有无线设备都开放电量读取接口。

## AI 辅助开发

本项目采用 AI 辅助编程与人工验证相结合的开发方式。

AI 辅助参与：

- 需求分析与功能拆解。
- 软件架构设计与代码编写。
- C# 代码重构与功能迭代。
- HID 协议资料分析与问题排查。
- 编译错误和运行异常分析。
- 软件发布与部署优化。

开发过程中结合实际设备通信、原始 HID 报文分析、编译和运行测试验证代码，确保功能实现符合实际运行结果。

## 开发环境

- 操作系统：Windows 10 / Windows 11
- 开发语言：C#
- SDK：.NET 10
- IDE：Visual Studio Code
- 设备通信库：HidSharp 2.6.4

## 本地运行

克隆项目：

```powershell
git clone <你的GitHub仓库地址>
cd Battery
```

安装项目依赖：

```powershell
dotnet restore
```

编译项目：

```powershell
dotnet build
```

运行项目：

```powershell
dotnet run
```

## 发布与打包

项目支持 Windows x64 自包含单文件发布。

执行：

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false
```

发布文件位于：

```text
bin/Release/net10.0-windows/win-x64/publish/
```

将发布目录中的文件交付给其他 Windows x64 用户即可运行，无需另外安装 .NET 运行环境。

## 性能表现

- 运行内存：实测约 16.3 MB。
- 运行方式：Windows 后台运行。
- 发布方式：.NET Self-contained / Single-file。

*内存数据为开发环境中的一次实际测量结果，具体占用会因系统环境、连接设备数量和运行状态而变化。*

## 项目开发计划

- [x] Windows 桌面应用基础框架
- [x] 多设备电量展示
- [x] Logitech HID++ 电量读取
- [x] ASUS ROG Delta II 电量读取
- [x] 设备自定义名称及类型
- [x] 任务栏悬浮显示
- [x] Windows x64 独立发布
- [ ] 完善标准 HID 电池协议适配
- [ ] 扩展 BLE GATT 电池服务支持
- [ ] 增加更多品牌及设备协议
- [ ] 完善设备兼容性测试
- [ ] 优化长期运行稳定性

## 项目说明

本项目为个人独立开发项目，主要用于学习和实践 C# 桌面开发、Windows HID 设备通信、硬件协议适配及 AI 辅助软件开发。

欢迎交流与反馈。

---

**Wireless Battery Monitor**  
*One place to monitor your wireless devices.*
