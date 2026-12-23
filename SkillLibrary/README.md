# 官方技能库

首批两项技能改编自 Anthropic 的 [internal-comms](https://github.com/anthropics/skills/tree/main/skills/internal-comms)，遵循 [Apache 2.0](../Installer/Apache-2.0.txt)。team-update 取材于 3p-updates，team-faq 取材于 faq-answers。两项均重写为仅处理用户输入与已提供资料的文本指令，删除外部工具和自动搜集步骤，加入五语言元数据。

## 发布

1. 人工审核上游许可、正文、外部依赖、五语言字段和 ID。只把确认的目录名加入 Publish-Skills.ps1 的列表。禁止脚本、工具、外部请求或要求披露隐私的指令。使用新 ID 避免覆盖用户技能。
2. 在原签名 Windows 账户下运行 `powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\Publish-Skills.ps1`。签名私钥在当前用户 Windows 密钥容器 Your-Maid.SkillCatalog.v2，项目仅包含公钥。脚本不生成密钥。保留旧签名容器和 skills/v1/ 文件，供 0.3.5 及更早客户端使用。
3. 编译 Release 并运行 Test-ChatHistory.ps1。使用测试目录检查签名、下载、安装和异常。新增技能时同步更新测试期望。
4. 使用仅授权 your-maid-ai 桶的 rclone 连接 maid。运行 `powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\Publish-Skills.ps1 -Publish`，先上传按 SHA-256 命名的正文和许可证，逐个公开下载比对后再发布签名目录。密钥不进入应用和仓库。

0.3.6 起客户端按需请求 skills/v2/index.txt，校验签名后显示预览。点击安装才请求正文并校验哈希。已存在的同名技能不会被覆盖或自动升级。
