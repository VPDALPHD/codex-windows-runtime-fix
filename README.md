# Codex Windows 运行时修复工具

[**下载桌面版 EXE**](https://github.com/VPDALPHD/codex-windows-runtime-fix/releases/download/v1.1.0/Codex-Repair.exe) · [下载 ZIP（含脚本和源码）](https://github.com/VPDALPHD/codex-windows-runtime-fix/releases/download/v1.1.0/Codex-Windows-Runtime-Fix-v1.1.0.zip) · [版本说明和校验值](https://github.com/VPDALPHD/codex-windows-runtime-fix/releases/tag/v1.1.0)

当 Windows 版 Codex（ChatGPT 桌面应用）在更新后反复“未响应”，尤其是启动或打开设置时，请检查日志。如果 **`cua_node` 目录反复出现 `EPERM` 和 `rename_staging`**，这个社区工具可以从本机安装包重建缺失的 Node.js 运行时缓存。

## 桌面版 · v1.1.0

1. 下载并运行 **`Codex-Repair.exe`**。首次使用前建议保存工作并从系统托盘退出 Codex。
2. 在第一个对话框选 **是**，安装到当前用户目录、创建桌面快捷方式并立即修复。选 **否** 可以只修复一次。
3. 在第二个对话框选择是否开启 **更新后自动修复**。默认选项为手动修复。
4. 等待“运行时文件校验通过”，再打开 Codex。以后双击桌面上的 **Codex 一键修复** 即可，下载的 EXE 可以删除。

快捷方式按当前用户的实际桌面路径生成。它只执行修复，不启动或关闭 Codex。如果已有其他同名快捷方式，请先将旧快捷方式改名。程序会保留已有的其他任务。

> 桌面版面向 Windows x64，使用系统自带的 Windows PowerShell 和 .NET Framework 4.5 或更高版本。EXE 未做代码签名。可核对发布页的 SHA-256，或下载源代码自行编译。请遵守本机安全策略。

### 自动修复与卸载

- 选择自动修复后，工具在 Windows 任务计划程序创建 `Codex-Runtime-Fix-<当前用户 SID>`。它以当前用户权限运行，要求该用户已登录。收到 Codex 安装或更新事件后延迟 3 秒运行，失败时最多尝试 3 次。平时没有常驻进程。
- 自动模式的桌面快捷方式在修复成功后检查任务，若任务缺失则重新创建。已停用的任务会保留停用状态。要改用手动模式，重新运行下载的 EXE，安装时选择不开启自动修复，再到任务计划程序删除原任务。
- 安装目录为 `%LOCALAPPDATA%\CodexRuntimeFix`，其中的 `last-run.log` 记录最近一次校验。仅修复一次也会在这里留下脚本和日志。
- 卸载时先删除上述任务，再删除桌面快捷方式和安装目录。Codex 正在使用的运行时缓存可以保留。

## 脚本版与自行编译

下载 ZIP 并完整解压。双击 **`Repair-Codex.cmd`** 即可单次修复，需与 `Repair-CodexRuntime.ps1` 放在一起。看到 `Codex runtime OK.` 表示成功。脚本版不会安装桌面入口或计划任务。

从源码编译时，在仓库目录使用 PowerShell 运行 `.\Build.ps1`。构建使用本机 .NET Framework x64 C# 编译器，将同一份 PowerShell 修复脚本嵌入 `Codex-Repair.exe`。GitHub 的 **Code → Download ZIP** 提供源码，预编译程序请从上方发布链接下载。

## 怎么确认适用

按 `Win + R`，输入 `%LOCALAPPDATA%\Codex\Logs`。打开最新日期下的日志，搜索 `bundled_executable_relocation_failed`。重点看同一条记录里有没有下面三个特征。

| 字段 | 预期内容 |
| --- | --- |
| `destinationPath` | 路径包含 `\runtimes\cua_node\` |
| `errorCode` | `EPERM` |
| `operation` | `rename_staging` |

如果缺少这些特征，建议先排查其他原因。修复后可以用同样的方法检查**新日志**。出现 `component=node` 和 `runtimeSource=copied`，说明 Codex 已识别本地副本。之前的错误记录会保留。

## 为什么会卡住

在实测版本中，Codex 先将运行时复制到临时目录，再把目录重命名为正式缓存目录。最后一步失败时，应用会尝试清理临时副本。下次查找运行时又会重新复制，主线程在此期间可能无法及时响应窗口操作。

测试机器上每份运行时约 233 MiB，共 2,164 个文件。多次重试会累积磁盘写入量，实际占用取决于清理结果。具体是什么阻止了重命名，尚未确定。

## 脚本做了什么

- 通过 Windows PowerShell 的 `Get-AppxPackage` 定位当前用户的 `OpenAI.Codex`，读取安装目录中的 `app\resources\cua_node`。
- 依据 `manifest.json`、`bin/node.exe` 和 `bin/node_repl.exe` 的文件名及 SHA-256 摘要，计算当前版本使用的 16 位十六进制目录名。
- 如果目标已存在，逐个校验源文件对应的副本。发现缺失或内容不一致就停止，保留原目录。
- 如果目标缺失，先复制到独立临时目录，逐文件校验 SHA-256，再尝试重命名。若目录暂时被占用，每隔 500 毫秒重试一次，最多尝试 40 次，期间无需重新复制。
- 最终写入 `%LOCALAPPDATA%\OpenAI\Codex\runtimes\cua_node\<版本哈希>\`。结束时尝试清理本次创建的临时目录。

脚本不下载可执行文件，不改安装包、聊天记录、账号、插件或系统超时设置，也不安装后台服务。

## 常见输出

| 窗口提示 | 含义与处理 |
| --- | --- |
| `Verified … files (SHA-256).` | 安装包中的文件均已在副本中找到，内容校验通过。 |
| `Ready at …` | 新缓存已就绪。 |
| `Runtime already present.` | 当前缓存已经通过校验，无需重复复制。 |
| `Expected one healthy Codex installation.` | 检查当前账号的 Microsoft Store 版 Codex 是否安装完整，等待更新结束后再试。 |
| `Unknown runtime layout.` | 当前安装目录结构与脚本预期不同，请先核对版本。 |
| `Runtime file mismatch` 或找不到文件 | 关闭 Codex，检查报错路径。若现有缓存损坏，先把对应哈希目录移到缓存目录外备份，再运行脚本。 |
| `Access denied` 或拒绝访问 | 退出 Codex，确认当前账号能写入缓存目录，并检查是否有软件占用文件。 |

若 Windows 提示禁止运行脚本，请遵守本机的脚本执行策略。反馈问题时请附 Windows 版本、Codex 包版本和脱敏后的相关错误行，隐去用户名、账号及私有路径。

## 测试范围

Windows 10 专业版 22H2（19045）x64，Microsoft Store 版 Codex。修复脚本已在多个版本上完成缓存重建，包含 26.1218.6710.0。桌面版已验证中文路径下的快捷方式生成、任务注册与重复检查、计划任务手动触发和 2,184 个文件的校验。事件筛选条件已匹配历史更新记录。下一次真实更新能否触发仍需验证，Windows 11 尚未实测。
