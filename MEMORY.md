# MEMORY.md — 开发记录

> 后续开发前先读本文件和 `plan.md`。遵守 `CLAUDE.md` 纪律：删除必走隔离区、全量 try-catch 记日志、每阶段跑通全部测试。

## 2026-07-30 — v1.0.0 初版（Phase 0~4 完成，Phase 5 待人工真机测试）

**已完成**：三项目解决方案（Core/App/Tests）、磁盘分析器（并行扫描+TreeMap+大文件榜单）、
16 条内置规则（rules.json，A 级 9 条 / B 级 7 条）、Dry-Run 预览、SQLite 隔离区（含崩溃一致性
Reconcile）、清理执行（占用/权限失败跳过不中断）、系统还原点/回收站/休眠 API 集成、
六页 WPF UI、31 项单元测试全过、单文件发布脚本、Inno Setup 脚本。

**关键设计决定**：

- 隔离区按"每个磁盘根一个 `WinSlim.Quarantine` 隐藏目录"，保证同盘 `File.Move` 瞬间完成且不额外占空间；SQLite 索引统一放 `%ProgramData%\WinSlim\quarantine.db`
- 崩溃一致性：登记(state=0) → 移动 → 确认(state=1)；服务启动时 `Reconcile()` 把"文件已在隔离区"的 Pending 转正、把"移动未发生"的登记删除
- 回收站（`SHEmptyRecycleBin`）与休眠（`powercfg /h off`）是 `RuleKind` 特殊规则，不走隔离区，规则的 impact 文案已向用户说明
- 规则的"最小文件年龄"同时校验创建时间与修改时间（取较新者），防止"修改时间很老但刚复制来"的文件被误删
- B 级规则一律 `enabledByDefault=false`（有单元测试强制约束），UI 中 A 级默认勾选、B 级默认不勾
- C 级（卸载残留/重复文件）不进规则库，单独 `Advisory` 模块，UI 单独一页，只展示无删除按钮
- 规则文件是随 exe 的松散文件（单文件发布也保持独立），可独立更新

**已知裁剪**（详见 plan.md）：Docker 悬空镜像未做；NuGet 只清 HTTP 缓存不碰全局包。

**环境注意**：本机开发用户级 .NET SDK（`%USERPROFILE%\.dotnet`，8.0.423），系统 PATH 里的
`C:\Program Files\dotnet` 没有 SDK。构建前需：
`$env:DOTNET_ROOT="$env:USERPROFILE\.dotnet"; $env:PATH="$env:USERPROFILE\.dotnet;$env:PATH"`
NuGet 源曾为空，已添加 nuget.org。

**2026-07-30 追加**：本机完整测试通过（Debug/Release 各 31 测试、真实系统只读 Dry-Run 检出
180.93GB、574GB C 盘扫描 44.6 秒、提权启动验证 OK）。新增第七页"关于"（AboutViewModel/AboutView）：
版本号、版权、开发者联系方式（Telegram @Dingjin2025）、五条免责声明；设置页原"关于"块已移除。

**2026-07-30 UI 重设计**：新增 `Themes/Styles.xaml` 设计系统（slate+emerald 配色、卡片阴影圆角、
重绘 Button/TextBox/ComboBox/ScrollBar/ListView/Expander/GroupBox 模板、A/B/C 等级徽章），
侧栏改为图标导航（Segoe MDL2 Assets 字形，PageItem 加 Icon 字段）。TreeMap 换主题色板+圆角矩形。
注意：Debug 构建是框架依赖型，本机系统 dotnet 只有 5.0/6.0 运行时，直接跑 Debug exe 会弹"安装
.NET"错误框——真机验证一律用自包含的 publish\WinSlim.exe。截屏冒烟验证界面渲染正常。

**下一步（按 plan.md Phase 5）**：虚拟机测试矩阵（Win10/Win11 × 满盘/正常 × 标准/管理员用户）、
清理中强制关机的索引一致性实测、扫描 500GB 盘性能实测、（可选）代码签名。
