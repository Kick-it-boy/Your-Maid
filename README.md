# Your-Maid

[简体中文](#简体中文) · [English](#english) · **[下载 / Download v0.3.4 · Windows x64 · 2.77 GB](https://pub-297e5a193f804839bc17aaf916ef82ae.r2.dev/Your-Maid-0.3.4-win-x64-offline.exe)**

![小悠待机动画 / Your-Maid idle animation](Assets/Idle.gif)

## 简体中文

Your-Maid 是一款离线 Windows 桌面助手。双击桌面上的小女仆打开聊天，把文件拖进窗口，就能请她总结内容或查找信息。对话和附件分析都在本机完成。

### v0.3.4 更新内容

**从 v0.3.3 或更早版本升级**　请先下载下方完整安装包，退出旧版，再安装到原目录。v0.3.4 是首个内置更新器的版本。

- **自动检查**　默认每天联网检查一次。内网用户可在「设置 → 常规」中关闭自动检查并保存，也可以随时点击「检查更新」。离线聊天和文档分析不需要连接更新服务。
- **按需下载**　更新窗口会显示版本、更新说明和预计下载量。点击「立即更新」后仅下载变化的文件，模型未变时无需重下。暂停或断网后，重新检查并点击「立即更新」即可续传。
- **安装与恢复**　安装前请保存工作。应用会验证更新索引签名和文件完整性，自动退出并重启。若新版启动失败，会尝试回滚。更新中断后，再次打开应用可触发恢复。
- 更新提示支持简体中文、英语、日语、西班牙语和法语。

### 桌宠大小

在「设置 → 常规 → 桌宠大小」中选择小（默认 96 × 96）、中（144 × 144）或大（192 × 192）。点击「保存」后立即生效。

### 技能与办公工具

- **7 个内置技能**　打开「添加文件 / 更多 → 使用技能」，选择会议纪要、文本润色、工作日志、计算器、日期计算、Excel 数据统计或生成 Word 文档。
- **技能管理中心**　搜索、启停和导入本地技能。工作周报可离线安装。点击「官方技能库」才会联网获取目录，应用会验证目录签名和下载文件的 SHA-256。安装后的技能可离线使用。
- **6 个本地 MCP 工具**　查询时间、统计文字、计算算式和日期、汇总 Excel 数值、生成 DOCX。需要工具的技能每次发送前都会请求授权，首次授权后自动部署本地服务。可在「部署 MCP」中关闭普通聊天的自动调用或卸载服务。
- **办公文件与低配优化**　Excel 改为单遍读取，内置计算器、日期和 Excel 技能直接显示工具结果。改进了工具异常恢复和小屏幕窗口显示。界面支持简体中文、英语、日语、西班牙语和法语。

### 会话与项目

- 在左侧新建、搜索和管理会话。聊天记录保存在本机，重启后可继续上次对话。
- 将项目关联到本地文件夹。各项目的会话、检索和说明相互独立，当前项目支持后台扫描和增量更新。
- 启用自动检索后，提问会在本机读取并缓存候选资料。回答下方列出提供给模型的文件及选段状态。手动添加附件时只分析所选附件。检索有范围限制，重要数据请核对原文。
- 在「设置 → 存储与隐私」管理缓存、导出 TXT 或 JSON、清空历史。临时聊天不写入聊天数据库和正文缓存。普通聊天、项目索引和导出文件均未加密。

### 下载安装（v0.3.4）

**[下载 Your-Maid v0.3.4 离线安装包 · Windows x64 · 2.77 GB](https://pub-297e5a193f804839bc17aaf916ef82ae.r2.dev/Your-Maid-0.3.4-win-x64-offline.exe)**　|　[版本说明与校验方法](https://github.com/Kick-it-boy/Your-Maid/releases/tag/v0.3.4)

适用于 Windows 10 1903 及以上版本、Windows 11 x64，需 .NET Framework 4.8 或更高版本。只需下载一个 EXE，双击安装后即可离线使用。已包含模型和推理引擎，无需单独安装 Ollama 或 Office。

安装包未使用 Windows 代码签名。请在运行前核对文件摘要。安装包 SHA-256 为 `be41a9dfeed13c9437f73ee2b96fb9c0a525aa82ff2ca25b1eddfd8a1adc0f07`。

### 开始使用

- **办公工具**　部署后可在普通聊天输入 `(120+80)*15%` 或 `2026-01-01 + 7`。统计 Excel 时请添加一个工作簿，单次最多 10 万个数值、128 个数值列，包含隐藏单元格。生成 Word 文档时可自行选择保存位置。
- **分析文件**　拖入 Word、Excel、文字型 PDF 或文本文件。直接点击「发送」即可总结，也可以输入问题，例如「这份合同的付款日期是哪天？」
- **核对答案**　长文件可能只分析选段。重要数据请对照原文确认，扫描件需先进行 OCR 识别。
- **控制桌宠**　按 Esc 停止生成。右键桌宠可调整闲逛设置或退出。模型闲置五分钟后自动卸载，下次使用时重新加载。

详见[交互说明](INTERACTION.md)。

### 从源码运行

1. 使用 Windows 10 1903 或更新版本的 x64 系统，安装 Visual Studio 2022 的 .NET 桌面开发工作负载和 .NET Framework 4.8 开发包。
2. 从[魔搭社区](https://modelscope.cn/models/unsloth/Qwen3.5-4B-GGUF)或 [Hugging Face](https://huggingface.co/unsloth/Qwen3.5-4B-GGUF/blob/main/Qwen3.5-4B-Q4_K_M.gguf) 下载量化模型，放到仓库根目录下的 `Models/Qwen3.5-4B-Q4_K_M.gguf`。权重和安装包不存入 Git。
3. 打开 `Your-Maid.sln`，还原 NuGet 包并运行。仓库已包含 [Windows x64 推理引擎](Runtime/llama/VERSION.txt)，支持 Vulkan 加速和 CPU 回退。

模型 SHA-256 为 `00fe7986ff5f6b463e62455821146049db6f9313603938a70800d1fb69ef11a4`。

### 构建离线安装包

安装 Visual Studio C++ x64 构建工具、VC143 CRT 和 Inno Setup 7。在仓库根目录运行以下 PowerShell 命令，将编译器路径替换为实际路径。

```powershell
.\Installer\Build.ps1 -Compiler "C:\Program Files\Inno Setup 7\ISCC.exe"
```

脚本校验模型并将安装包及 SHA-256 写入 `dist`。安装包包含权重、推理引擎和文档解析依赖，使用者无需单独安装 Ollama 或 Office。第三方组件见[许可说明](Installer/Notices.txt)。

---

## English

Your-Maid is an offline desktop assistant for Windows. Double-click the maid on your desktop to open a chat, then drop in a document to summarize it or look up details. Chat and document analysis run locally on your PC.

### What’s new in v0.3.4

**Upgrading from v0.3.3 or earlier?** Download the full installer below, close the old app and install into the same folder. v0.3.4 is the first version with a built-in updater.

- **Automatic checks.** By default the app checks online once a day. Under **Settings → General**, turn off automatic checks and save, or select **Check for updates** at any time. Chat and document analysis work offline.
- **Smaller downloads.** Review the version, release notes and estimated download size before choosing **Update now**. Only changed files are downloaded. An unchanged model stays on disk. After a pause or a lost connection, check again and choose **Update now** to resume.
- **Installation and recovery.** Save your work first. The app checks the signed update index and file integrity, then closes and restarts automatically. If startup fails, the updater attempts to roll back. Reopen the app after an interrupted update to start recovery.
- Update prompts are available in Simplified Chinese, English, Japanese, Spanish and French.

### Desktop pet size

Open **Settings → General → Desktop pet size** and choose Small (default, 96 × 96), Medium (144 × 144) or Large (192 × 192). Select **Save** to apply your choice.

### Skills and office tools

- **Seven built-in skills.** Open **Files & more → Use a skill** for meeting minutes, text polishing, work logs, arithmetic, date calculations, Excel statistics and Word documents.
- **Skill center.** Search, enable, disable or import local skills. Install Weekly report offline. Opening the official library fetches its catalog online. The app verifies the catalog signature and each downloaded file’s SHA-256. Installed skills work offline.
- **Six local MCP tools.** Check the time, count characters, calculate expressions and dates, summarize Excel columns and create DOCX files. Skills request permission before each tool-assisted message. The first approval installs the bundled service. Use **Deploy MCP** to disable automatic calls in regular chats or uninstall the service.
- **Office and performance improvements.** Excel files are read in one pass. The built-in calculator, date and Excel skills display tool results directly. This release improves recovery after tool failures and layout on smaller screens. The interface supports Simplified Chinese, English, Japanese, Spanish and French.

### Chats and projects

- Create, search and manage local conversations. Resume your last chat after restarting.
- Link projects to folders. Projects keep separate chats, instructions and search results. The active project scans files in the background and tracks changes.
- Auto search reads and caches candidate documents locally. Replies show the files supplied to the model and whether excerpts were used. Manual attachments take priority. Search coverage is limited, so verify important details against the originals.
- Open **Settings → Storage & privacy** to manage caches, export TXT or JSON and erase history. Temporary chats skip history and document caching. Regular chats, indexes and exports are unencrypted.

### Download and install (v0.3.4)

**[Download the v0.3.4 offline installer · Windows x64 · 2.77 GB](https://pub-297e5a193f804839bc17aaf916ef82ae.r2.dev/Your-Maid-0.3.4-win-x64-offline.exe)** · [Release notes and verification instructions](https://github.com/Kick-it-boy/Your-Maid/releases/tag/v0.3.4)

Requires 64-bit Windows 10 version 1903 or later or Windows 11, with .NET Framework 4.8 or later. Download and run the single EXE. It includes Qwen3.5-4B, llama.cpp, and the document readers. You can use it offline without installing Ollama or Microsoft Office.

Open **Settings → App language** to change the interface and default reply language.

The Windows installer is not code-signed. Verify the installer’s SHA-256 before running it.

`be41a9dfeed13c9437f73ee2b96fb9c0a525aa82ff2ca25b1eddfd8a1adc0f07`

### Getting started

- **Office tools.** After deployment, try `(120+80)*15%` or `2026-01-01 + 7` in a regular chat. For Excel statistics, attach one workbook with up to 100,000 numeric values across 128 numeric columns. Hidden cells are included. Choose where to save generated Word documents.
- **Analyze a file.** Drag a Word document, Excel workbook, text-based PDF, or plain text file into the chat. Click **Send** with an empty message to get a summary, or ask a question such as “When is payment due under this contract?”
- **Check the answer.** For long files, the assistant may use selected passages. Verify important figures against the original. Scanned documents need OCR first.
- **Control the assistant.** Press Esc to stop a response. Right-click the maid to adjust roaming or quit. The model unloads after five minutes of inactivity and reloads on demand.

See the [interaction guide](INTERACTION.md) (in Chinese).

### Run from source

1. Install Visual Studio 2022 with the **.NET desktop development** workload and the .NET Framework 4.8 Developer Pack on a supported Windows system.
2. Download the quantized model from [ModelScope](https://modelscope.cn/models/unsloth/Qwen3.5-4B-GGUF) or [Hugging Face](https://huggingface.co/unsloth/Qwen3.5-4B-GGUF/blob/main/Qwen3.5-4B-Q4_K_M.gguf). Save it as `Models/Qwen3.5-4B-Q4_K_M.gguf` under the repository root. Git excludes the model weights and installer.
3. Open `Your-Maid.sln`, restore NuGet packages, and run the project. The included [Windows x64 inference engine](Runtime/llama/VERSION.txt) supports Vulkan acceleration and CPU fallback.

Model SHA-256: `00fe7986ff5f6b463e62455821146049db6f9313603938a70800d1fb69ef11a4`

### Build the offline installer

Install the Visual Studio C++ x64 build tools, VC143 CRT, and Inno Setup 7. Run this PowerShell command from the repository root, adjusting the compiler path to match your installation.

```powershell
.\Installer\Build.ps1 -Compiler "C:\Program Files\Inno Setup 7\ISCC.exe"
```

The script verifies the model and writes the installer and its SHA-256 checksum to `dist`. See [third-party notices](Installer/Notices.txt) for component licenses.

[返回顶部 / Back to top](#your-maid)
