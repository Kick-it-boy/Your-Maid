# Your-Maid 文件级更新协议 v1

## 公钥轮换与过渡版本

协议版本和密钥代次分别管理。签名封装、稳定版前缀和技能库索引格式保持 v1。每份索引只有一个签名。过渡版会依次尝试同一用途的两把内置 RSA-3072 公钥，任一验证成功后再检查内容。更新文件摘要、过期时间、禁止降级及安装前复验逻辑保持不变。

| 验证端 | 嵌入的公钥 |
| --- | --- |
| 主程序检查更新、独立更新器安装 | Updates/UpdatePublic.xml 和 Updates/UpdatePublic.v2.xml |
| 主程序读取官方技能库 | Skills/LibraryPublic.xml 和 Skills/LibraryPublic.v2.xml |

信任列表集中在 Updates/TrustedSigners.cs。更新器不包含技能公钥。不得从网络响应、配置或安装目录动态加载公钥。密钥文件只包含 Modulus 和 Exponent。不要把私钥、加密备份、恢复码或 DPAPI 文件放入仓库。

1. 0.3.4、0.3.5 的更新器只认第一代。updates/v1/latest.signed 持续用旧密钥续签 0.3.6，旧客户端可直接升级。保留 skills/v1/ 及旧版文件。
2. 0.3.6 起使用 updates/v2/ 和 skills/v2/。两个更新通道共用 updates/v1/objects/ 下的内容寻址文件，不要清理仍被任一清单引用的对象。旧入口不跟随后续新版。
3. 两类密钥可独立轮换。确认旧入口迁移安排后，在新的受信任构建中从对应列表移除待退役密钥及其资源，并更新测试预期。仅停止旧密钥签名不会使已发客户端撤销信任。

Release 构建后用 Windows PowerShell 5.1 运行 Tests/Test-KeyRotation.ps1 检查实际程序和内嵌更新器。加 -Public 可复核正式索引。Tests/Test-CrossVersion.ps1 在独立构建中替换为四把临时密钥，测试错误用途、未知签名、内容篡改及测试通道隔离，并模拟旧签名触发升级、回滚后换新签名重试。测试中的版本号是夹具标识，已发布的旧二进制不具备双公钥能力。

外部分发数据统一交给 SignedRelease.Preview，由应用内置公钥验签。UpdateManager.Preview 仅用于已验签的载荷与本地测试。预览本身不访问网络，联网与下载由 UpdateService 执行。

## 第三阶段检查和提醒

设置的基本选项中可关闭自动检查，保存后生效。默认启动 45 秒后判断是否需要检查，此后每 15 分钟判断一次，距上次检查或选择明天提醒满 24 小时才会联网。时间记录在本地 Your-Maid/update-check.txt 的修改时间中。手动检查不受间隔限制。网络错误、无新版本或验证失败时，自动检查不弹窗，手动检查显示结果。

客户端先请求 latest.signed，验签且版本较新后才按需获取目标清单。没有有效基线或需要更高协议版本时提供对应 GitHub 发布页入口。预计下载大小按清单差异去重计算，未扣除本地缓存。用户点击立即更新后才下载文件，按长度与 SHA-256 校验，在本地应用数据 Your-Maid/Updates/清单摘要 目录暂存。暂停或网络中断时保留未完成文件，已验证的文件可复用。缓存中的文件不得直接作为安装授权。

Windows PowerShell 使用 -STA 运行 Tests/Test-UpdateWindow.ps1，可离线测试模拟 HTTP、下载校验、取消、复用、提醒间隔及五语言窗口布局。运行 Tests/Run-Probes.ps1 测试设置保存与取消。

## 第四阶段安装与回滚

构建时将独立 Windows 程序 Your-Maid.Updater.exe 和验签公钥一起嵌入主程序。更新器随主程序升级，无须在版本清单中单列。每次发布都需要修改 BuildVersion.Number 并生成对应版本的主程序。安装目录必须允许当前用户写入。0.3.3 用户须先通过完整安装包升级到含更新器的版本。

1. 下载完毕后检查生成、导入、临时会话、草稿及附件状态。更新器确认父进程身份并发出就绪信号后，应用按正常退出流程关闭。90 秒内未退出则取消更新。
2. 更新器重新验证签名、过期时间、版本、清单摘要及变化文件，拒绝重解析点和覆盖未登记的文件。变更前在安装目录内准备新文件。安装期间需要同时容纳暂存文件、新文件和旧版本。用户数据目录不参与替换。
3. 依次替换、新增、移走废弃文件，最后更新安装基线。新版桌宠需要在 60 秒内完成首次渲染并继续运行至少 1 秒。确认后清理备份和此次更新缓存。
4. 替换或启动失败时按逆序恢复，重启旧版。回滚失败时保留安装目录内的 .maid-rollback-* 目录。请保留备份并用完整安装包修复。恢复记录格式见下节。

在 Release 编译后运行 `powershell.exe -NoProfile -File .\Tests\Test-Updater.ps1`。测试使用一次性密钥、临时目录和模拟应用，覆盖成功替换、启动失败、文件锁定、签名异常和对象篡改。Tests/Run-Probes.ps1 另行验证实际桌宠首次渲染信号。

## 第五阶段中断恢复与断点续传

更新器在修改安装文件之前，将准备好的文件和恢复记录刷入磁盘，然后将标记文件移到安装目录下的 .maid-pending。标记包含备份目录名称和 backup.tsv 的 SHA-256。记录每行依次包含原摘要、目标摘要和相对路径，缺失文件以短横线表示，行号从 0 开始，对应同编号的 .old 与 .new 文件。新版本窗口启动确认后移走标记，再清理备份。

程序下次正常启动时检查标记。只有更新器正在等待的新进程可进入启动确认流程。发现未完成的更新后，独立进程校验记录与备份，按逆序恢复，跳过已还原的文件。若用户在中断期间另行修改文件、记录受损或备份缺失，则保留现场并提示修复。若磁盘损坏导致程序本身已无法启动，需使用完整安装包修复。安装包应与目标版本匹配。

下载时在相应清单目录下以内容摘要命名 .part 文件。用户暂停后可从设置重新检查并点击立即更新。续传从实际文件长度开始，校验 HTTP 206 的起点、终点与总长度；HTTP 200 时清空旧片段后重新写入；无效范围、超长数据或完整文件摘要不匹配时舍弃片段。不同清单之间不共享片段。安装成功后清理本次缓存。

Tests/Test-UpdateWindow.ps1 覆盖中断和 HTTP 响应分支。Tests/Test-Updater.ps1 在首次替换、最后替换及恢复途中强制退出测试更新器。Tests/Test-CrossVersion.ps1 在 obj 下复制项目，使用一次性密钥、本地 HTTP 模拟处理器和隐藏窗口的测试驱动构建两个 WPF 版本。测试复制本地模型并通过实际更新按钮执行升级，检查回退、重启和模型完整性。需要 Visual Studio 构建工具、项目依赖和本地模型。运行成功自动清理，失败保留隔离目录供排查。测试不会发布版本。

## 正式发布操作

在项目根目录用 Windows PowerShell 5.1 执行。默认发布端使用 Your-Maid.Updates.v2 和 Your-Maid.SkillCatalog.v2，保留旧版签名容器。原发布电脑通过 PowerShell 7.4+ 的 Updates/Enable-V2Signers.ps1 从本机已有的加密备份配置 Windows 用户容器。脚本不会初始化 v1，也不能替代新电脑上的恢复操作。此签名不涉及 Windows 安装程序签名。

1. 更新 Updates/notes.json 五种语言的发布说明，运行 `./Installer/Build.ps1`。obj/update-sources.json 是本地源文件映射，含绝对路径，不得上传。
2. 运行 `./Updates/Publish.ps1` 重新校验实际文件，生成 dist/updates/v2/manifest.json 和 latest.signed，默认仅本地签名。执行 `./Tests/Test-Updates.ps1` 需要对应版本的 bin/Release 构建。
3. `./Updates/Publish.ps1 -Probe -Publish` 用独立 updates-probes/随机标识 目录测试两轮小型文本文件。省略 -Publish 可离线验证。测试数据保留在对应目录。
4. 仅正式发布时运行 `./Updates/Publish.ps1 -Publish`。通过 maid:your-maid-ai 枚举已存在的对象键，跳过同摘要对象，上传缺失对象并从公网流式回读校验，然后上传不可变版本清单并校验，最后切换 latest.signed 并回读验签。首次发布需要上传全部唯一文件。已存在的对象按键复用，未逐一重新下载，客户端安装前仍须校验文件长度与摘要。发布操作应串行执行。

5. 旧通道已冻结在 0.3.6。Publish.ps1 禁止通过 -LegacyBridge 覆盖公网索引。原机使用 Renew-Index.ps1 -PinBridge -Apply 以旧密钥为指定的 0.3.6 清单签发五年兼容索引，不能用于 v2。已签发的索引到期时间为 2031-12-23 02:44:01 UTC。请勿删除 R2 旧通道及共享对象。长期有效的索引有更长的重放窗口，限此过渡版使用。

Tests/VerifyPublicChannels.ps1 检查两代公网签名。Tests/Test-ReleaseBridge.ps1 -From 0.3.5 -Public 使用 obj/ReleaseBase035 下保留的正式包，检查签名有效期边界和实际增量下载，另支持 0.3.4 和 obj/ReleaseBase034。

v2 索引默认有效 30 天，可用 -Days 指定 1 到 90 天。到期只影响更新检查与安装授权，已安装的程序仍可运行。发布端回读失败时检查远端状态，脚本不会自动撤销已写入的对象。

### 发布电脑迁移

在原机使用 PowerShell 7.4+ 运行 RecoveryTool/Build-Kit.ps1 生成独立的 Windows x64 离线工具包。Tests/Test-RecoveryKit.ps1 在原机用真实备份和临时密钥容器演练，不能替代另一台电脑的验证。详见[迁移说明](../RecoveryTool/README.md)。新机只接管 v2 自动续签。v1 私钥不可从此备份恢复，五年后未升级的用户需手动安装，或在到期前使用保留的旧密钥再次签发。

### 发布电脑自动续签

在原发布账户下，分别执行 Updates/Install-Renewal.ps1（兼容通道）和 Updates/Install-Renewal.ps1 -V2（新通道）。首次注册需要对应的 dist/updates/v1 或 dist/updates/v2 下的 latest.signed、密钥容器和 rclone 的 maid 连接。任务 Your-Maid-Renew-Stable-Index 及 Your-Maid-Renew-Stable-Index-v2 分别使用本地目录 Your-Maid-Release 及其 v2 子目录，在登录及本地时间每天 12:00 运行，失败后每隔两小时重试，最多三次。任务以普通用户身份运行，不保存登录密码。电脑离线或用户未登录时无法续签，恢复后可补签。

任务使用 %LOCALAPPDATA%\Your-Maid-Release 下的独立脚本副本、公开密钥和批准的签名索引 approved.signed，日志为 renew.log。脚本有修改时重新执行安装脚本。正式发布脚本仅在 R2 回读验证成功后更新本机批准记录。发布及续签应使用相同电脑和账户。

剩余 10 天以内时才续签到当时起 30 天。除时间字段外，线上索引必须与本机批准记录一致。脚本先验签并核对清单 SHA-256，再通过 If-Match 条件写入 latest.signed，最后回读验签。发布中途碰到冲突或版本不符会停止。续签不更新安装包、版本清单、Git 标签或仓库中的构建产物。

Windows PowerShell 5.1 运行 Renew-Index.ps1 默认仅检查兼容通道，指定 -V2 操作新通道。-Probe 在独立的 updates-probes 前缀验证写入并清理测试对象。-Apply 在达到阈值时写正式索引。停用可执行 Disable-ScheduledTask -TaskName Your-Maid-Renew-Stable-Index。

发布后用 Windows PowerShell 执行 `./Tests/VerifyPublicUpdates.ps1`。它使用 obj/Package 中的正式应用调用公网检查，要求签名有效且状态为 Current，并验证公网清单与本地打包清单一致，再将主程序分两段下载并核对 SHA-256。此测试只读取公网内容，不发布也不安装。

二进制索引前 384 字节为 RSA-3072 PKCS#1 v1.5 SHA-256 签名，签名覆盖其余全部字节。被签名内容依次为 ASCII 文本 Your-Maid/stable/v1、单个 LF、UTF-8 索引 JSON。测试前缀为 Your-Maid/test/v1，正式入口拒绝测试签名。索引签署清单摘要，清单绑定各文件摘要。

## 版本与安装基线

在 VersionInfo.cs 修改 BuildVersion.Number。版本使用三个十进制整数，每段 0 至 65534，除 0 外不带前导零，逐段比较。程序集和 Windows 文件版本追加 .0。安装程序从应用产品版本读取版本号。

从仓库根目录运行 Installer/Build.ps1。打包时 New-Manifest.ps1 复用模型摘要，按安装目标路径建立 obj/Package/update-manifest.json，并调用客户端解析器校验。安装后基线位于应用根目录。基线不包含自身、卸载器、用户设置、聊天数据或用户安装的技能。调整 Inno 的文件映射时同步调整生成脚本。

## R2 对象约定

全部 JSON 使用 UTF-8 无 BOM。下表路径相对于公共存储桶根目录。

| 路径 | 内容 |
| --- | --- |
| `updates/v1/latest.signed` 与 `updates/v2/latest.signed` | 签名封装，内部 JSON 最多 64 KiB |
| `updates/{v1,v2}/releases/<version>/manifest.json` | 对应版本的完整基线原始字节，最多 1 MiB |
| `updates/v1/objects/<sha256>` | 按内容寻址的原始文件，无压缩 |

两个 JSON 根对象均要求 schema 数字 1、product 字符串 Your-Maid、channel 字符串 stable、platform 字符串 win-x64 和 version 字符串。拒绝多余、重复或缺失字段。摘要一律为 64 位小写十六进制 SHA-256。

索引另含以下必填字段。

- minimumUpdaterVersion 为更新器最低版本，独立于应用版本。
- expiresUtc 为 UTC 时间，格式为 `yyyy-MM-ddTHH:mm:ssZ`，到期即拒绝。
- manifestSha256 对清单原始字节计算，不能重排或重新序列化后校验。
- notes 为含 zh、en、ja、es、fr 的对象，各语言为 1 至 2000 个 UTF-16 代码单元的非空白文本。

清单另含 files 数组，最多 2048 项。每项要求 path、component、size、sha256。path 为正斜杠相对路径，按 Windows 大小写不敏感规则去重。component 必须与 UpdateFormat.Component 判定的 app、runtime、model、skill、license 或 updater 一致。size 是原始字节数，范围为 1 字节到 32 GiB。必须包含主程序、llama-server 和至少一个模型。

## 预览与验证

按路径比较基线和目标清单。Changed 包含新增及变化项，DownloadBytes 对这些项按摘要去重。Obsolete 只列出旧清单独有项。预览不会检查本机文件是否损坏，后续执行前仍需校验实际文件、限制写入路径并准备回滚。若新版本需要更高版本的更新器、缺少更新器、缺少基线或基线版本不匹配，提示使用完整安装包。0.3.3 没有此框架，无法主动获取首次升级。

Release 编译后运行 `powershell.exe -NoProfile -File .\Tests\Test-Updates.ps1`。测试中的 New-TestManifest 和 $index 是可执行的格式示例，摘要和版本在测试时生成。
