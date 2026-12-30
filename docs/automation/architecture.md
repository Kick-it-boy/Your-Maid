# 客户周报架构草案

下图表示目标职责。阶段二已实现离线 JSON 导入、SQLite 持久化和右侧栏查看。联网生成、同步、人工审批和交付仍为后续设计。

## 界面调整

按作者确认，取消阶段二独立周报窗口方案。统一使用 ChatWindow 右上角的办公自动化入口，默认收起。侧栏覆盖右侧，展开时暂停底层聊天区交互，不取消推理。关闭按钮、再次点击入口、点击遮罩或 Esc 均收起。原左栏保留。

栏内提供批次导入、周次选择、列表与筛选、客户详情，通过返回列表保留筛选位置。连接设置和只读同步在阶段五接入，编辑、审核和导出在阶段六接入。文件选择和删除确认使用系统对话框。

聊天窗口使用 WPF WindowChrome 处理四边和四角缩放。默认 960×480，通常最小 740×460，工作区更小时按工作区限制。左栏在 232–360 之间调整，气泡上限为聊天视区宽度的 86%。右侧栏按内容区宽度的 48% 调整，通常限制在 480–720 之间。窄窗口或大字模式下项目操作区移到标题下方。

## 阶段二数据流

ReportSidebar 在后台任务中调用 ReportStore。每个操作单独打开连接。ReportBatch 校验受限输入并构造固定字段的报告对象，核对已有指标和标记，未实现生成工作流。ReportStore 在同一事务内写入 Batches、Members、Reports 和 Imports。失败先回滚，再单独记录安全码。读取时按周次和客户取最高版本，跨批次复用相同内容。列表是本地已导入版本视图，不能据此推断上游最新批次的成员。

首次打开侧栏创建 %LOCALAPPDATA%/Your-Maid/Data/automation.db。临时聊天和周报是两套存储，即使在临时聊天期间主动导入周报也会持久化。不会读取聊天库来填充周报。演示标记由导入按钮选择，相同批次被普通导入后永久保留为普通批次。清除演示数据保留普通批次引用的版本。

```mermaid
flowchart TD
  T[周一或手动触发] --> N[n8n 读取 Clients 和 Performance]
  N --> K[作者的 JS 按 ID 和周校验、计算、标风险]
  K -->|错误| R[Reports 版本行]
  K -->|有效且未命中缓存| A[AI 英文定性草稿]
  A --> V[校验草稿或标记失败] --> R
  K -->|复用成功版本| M[Batches 最后追加完成清单]
  R -->|所有版本就绪| M
  M --> Q[认证查询按清单取 Reports]
  Q -->|用户主动同步| I[WPF 共用批次校验]
  J[离线 JSON] --> I
  I --> S[(automation.db)]
  S --> H[本机人工审核] -->|批准当前编辑版| W[固定模板 DOCX]
```

在线 n8n 可独立运行，本机托管需主机在线。桌面只读，不触发生成。可选 Slack 仅发周期和汇总计数。无团队审批、对客发送或真实账号。模型只接收合成指标与标记，客户字段均按数据处理。模型无权决定数字、风险、审批、路径或外部动作。

## 仓库接点与限制

- Your-Maid.csproj 为显式编译项的 C# WPF .NET Framework 4.8 项目，Microsoft.Data.Sqlite.Core 8.0.22 配合 SQLitePCLRaw.bundle_winsqlite3 2.1.11。后续新增源码和窗口需登记。Skills/weekly-report.md 整理个人工作记录，保持独立。
- ChatHistory.cs 的 ChatHistory.DefaultPath 与构造函数示范建目录、禁用池、打开连接、检查 PRAGMA user_version 和拒绝未来版本。建议同目录 %LOCALAPPDATA%/Your-Maid/Data/automation.db 独立迁移，不实例化聊天库。Storage.cs 的 ChatHistory.Connect(path,writable) 是私有方法，ReadWrite 不建库。借鉴短连接模式，每个后台操作独立连接，事务完成再更新 UI。
- Privacy.cs 的 ChatWindow.SavedHistory 在临时或忙碌时返回 null，ConfirmDiscard 仅处理临时聊天。自动化禁止读取或外发聊天、项目、附件、技能、模型配置。Preferences.cs 的 Preferences.Save 写 preferences.txt，不存密钥。连接默认关闭，明确展示目的地和发送字段，凭据另用当前 Windows 用户保护。日志仅留安全码和计数。
- Preferences.Language、Localization.cs 的 L10n.Resolve/Get/Refresh 支持系统语言和 Ui.* 动态资源。新增键依次简中、英、日、西、法，含错误和确认框，检查大字模式。英文草稿与界面语言分离。
- Mcp/OfficeTools.cs 的 OfficeTools.SaveWord(owner,service,text,token) 限非空且最多 64000 个字符，选择路径、确认覆盖，取消返回 false。WriteWord 调用 word_document 并用临时文件替换或移动。Mcp/OfficeFunctions.cs 的私有 Word(text) 由 BuildOfficeServer 编入 MaidOffice.exe。后续通过现有服务传入模板文本，保留原工具授权。UI 和保存服务均复核最新批准版本，取消或失败不记成功，重复导出再次确认。
