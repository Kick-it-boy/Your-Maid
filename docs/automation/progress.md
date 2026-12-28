# Office Automation 进度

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
