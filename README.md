<p align="center">
  <img src="WinSlim.App/Assets/logo.png" width="128" alt="WinSlim logo" />
</p>

# WinSlim

安全、透明、可还原的 Windows 磁盘瘦身工具。核心理念：**宁可少删，不可误删**。

三大安全原则：

1. **白名单规则制** — 只清理内置规则库（`Rules/rules.json`）中确认安全的位置，绝不启发式猜测删除
2. **隔离区** — 清理 = 移动到同盘隔离区（SQLite 索引），保留期内可一键还原，到期才物理删除
3. **默认 Dry-Run** — 先只读扫描出"能删什么、能释放多少"的预览，用户确认后才执行

明确不做：注册表清理、`System32`/`Program Files` 内的任何文件、内存优化等玄学功能。

## 功能

| 页面 | 说明 |
|------|------|
| 清理 | 按规则库扫描（A 级默认勾选 / B 级需逐项确认），带中文说明，B 级清理前自动创建系统还原点 |
| 磁盘分析 | 只读扫描：文件夹树 + TreeMap 可视化（双击下钻）+ 大文件榜单（>500MB 仅展示） |
| 建议（仅展示） | C 级：卸载残留检测（与注册表卸载列表交叉比对）、重复文件哈希分组，只提示不删除 |
| 隔离区 | 查看/搜索/单项还原/一键还原/删除过期项/清空 |
| 设置 | 隔离区保留天数（7/14/30 天）、每条规则的开关 |
| 日志 | 每次清理的详细留痕（删了什么、释放多少、跳过原因） |

## 环境要求

- 开发：.NET 8 SDK，Windows 10/11
- 运行：发布版为 self-contained 单文件，无需安装 .NET 运行时；需要管理员权限（UAC 自动请求）

## 运行（开发模式）

```powershell
cd WinSlim
dotnet build
# 由于 app.manifest 要求管理员权限，需从管理员终端运行：
.\WinSlim.App\bin\Debug\net8.0-windows\WinSlim.exe
```

## 测试

```powershell
dotnet test
```

覆盖：规则匹配（模式/年龄/排除/递归/通配符路径）、隔离区往返（隔离→还原内容完好）、
占用文件跳过不中断、崩溃一致性（登记撤销）、到期清理、设置读写、重复文件分组。

**真机验收必须在虚拟机中进行**（Hyper-V/VMware 快照，测完回滚），测试矩阵见 `plan.md` Phase 5。

## 构建发布版（.exe）

### 一键构建（推荐）

```powershell
powershell -ExecutionPolicy Bypass -File scripts\build.ps1
```

一条命令同时产出两种版本到 `dist\` 目录：

| 产物 | 说明 |
|------|------|
| `WinSlim-1.0.0-portable.zip` | **免安装版**。解压即用：右键 `WinSlim.exe` → 以管理员身份运行（或直接双击，UAC 会自动请求提权）。自包含 .NET 运行时，无任何依赖 |
| `WinSlim-Setup-1.0.0.exe` | **安装版**。标准安装向导：安装到 Program Files、创建开始菜单/桌面快捷方式、支持控制面板卸载 |

前置条件：

1. **.NET 8 SDK**（两种版本都需要）：

   ```powershell
   winget install Microsoft.DotNet.SDK.8
   ```

2. **Inno Setup 6**（仅安装版需要，缺失时脚本会自动跳过安装版只出免安装版）：

   ```powershell
   winget install -e --id JRSoftware.InnoSetup --scope user
   ```

### 分步构建

只要免安装版的单文件 exe：

```powershell
powershell -ExecutionPolicy Bypass -File scripts\publish.ps1
# 产物在 publish\：WinSlim.exe（自包含单文件）+ Rules\rules.json（可独立替换更新规则库）
```

只重新编译安装包（需先执行过 publish）：

```powershell
& "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe" installer\WinSlim.iss /Odist
```

### 版本号更新

发新版本时需同步修改三处：`WinSlim.App\WinSlim.App.csproj` 与 `WinSlim.Core\WinSlim.Core.csproj` 的 `<Version>`、`installer\WinSlim.iss` 的 `#define MyAppVersion`、`scripts\build.ps1` 的 `$version`。

### 代码签名（可选但建议）

清理类软件易被杀毒软件误报，正式分发前建议对 `WinSlim.exe` 和安装包进行代码签名。

## 数据位置

- 设置 / 日志 / 隔离区索引：`C:\ProgramData\WinSlim\`
- 隔离的文件：各磁盘根目录下的隐藏文件夹 `WinSlim.Quarantine\{日期}\{原目录哈希}\`（同盘移动，不额外占空间）
- 卸载程序不会删除以上数据，以保证已隔离文件仍可手动找回

## 项目结构

```
WinSlim.Core   核心类库：磁盘扫描、规则引擎、隔离区、清理执行、系统集成（还原点/回收站/休眠）
WinSlim.App    WPF 界面（MVVM, CommunityToolkit.Mvvm）
WinSlim.Tests  xUnit 单元测试
scripts        发布脚本
installer      Inno Setup 安装包脚本
```

开发过程记录见 `MEMORY.md`，分阶段计划与验收标准见 `plan.md`。
