# Your-Maid

Windows 桌面助手，使用 WPF、llama.cpp 和 Qwen3.5-4B 在本机完成对话与附件分析。双击桌宠打开聊天，可拖入 Word、Excel、文字型 PDF 和文本文件。模型闲置五分钟自动卸载。详见[交互说明](INTERACTION.md)。

![桌宠待机](Assets/Idle.gif)

## 下载安装

**[下载 Your-Maid v0.2.0 离线安装包 · Windows x64 · 2.77 GB](https://pub-297e5a193f804839bc17aaf916ef82ae.r2.dev/Your-Maid-0.2.0-win-x64-offline.exe)**　|　[版本说明与校验方法](https://github.com/Kick-it-boy/Your-Maid/releases/tag/v0.2.0)

适用于 Windows 10 1903 及以上版本、Windows 11 x64，需 .NET Framework 4.8 或更高版本。只需下载一个 EXE，双击安装后即可离线使用。已包含模型和推理引擎，无需单独安装 Ollama 或 Office。

本版未进行代码签名。安装包 SHA-256 为 `de34d73ecbdfbcf509c7d111e3849c9a11237aaa44aa926653d1f49b76f31420`。

## 从源码运行

1. 使用 Windows 10 1903 或更新版本的 x64 系统，安装 Visual Studio 2022 的 .NET 桌面开发工作负载和 .NET Framework 4.8 开发包。
2. 从[魔搭社区](https://modelscope.cn/models/unsloth/Qwen3.5-4B-GGUF)或 [Hugging Face](https://huggingface.co/unsloth/Qwen3.5-4B-GGUF/blob/main/Qwen3.5-4B-Q4_K_M.gguf) 下载量化模型，放到仓库根目录下的 `Models/Qwen3.5-4B-Q4_K_M.gguf`。权重和安装包不存入 Git。
3. 打开 `Your-Maid.sln`，还原 NuGet 包并运行。仓库已包含 [Windows x64 推理引擎](Runtime/llama/VERSION.txt)，支持 Vulkan 加速和 CPU 回退。

模型 SHA-256 为 `00fe7986ff5f6b463e62455821146049db6f9313603938a70800d1fb69ef11a4`。

## 构建离线安装包

安装 Visual Studio C++ x64 构建工具、VC143 CRT 和 Inno Setup 7。在仓库根目录运行以下 PowerShell 命令，将编译器路径替换为实际路径。

```powershell
.\Installer\Build.ps1 -Compiler "C:\Program Files\Inno Setup 7\ISCC.exe"
```

脚本校验模型并将安装包及 SHA-256 写入 `dist`。安装包包含权重、推理引擎和文档解析依赖，使用者无需单独安装 Ollama 或 Office。第三方组件见[许可说明](Installer/Notices.txt)。
