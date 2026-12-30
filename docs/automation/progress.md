# Office Automation 进度

## v0.4.2 本地开发 · 环境管理

聊天 → 办公自动化 → 本地环境。若已展开只读同步，先收起它。打开管理页只检测本机，不自动安装或启动服务。第一次使用仍需按教程安装 Node.js 和 n8n。已运行的本机 n8n 可直接复用。

- 运行环境检测、启动和界面见 AutomationEnvironment.cs、EnvironmentSidebar.cs、ChatWindow.xaml、ChatWindow.xaml.cs、ReportStrings.cs。使用用户主目录下的 n8n-weekly-lab，启动进程仅绑定 127.0.0.1:5678，直达 /home/workflows，保留 n8n 自身登录与首次账号设置。退出小女仆不停止 n8n。
- InferenceEngine.cs 复用一个推理进程。开启 API 时替换临时聊天服务，监听 127.0.0.1:18084，别名 your-maid-weekly，保持加载。聊天和工作流请求共享单槽，可能排队。手动关闭、内存压力、进程异常或退出应用会停止该服务。下一次聊天仍可启动普通临时服务。
- 使用 Windows 当前用户 DPAPI 保存随机密钥，文件为聊天数据库旁的 .model-api.dat 后缀文件。仅在用户点击时复制完整 Bearer 值。粘贴到工作流 04 的 Draft Provider → Header Auth，名称 Authorization。不要粘贴到 05 查询密钥设置。清理剪贴板和历史记录。若需轮换，退出应用，移除该密钥文件，重新启动 API 并更新 n8n 对应凭据。脚本和侧栏二选一。
- 更新 VersionInfo.cs、Your-Maid.csproj、五语教程源文件与 PDF。未制作安装包或更新发布通道。

复验入口为 Tests/Test-WeeklyAcceptance.ps1。可选真实测试需使用 Windows PowerShell 运行 Tests/Test-LocalEditor.ps1（独立测试目录和端口）以及 Tests/Run-Probes.ps1 -EnvironmentOnly（真实模型、临时密钥、18084 需空闲）。不使用 Google 账号。

人工验收时从本地 Release 打开侧栏，检查已运行的 n8n 不重复拉起。确认默认浏览器登录后进入工作流列表。在模型 API 开启后配置 04 的 Header Auth，执行真实工作流，再关闭 API 检查聊天。首次设置、浏览器会话及真实工作簿需另行验证。

## 免源码练习包

办公自动化侧栏新增「导出练习包」，通过 ZIP 提供 [五语教程和配套文件](manual/README.md)。修改 ChatWindow.xaml、WeeklyGuide.cs、ReportStrings.cs、Your-Maid.csproj、Workflows/weekly/start-local-model.ps1、Tests/Test-Automation.ps1、教程共享源文件、五份 PDF 和说明。Release 构建与桌面回归通过，五个导出包的 45 个文件均与原件一致，覆盖同名保护及模拟安装目录检测。Node 测试 44 项通过。未启动真实推理或连接 Google。

## 五语联调教程

办公自动化侧栏顶部提供 [PDF 教程](manual/README.md)。五份 PDF 内嵌于桌面程序集，使用当前界面语言和 Windows 默认阅读器。Release 构建及 Tests/Test-Automation.ps1 覆盖五种按钮标签、显式选择、系统语言映射、资源内容一致性及原有侧栏回归。仍需在实际电脑上确认默认 PDF 阅读器和真实服务联调。

## 阶段七 · 隔离回归通过，真实环境与人工实测待作者完成

[综合验收矩阵、导出审查、重置与排障](stage7.md) · [英文面试材料](interview.md) · [实测表](measurements.csv)

- 新增 Tests/Test-WeeklyAcceptance.ps1、Tests/Automation/weekly-lab.js、release-check.test.js、inspect-export.js，调整同目录 drafts.test.js 与 mock-weekly.js。文档新增 stage7.md、interview.md、measurements.csv，更新 progress.md。
- Windows PowerShell 运行 Tests/Test-WeeklyAcceptance.ps1 返回 0。Release 构建、44 项 Node 测试、草稿校验、临时库及 WPF、模拟 HTTP、聊天技能和 MCP 回归均通过。工作流模板保留固定演示周、回环地址和相对 Webhook 路径，展示前需检查本人导出的副本。
- 未连接真实账号、执行真实生成或记录人工耗时，未改程序版本和发布渠道。自测问题见下方。

1. 清单写入前中断，读者能看到哪一批，重跑时为什么可能不需要再调用模型？
2. 如何用原始数据区分零条线索、缺本期、缺上周，分别如何影响草稿？
3. 哪些结果由软件测试证明，哪些需要现场演示或对照计时才能写进简历？

## 阶段六 · 本机审批和 Word 导出

[侧栏操作、测试命令、手动验收、回退与自测](stage6.md)。在现有详情页内完成审核，只有选择文件位置时使用系统保存选择器。无需 n8n 在线。未改正式版本、安装包或更新渠道。

- 新增 ReviewStore.cs、ReviewSidebar.cs、WordPackage.cs、Tests/Test-ReviewCases.ps1、docs/automation/stage6.md。
- 修改 ReportStore.cs、ReportSidebar.cs、ReportStrings.cs、Mcp/OfficeFunctions.cs、Your-Maid.csproj、Tests/Test-Automation.ps1、docs/automation/progress.md。
- Release 编译通过。临时库覆盖 v1 升级、状态转换、原因必填、重开后审批与原文保留、过期版本、错误报告、重复导出、同名拒绝、失败回滚和清理。实际触发 WPF 审核按钮并解析 DOCX 文档 XML，检查客户、周次、KPI、风险、N/A、特殊字符和编辑版。原 Office 子程序 Word 渲染和 Excel 统计测试通过。
- 仍需作者测试真实新版同步、系统保存对话框取消、Microsoft Word 中的排版、断网使用与聊天工具完整授权流程。未进行团队身份验证或外部发送。

## 阶段五 · 右侧栏只读同步及离线验证完成，待作者联调

[配置、命令、验收、回退和自测](stage5.md)。桌面仅手动查询，复用阶段二校验和 SQLite 事务。默认禁用，Windows 当前用户保护设置，未修改正式版本、发布渠道或第三、四阶段工作流。

- 桌面新增 ReportSync.cs、SyncSidebar.cs。修改 Your-Maid.csproj、ChatWindow.xaml、ChatWindow.xaml.cs、ReportStore.cs、ReportSidebar.cs、ReportStrings.cs。
- Workflows/weekly 新增 build-query.js 和 Your-Maid-Weekly-05.json。Tests/Automation 新增 query.test.js、mock-weekly.js，扩展 Tests/Test-Automation.ps1。文档新增 stage5.md，更新 progress.md。
- Release 构建通过。Node 41 项通过。已安装的 n8n SDK validateWorkflow 返回 valid=true，零错误零警告。Windows PowerShell STA 在临时目录运行原有五语、布局、SQLite 回归和本机 HTTP 模拟测试。通过地址限制、DPAPI 保存重开与清除、测试不入库、重试、同步去重、取消、401/403/404/409/429、超时、超限、重定向、无效响应与错周检查。错误后保持 5 条报告、1 个批次、2 条成功导入记录。
- 未绑定真实凭据、运行真实 Webhook 或配置定时。Google Sheets 联调、认证正反例与真实触发仍由作者验收。

## 阶段四 · 工作流与离线验收完成，待作者配置凭据和联调

沿用阶段三计算，增加单客户草稿生成、校验、失败隔离、版本复用、写入回读和批次清单。[配置、测试命令、手动验收、回滚与自测](stage4.md)。未修改 WPF、正式版本或已部署环境。

- Workflows/weekly 下新增 Your-Maid-Weekly-04.json、Your-Maid-Weekly-04-Mock.json、build-drafts.js、report-versions.js、draft-prompt.txt、draft.schema.json、validate-draft.js、start-local-model.ps1。
- Tests/Automation 下新增 drafts.test.js、Fixtures/draft-valid.json 和 Fixtures/draft-rejected.json。文档新增 stage4.md 并更新 progress.md。
- 37 项 Node 测试通过，含 11 项新增测试。有效样例通过，6 个反例全部拒绝。两份 JSON 均通过本机 n8n SDK 结构校验，零错误零警告。桌面 Release 程序 ReportBatch.Load 读取正常与缺字段处理后的模拟批次，各 5 条。启动脚本通过语法检查，已核对随附引擎参数。未实际启动服务、执行线上请求或写表。

## 阶段三 · 工作流与计算已完成，等待作者实际联调

按作者更新后的分工，已完成可导入的 [n8n 工作流](../../Workflows/weekly/Your-Maid-Weekly-03.json)、[生成器](../../Workflows/weekly/build-workflow.js)、[业务函数](../../Tests/Automation/buildReports.js)、[新增测试](../../Tests/Automation/workflow.test.js) 和[导入指南](stage3.md)。原 buildReports.test.js 的 19 项测试保持不变。未改动桌面程序、账号、凭据或实际 n8n 实例，未发布。

- 参考本地 n8n 2.50.20 节点定义，Google Sheets 4.7、Merge 3.3、Code 2、Manual Trigger 1。已安装的 @n8n/workflow-sdk 对成品调用 validateWorkflow 返回 valid=true、零错误、零警告。
- Node.js 24.24.0 在仓库根目录运行 node Workflows/weekly/build-workflow.js，再运行 node --test Tests/Automation/buildReports.test.js Tests/Automation/workflow.test.js。26 项通过，含原始 CSV、空表占位、乱序、无效字段、跨年、夏令时、原始阈值、精确舍入、导出一致性和内嵌 Code 的模拟执行。
- 本地环境、导入、授权和真实执行由作者完成。原始样例应为 6 个客户、10 行业绩、5 份输出，4 份 calculated、1 份 data_error。改名再恢复，确认实时读表。未接入 AI、Reports/Batches 写入、自动定时、Webhook 或桌面同步。
- 回退时保留个人修改和已有样例，仅移除本次工作流、生成器和新增测试，恢复之前的空函数和文档。如已导入测试实例，可在保留所需副本后移除该测试工作流。无数据库迁移。
- 理解检查：为什么两个读取分支需要等待？为何未知客户进入 issues 而 D 仍有报告？为什么 calculated 不能直接进入桌面审核？
## 阶段二 · 已验收

第一阶段已验收。当前阶段在 v0.4.0 已发布提交 800b8eb 之上开发。未改版本、打包或发布。右侧栏集成离线导入、周次选择、筛选、详情、演示清除及确认。聊天窗口支持缩放。参见[架构](architecture.md)、[契约](contract.md)和[验收表](acceptance.md)。

- 新增 ReportBatch.cs、ReportStore.cs、ReportSidebar.cs、ReportStrings.cs、Tests/Test-Automation.ps1。
- 修改 ChatWindow.xaml、ChatWindow.xaml.cs、Localization.cs、PrivacyStrings.cs、Your-Maid.csproj 及 docs/automation 下四份文档。
- MSBuild 17.14 编译 Debug 和 Release。Windows PowerShell 5.1 下运行以下脚本，使用临时库。首次导入、规范化重导、重新打开、损坏文件、版本冲突与回滚、审核状态、筛选、五语宽窄布局、聊天与 MCP 回归通过。实窗验证八个方向的命中检测及调整大小。发现并修复窄窗口复用旧行宽和框架接受 JSON 尾逗号的问题。

```powershell
msbuild Your-Maid.csproj /p:Configuration=Debug /v:minimal
msbuild Your-Maid.csproj /p:Configuration=Release /v:minimal
powershell.exe -NoProfile -STA -ExecutionPolicy RemoteSigned -File .\Tests\Test-Automation.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy RemoteSigned -File .\Test-ChatHistory.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy RemoteSigned -File .\Test-Mcp.ps1
```

作者仍需实际重启进程、操作文件选择和清除确认、手动拖动窗口并截图。未接入 n8n、账户、审核操作或 DOCX 交付。回退时先保留用户的其他改动，仅撤销上述阶段二差异并重新编译。原聊天库无需迁移。独立库可保留，勿直接删除普通导入数据。

理解检查：为什么相同内容第二次导入仍留下导入日志？为何单个 data_error 不回滚整批而同版冲突会？两个批次共用一个版本时如何安全清除演示数据？

## v0.4.0 发布范围

作者确认本次以多行粘贴、截图本地 OCR 和右侧栏预览发布。周报导入、n8n 同步、审批、导出均未开放，仍按阶段开发和验收。下方为阶段一历史记录，原版本号和回退说明仅适用于当时的设计交付。

已通过 Windows 系统剪贴板、Ctrl+V 和鼠标点击验证多行文字与截图。Release 构建及聊天、MCP、签名、更新窗口测试通过。OCR 依赖 Windows 识别语言包，数字需人工复核。

## 追加调整 · 右侧栏预览

作者确认第一阶段追加界面外壳，替代后续独立窗口方案。改动 ChatWindow.xaml、ChatWindow.xaml.cs、Localization.cs 和 architecture.md、acceptance.md、progress.md。下方无运行时变更的记录仅指原始交付。未实现导入、同步或审核。

使用下方 MSBuild 命令省略 /restore 复编通过。PowerShell 7 无法直接加载框架程序，改用 Windows PowerShell 5.1 -STA 和 Test-ChatHistory.ps1 的初始化方式，临时数据库下离屏测量 960×480，五语入口、关闭提示存在，按钮开合与聊天区禁用和恢复通过。未实测键盘、遮罩、生成中交互或大字视觉效果，见验收表。回退本次调整仅撤销上述六个文件的侧栏相关改动，再重新编译。

基线 VersionInfo.cs 为 0.3.6。已通读任务书并核对 README、项目、安装脚本编译段和[架构接点](architecture.md)。无阻塞冲突。交付[契约](contract.md)、[验收表](acceptance.md)以及 Tests/Automation/Fixtures 下 Clients.csv、Performance.csv、batch.json、expected.json、cases.json、bad-truncated.json。无运行时变更。

## 验证记录

- git status --short 初始干净。使用 rg、Get-Content 核查源文件。仅提取 Installer/Build.ps1 的主项目编译命令，在仓库根目录运行。

```powershell
& 'C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe' Your-Maid.csproj /restore /p:Configuration=Release /p:OutDir=obj\Package\ /v:minimal
```

- 环境失败单列。首次沙箱拒读 NuGet.Config。获准后同命令 MSBuild 17.14.60 返回 0，输出 obj/Package/Your-Maid.exe，无已确认基线编译失败。未运行安装脚本。
- PowerShell 临时目录 Copy-Item、Import-Csv、Get-Content -Raw、ConvertFrom-Json 和逐字段断言通过。6 行客户、10 行业绩、A–E 顺序与状态、两期原值、预期指标、标记、错误与草稿有无一致，截断解析失败。只比较静态值，未执行 KPI 算法或业务校验器。
- 纸面练习待作者完成。未接触用户库、外部服务或凭据，未验证导入、UI、审批、导出、离线回归及真实联调。未改版本、打包、推送或发布。
- 回退时只移走本页所列两目录中的九个新增文件（含本页）。编译输出为本地生成物，无数据迁移。

## 作者确认

先完成验收表前七行，确认空值、风险和舍入口径。回答以下问题后自行决定是否通过。

1. 为什么乱序后依然能匹配两期数据？
2. C 和 D 的本期数据有何根本区别？
3. 上次成功的版本被本次复用时，怎样确保断电后查询仍只读到完整批次？
