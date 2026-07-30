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

## 部署

1. 单文件发布：

   ```powershell
   powershell -ExecutionPolicy Bypass -File scripts\publish.ps1
   ```

   产物在 `publish\`：`WinSlim.exe`（约 156MB，自包含）+ `Rules\rules.json`（可独立替换更新规则库，无需重新编译）。

2. 安装包（可选）：安装 [Inno Setup 6](https://jrsoftware.org/isinfo.php)，编译 `installer\WinSlim.iss`，产出 `installer\output\WinSlim-Setup-1.0.0.exe`。

3. 代码签名（可选但建议）：清理类软件易被杀软误报，正式分发前对 exe 和安装包签名。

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
