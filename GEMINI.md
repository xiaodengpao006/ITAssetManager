# Antigravity 智能体项目规则与操作安全守则 (GEMINI.md)

## 1. 核心项目信息
- **项目名称**：ITAssetManager (IT 资产管理系统)
- **技术栈**：.NET 10.0 / WPF (Windows Presentation Foundation) / C# 13
- **工作区路径**：`d:/Antigravity/ITAssetManager`
- **核心分支**：`feature/v2.0-inventory`
- **关键基线**：已通过全量 22 窗体 BAML 验证与 12 大 SPA 工作台路由测试（Tag: `0db4b70`）。

---

## 2. 🚨 强制安全红线（AI 行为安全防御，违反将导致灾难性后果）

### 规则 1：绝对禁止破坏性删除指令
- **严禁** 执行非安全或破坏性文件与目录删除命令，包括但不限于：
  - `Remove-Item -Recurse -Force`（跨级或根级递归强制删除）
  - `rmdir /s /q`、`del /f /s /q`
  - `git clean -fdx` / `git clean -fd`（直接抹除未跟踪源码）
  - `git reset --hard`（直接丢弃工作区代码）
- 若必须清理临时编译产物，必须显式限定在 `bin/`、`obj/` 目录，绝不允许通配整个项目。

### 规则 2：锁定工作区绝对边界（防跨目录误操作）
- 所有读写、分析、编译操作**必须严格限制在当前项目根目录**（`d:/Antigravity/ITAssetManager`）内。
- **严禁跨目录移动或重命名**父目录（`d:/Antigravity/`）或兄弟目录（如 `d:/Antigravity/IT工具/` 等）。
- 绝不能将其他项目的结构或文件盲目复制覆盖至本项目。

### 规则 3：重大架构改造与重构前置防护
- 在执行任何大规模界面改造、菜单重构、依赖重构前：
  1. 先执行 `git status` 确认当前状态；
  2. 若有重要代码或新特性，必须先创建保护性分支（例如 `git branch backup/xxx`）或创建快照；
  3. 严禁在工作区未备份的情况下连续执行大范围文件重写。

### 规则 4：发布与编译验证闭环
- 代码修改完成后，必须执行以下验证确保代码健康度：
  1. `dotnet build ITAssetManager.slnx` 确保 0 错误；
  2. `dotnet run --project uitest/wpf-smoke/wpf-smoke.csproj` 确保全部窗体 BAML 与 SPA 路由通过；
  3. 确保行尾采用统一 Windows CRLF 规范，避免多重换行符导致 XAML 语法异常。
