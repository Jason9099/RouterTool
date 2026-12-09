# RouterTool — Windows 静态路由管理工具

专为经常需要连接远端 PLC、工控机及跨网段设备的工程师打造的轻量级 Windows 静态路由桌面工具，彻底替代手工复制粘贴 `route add` / `route delete` 命令行。

## 核心功能

- **快速添加静态路由**：
  - 支持直接输入 CIDR（如 `192.168.10.0/24`、`192.168.10.10/32`），自动拆分目标网段与子网掩码并归整主机位。
  - 自动枚举本机 IPv4 网卡、接口索引（IF）与默认网关，选中网卡自动回填网关。
  - 默认添加**临时路由**（重启电脑后失效），按需勾选 **永久路由 (`-p`)**。
  - 实时预览即将执行的 `route` 命令，支持一键复制。
- **常用 PLC 路由预设**：
  - 支持按厂区/项目分组管理常用静态路由，配置以 JSON 保存在程序同目录 `presets.json`（绿色便携，便于备份分享）。
  - 实时比对系统活跃路由表，自动标注每条预设“已生效 (临时/永久)”或“未生效”。
  - 支持单条一键启用/停用，以及按当前分组**一键批量启用/停用**。
- **系统 IPv4 路由表管理**：
  - 通过 Windows 原生 `iphlpapi.dll`（`GetIpForwardTable`）读取路由表，完全不受中英文系统语言影响。
  - 结合注册表 `PersistentRoutes` 准确标注每条路由的“永久 (-p) / 临时”属性。
  - 支持关键词搜索、隐藏系统环回/广播/组播杂项、单条或勾选批量删除，删除 `0.0.0.0` 默认路由时提供高危二次确认防护。
  - 支持将现有活跃路由一键“存为常用预设”。
- **快捷 Ping 连通性验证**：
  - 支持对快速添加目标或预设 PLC IP 一键发起异步 Ping 测试，直观显示延迟与可达状态。
- **内置管理员提权**：
  - 通过 `app.manifest` 配置 UAC 提权，双击启动即可执行路由增删操作。

## 运行环境

- Windows 10 / Windows 11 (x64)
- [.NET 11 Desktop Runtime](https://dotnet.microsoft.com/)（本机直接运行 `publish/RouterTool.exe` 即可）

## 快速开始

### 直接运行已发布程序

双击 `publish/RouterTool.exe`（会弹出 UAC 管理员权限确认框）。

### 从源码构建与测试

```powershell
# 构建解决方案
dotnet build RouterTool.sln -c Release

# 运行单元测试
dotnet test tests/RouterTool.Tests/RouterTool.Tests.csproj -c Release

# 发布便携单文件 EXE
dotnet publish src/RouterTool/RouterTool.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish
```

## 目录结构

```text
RouterTool/
├── RouterTool.sln
├── publish/                  # 发布产物 (RouterTool.exe)
├── src/RouterTool/           # WPF 桌面应用源码
│   ├── Helpers/              # IP/CIDR 校验与 route 命令构建
│   ├── Models/               # 路由条目、预设、网卡模型
│   ├── Services/             # iphlpapi / route.exe / 网卡 / 预设 / Ping 服务
│   ├── ViewModels/           # MainViewModel
│   ├── Views/                # MainWindow 与 PresetDialog
│   └── Resources/            # 现代浅色主题样式
└── tests/RouterTool.Tests/   # xUnit 单元测试
```
