# WinSlim 分步开发计划与验收状态

> 依据 `WinSlim开发.md` 制定。每个 Phase 有明确验收标准，验收通过才进入下一阶段。
> 状态标记：✅ 已完成（含自动化验证） / 🔶 代码完成，待真机验收 / ⬜ 未开始

## Phase 0 — 项目骨架 ✅

- [x] .NET 8 解决方案：`WinSlim.Core`（类库）+ `WinSlim.App`（WPF, MVVM/CommunityToolkit）+ `WinSlim.Tests`（xUnit）
- [x] `app.manifest` 配置 `requireAdministrator` + `longPathAware`
- 验收：`dotnet build` 通过，0 警告 ✅；管理员身份启动空窗口 🔶（需人工真机确认 UAC 弹窗）

## Phase 1 — 磁盘分析器（只读） ✅ / 🔶

- [x] `DiskScanner`：浅层并行递归扫描，跳过重解析点（防符号链接死循环），`IgnoreInaccessible` 处理权限异常
- [x] 大文件榜单：>500MB Top 100，仅展示
- [x] `TreeMapControl`：简化版 Squarified TreeMap，双击下钻
- 验收：不崩溃、不卡 UI（扫描在后台线程，可取消）✅；"500GB < 2 分钟"需真机实测 🔶

## Phase 2 — 规则引擎 + Dry-Run ✅

- [x] JSON 规则 Schema：id/名称/中文描述/影响说明/路径（环境变量+目录通配符）/文件模式/排除模式/最小文件年龄/安全等级/默认开关
- [x] `RuleEngine`（纯只读扫描）+ `PreviewService`（含回收站/休眠文件的特殊预览）
- [x] 内置规则 16 条：A 级 9 条（Temp×2、回收站、缩略图、更新缓存、三大浏览器缓存、Prefetch 默认关）、B 级 7 条（Windows.old、休眠、Minidump、MEMORY.DMP、npm/pip/NuGet 缓存）
- 验收：规则匹配逻辑单元测试 13 项全过 ✅

## Phase 3 — 隔离区 + 清理执行 ✅

- [x] `QuarantineService`：同盘移动到 `{盘}\WinSlim.Quarantine\{日期}\{原目录哈希}\`，SQLite 索引
- [x] 崩溃一致性：先登记(Pending)→移动→确认(Active)，启动时 `Reconcile()` 修复
- [x] 还原（原位置冲突自动改名）、到期清理（启动时自动）、手动清空
- [x] 边界处理：占用文件跳过并记录、只读属性清除、`\\?\` 长路径前缀、权限不足跳过
- [x] 系统还原点：`SRSetRestorePointW`，失败时警告 + 二次确认
- [x] 回收站走 `SHEmptyRecycleBin`、休眠走 `powercfg /h off`（特殊规则，不经隔离区，UI 中已注明）
- 验收：清理→还原→内容完好回原位 ✅（单元测试）；占用文件不中断流程 ✅（单元测试）

## Phase 4 — UI ✅ / 🔶

- [x] 清理页：扫描→按安全等级分组展示，A 级默认勾选、B 级默认不勾，每项中文"是什么/为何可删/有何影响"+ 文件列表
- [x] 建议页（C 级仅展示）：卸载残留（注册表交叉比对）、重复文件（SHA-256 分组）
- [x] 隔离区页、设置页（保留天数/规则开关）、日志页
- 验收：编译通过 ✅；界面交互需人工真机走查 🔶

## Phase 5 — 测试与打包 🔶

- [x] 单元测试 31 项全部通过
- [x] 单文件发布脚本 `scripts\publish.ps1`（self-contained，产物已验证生成）
- [x] Inno Setup 脚本 `installer\WinSlim.iss`（需装 Inno Setup 6 后编译）
- [ ] **人工：虚拟机测试矩阵**（Hyper-V/VMware 快照）：
  - Windows 10 22H2 / Windows 11 23H2+
  - C 盘接近满 / 正常
  - 标准用户（UAC 提权）/ 管理员
  - 压力测试：清理中强制关机 → 重启后隔离区索引一致（代码已按此设计，需实测）
- [ ] 人工：代码签名（可选）

## 已知范围裁剪（相对开发指导）

- Docker 悬空镜像清理未实现：无法走隔离区、依赖 docker CLI，与"可还原"原则冲突，留给 v2 评估
- npm 缓存路径同时覆盖新旧两个位置（%LocalAppData%/%AppData%），不存在的路径自动跳过
- NuGet 规则只清 HTTP/v3 缓存，不碰全局包目录（`.nuget\packages`），避免破坏本地开发体验

## v2+ 展望（未开工）

重复文件清理执行、定时自动清理（仅 A 级）、空间趋势图、规则库在线更新
