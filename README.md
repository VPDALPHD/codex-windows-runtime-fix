# Codex Windows 运行时修复工具

当 Windows 版 Codex 在更新后反复弹出“未响应”，尤其是启动或打开设置时，可以先检查日志。如果 **`cua_node` 目录反复出现 `EPERM` 和 `rename_staging`**，这个工具可以帮你从本机安装包重建缺失的 Node.js 运行时缓存。

这是社区提供的独立修复脚本。仓库只包含脚本和说明，运行时由你电脑上已安装的 Codex 提供。

## 快速使用

1. 点击仓库右上方的 **Code → Download ZIP**，把压缩包完整解压到本地文件夹。
2. 保存手头的工作，建议先从系统托盘退出 Codex，避免同时写入缓存。
3. 保持 `Repair-Codex.cmd` 和 `Repair-CodexRuntime.ps1` 在同一文件夹，用安装 Codex 的 Windows 账号双击 **`Repair-Codex.cmd`**。
4. 看到 **`Codex runtime OK.`** 后按任意键关闭窗口，重新打开 Codex，试试进入设置。

通常无需管理员权限，也无需另装 Node.js。运行时文件随 Codex 版本变化。只有更新后再次出现相同错误时，才需要重新运行。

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

在 Windows 10 专业版 22H2（19045）、Microsoft Store 版 Codex `26.1209.2770.0` x64 上测试过空缓存重建、已有缓存复检和运行时启动。应用日志确认已加载修复后的副本。其他版本可能改变缓存算法或目录布局，Windows 11 尚未实测。
