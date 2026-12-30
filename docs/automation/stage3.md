# 第三阶段实操手册 · 从两张表到可复测的周报数据

第三阶段工作流和 JavaScript 已实现。你负责本地环境、建表、授权和真实联调。只用合成数据，不要发送账号、表格链接、凭据或工作流完整导出。此阶段只读，暂不写 Reports/Batches，不调用模型、Webhook 或定时任务。

## 快速导入 · 无需手工搭节点

1. 准备好本地 n8n 实例和第 1 节两张工作表。在空白工作流的画布菜单选择 [Import from File](https://docs.n8n.io/workflows/export-import/)，选择 [Your-Maid-Weekly-03.json](../../Workflows/weekly/Your-Maid-Weekly-03.json)。仅需这一个文件，两个 Code 节点都已内嵌代码。
2. 按第 2 节授权。打开 Read Clients、Read Performance，各自选择同一 Google Sheets OAuth2 凭据和同一份测试工作簿。检查两个 Sheet 分别为 By Name → Clients、Performance。文件中未保存文档 ID 和凭据，配置前提示缺少连接属正常。
3. 保留 Report Week 的固定周，点击 Execute Workflow。在 Build Reports 输出的第一条 item 中检查 stats、reports 和 issues。原始样例的预期统计如下。

```json
{"clients":6,"performance":10,"reports":5,"calculated":4,"data_error":1,"issues":0}
```

4. D 的 errors 为 ["MISSING_CURRENT"]，B 和 C 含 LEADS_DOWN，C 还含 ZERO_LEADS，E 含 NO_BASELINE。F 停用。测试时去掉节点固定数据，临时修改客户名再恢复，确认结果实际来自工作表。保存工作流，不需要发布。
5. 客户主表为空、ID 冲突或启用标记非法会终止执行。业绩表为空时活跃客户均缺本周。单个客户某周重复或字段错误只隔离该客户，未知 ID 进入 issues。若所有客户都缺本周，优先核对周次和日期格式。
6. 从源码生成的新 JSON 不会保留你在 n8n 里绑定的凭据。重建后先在空白工作流试导入，勿覆盖正在使用的实例。旧版 PDF 里的手工连线和空函数练习仅供学习，当前操作以本页为准。

## 当前路线 · Windows 本机 npm

已选自托管 npm。建议按本节启动 → 第 1 节检查两张表 → 第 2 节自托管授权 → 第 3 节读表 → 第 4 节离线函数 → 第 5 节联调的顺序练习。已经做过的步骤直接对照验收点。

### A　确认独立开发环境

本机已用 NVM for Windows 管理 Node.js 24.24.0，无需再安装 MSI。重开 PowerShell 检查以下命令。若 Node 版本不对，先用 nvm list 确认已安装的版本，再用 nvm use 24.24.0 切换。

```powershell
where.exe node
node -v
npm.cmd -v
npx.cmd -v
```

验收时确认命令都能运行，node 来自独立安装。使用 .cmd 可避免 PowerShell 选中同名 .ps1 脚本，无需调整执行策略。

### B　只在第一次安装

建议使用独立的新练习目录，避免把 Node 依赖加到 WPF 仓库。若该目录已存在并包含其他项目，请另选空目录。以下命令只在自己的机器上执行。

```powershell
New-Item -ItemType Directory -Path "$HOME\n8n-weekly-lab"
Set-Location "$HOME\n8n-weekly-lab"
npm.cmd init -y
npm.cmd install --save-exact n8n@2.50.20
npm.cmd ls n8n --depth=0
```

最后一行应列出安装版本。保存 package.json 和 package-lock.json，练习期间不必重复安装。不要把凭据放到这两个文件里。

### C　每次启动

```powershell
Set-Location "$HOME\n8n-weekly-lab"
$env:N8N_LISTEN_ADDRESS = "127.0.0.1"
$env:GENERIC_TIMEZONE = "America/Toronto"
$env:N8N_DIAGNOSTICS_ENABLED = "false"
& .\node_modules\.bin\n8n.cmd start
```

访问 [本机编辑器](http://localhost:5678)，首次创建本机所有者账号。按上文导入模板并保存。按 Ctrl+C 停止后重复 C，确认工作流仍在。终端变量只在当前会话有效。若端口冲突，先查明已有进程，避免误停其他应用。不要公开端口。参考 [监听参数](https://docs.n8n.io/hosting/configuration/environment-variables/deployment/) 和 [时区](https://docs.n8n.io/hosting/configuration/environment-variables/timezone-localization/)。

保持运行终端打开，另开终端在 Your-Maid 仓库执行第 4 节测试。本机编辑器账号、Google 授权和未来桌面同步认证各自独立。第 2 节接着使用已保存的工作流，不要重复创建。第 2 节的 Cloud 和 Docker 仅供比较。

## 1　先准备 Google Sheets

1. 打开 [Google Sheets](https://sheets.google.com/)，新建独立的空白工作簿，命名为 Your-Maid Weekly Lab。不要与真实业务表混用。文件设置的时区选 Toronto 对应的东部时间，练习日期本身仍用文本。
2. 在同一个工作簿中，依次用 File → Import → Upload 上传 [Clients.csv](../../Tests/Automation/Fixtures/Clients.csv) 和 [Performance.csv](../../Tests/Automation/Fixtures/Performance.csv)。位置选 Insert new sheet(s)，分隔符选逗号。若出现自动转换数字、日期和公式的选项，先关闭。把两个底部标签准确命名为 Clients 和 Performance。不要在表头前加标题行或合并单元格。
3. 在 Clients 选 A 列，在 Performance 选 A:B 列，分别用 Format → Number → Plain text。若导入已改变日期内容，设置格式后从原 CSV 重新填入原文。改显示格式无法恢复已经丢失的前导零。
4. 保持原 CSV 的数字字符串也可以。函数练习同时测试字符串及真正的数值、布尔值。若希望手动录入为数值，在 Performance 的 C:F 设为数字后重新输入对应值。不要加货币符号、千位分隔或百分号。D 列 leads 与 E 列 closes 都是整数。Clients 的 active 只能是 TRUE、FALSE 或对应的布尔值。
5. 在空白区域临时检查 =ISTEXT(Performance!B2) 应为 TRUE，=ISNUMBER(Performance!C2) 和 =ISLOGICAL(Clients!D2) 用来记录实际类型。先前关闭自动转换时后两项可能为 FALSE。临时在已设纯文本的空白格输入 007，确认仍是 007。检查后删除临时数据和公式，避免多读行。

|标签|列顺序|验收|
|---|---|---|
|Clients|client_id, client_name, manager, active|含表头 7 行，A–F 唯一，F 停用|
|Performance|client_id, week_start, spend_cents, leads, closes, revenue_cents|含表头 11 行，两周各 5 条。D 只有前周，E 只有本周|

问题：为何金额 110000 要按分传输？如果 ID 007 变成数字 7，之后把列改回文本还能区分两个客户吗？

## 2　选择环境，亲手授权

|方案|本机额外负担|学习成本与维护|
|---|---|---|
|[n8n Cloud](https://docs.n8n.io/manage-cloud/cloud-free-trial/)|浏览器，后台由服务托管|入门最容易。Google Sheets 支持托管授权。试用 14 天，长期使用需选付费计划。建议先做好表再开始试用|
|[本机 npm](https://docs.n8n.io/hosting/installation/npm/)|直接运行 Node.js 与本地存储|中等。自己安装受支持的 Node.js 和 npm，运行 npx n8n。首次会下载程序。手动管理版本、进程和 Google OAuth|
|[Docker Desktop + Compose](https://docs.n8n.io/deploy/host-n8n/install-options/install-using-docker-compose/)|容器、镜像、数据卷和 Windows 上的 Linux 后端|初次最复杂。适合学习可重复部署。按官方本地流程启动，确认数据卷持久化，停止并重启后确认工作流仍在|

两种本机部署都需本机在线且 n8n 正在运行才能按时执行。自托管访问 Google Sheets 仍需网络。先只在本地访问，不需要开放公网端口。Google Cloud 项目和 n8n Cloud 是两个不同的服务。

1. 在导入的模板中打开 Read Clients。选择 Sheet Within Document → Get Row(s)。在凭据栏创建 Google Sheets OAuth2 凭据。
2. **Cloud**：选择 Sign in with Google。使用只含练习数据的账号，查看授权范围，确认后连接。不要为了这个流程开启写入节点。
3. **自托管**：在 [Google Cloud Console](https://console.cloud.google.com/) 建单独测试项目。启用 Google Sheets API 和 Google Drive API。设置 Google Auth Platform 的应用信息、受众，外部测试模式下加入自己的测试账号。在 Clients 中创建 Web application 类型的 OAuth 客户端。把 n8n 凭据面板显示的 OAuth Redirect URL 原样粘贴到 Authorized redirect URIs。协议、端口、路径必须一致。将客户端 ID 和密钥只填入你自己的 n8n 凭据面板，登录测试账号授权。无需把任何密钥写进 JS。
4. **验收**：能在节点选择测试文档并成功读取一张表。能登录但读不到文档时，检查授权账号和表格可见范围。遇到 redirect_uri_mismatch 先比对回调地址。见 [n8n Google 授权指南](https://docs.n8n.io/integrations/builtin/credentials/google/oauth-single-service/)。

## 3　读表与等待，先不计算

```mermaid
flowchart LR
  T[Manual Trigger] --> W[Report Week]
  W --> A[Read Clients]
  W --> B[Read Performance]
  A --> M[Wait For Both · Append]
  B --> M
  M --> C[Build Reports · Code]
```

两个读取节点从同一个 Report Week 节点分出。不要把第二个读取节点接在第一张表的每一条输出后面。两个分支不保证物理并行，真正要保证的是计算开始前两边都已完成。

|节点名称|你的配置|本次样例的预期输出|
|---|---|---|
|Manual Trigger|手动执行整个工作流|一个起始 item|
|Report Week|固定周或多伦多上个完整周|一条 week_start 记录|
|Read Clients|Google Sheets，Get Row(s)，选 Clients，无筛选|6 items|
|Read Performance|同一凭据和文档，选 Performance，无筛选|10 items|
|Wait For Both|Append，两个输入分别接两张表|16 items，仍然是两种不同结构的行|
|Build Reports|JavaScript，Run Once for All Items|一条含汇总和结果的 item|

读取节点使用第一行表头和第二行起的数据。Options 中如有 Output Formatting，选 Values (unformatted)。这能保留已有数字类型，无法自动修复文本或日期。调试时先取消旧的 Pin data 再重新执行整个工作流。

在 n8n 的 JSON 视图中查看单条行数据，可能额外出现 row_number。示意如下，两个对象来自不同节点。

```json
{"client_id":"A","client_name":"Demo A","manager":"Team 1","active":"TRUE"}
```

```json
{"client_id":"A","week_start":"2026-12-21","spend_cents":"110000","leads":"55","closes":"12","revenue_cents":"1200000"}
```

下面仅用于独立排障。如有需要，请在 Merge 后另接一个临时 Code 节点，不要替换 Build Reports。节点名须逐字一致。

```js
const clients = $('Read Clients').all().map(item => item.json);
const performance = $('Read Performance').all().map(item => item.json);
return [{json: {
  clientRows: clients.length,
  performanceRows: performance.length,
  mergedRows: $input.all().length,
  idType: typeof clients[0]?.client_id,
  activeType: typeof clients[0]?.active,
  weekType: typeof performance[0]?.week_start,
  spendType: typeof performance[0]?.spend_cents
}}];
```

验收数字为 6、10、16。idType 和 weekType 应为 string。若发现日期序列号或本地化日期文本，先修源表。此时输出 16 条并不表示 16 位客户。若将来测试整张空表，零条输出可能导致后续节点不执行，先检查各读取节点的执行记录。

参考 [读表设置](https://docs.n8n.io/integrations/builtin/app-nodes/n8n-nodes-base.googlesheets/sheet-operations/)、[Merge](https://docs.n8n.io/integrations/builtin/core-nodes/n8n-nodes-base.merge/)、[Code](https://docs.n8n.io/integrations/builtin/core-nodes/n8n-nodes-base.code/) 和 [读取其他节点输出](https://docs.n8n.io/code/builtin/output-other-nodes/)。

## 4　离线验证纯函数与工作流

业务逻辑维护在 [buildReports.js](../../Tests/Automation/buildReports.js)，保留导出语句。离线测试只要 Node.js 20 或更新版本，无第三方包。若终端找不到 node，请先在自己的终端确认 node -v，必要时自行安装 [Node.js 24 LTS](https://nodejs.org/)。本机运行 n8n 前另外核对其 npm 安装页的版本范围。使用 Cloud 也可以本地练习 JS。

在仓库根目录运行。只有修改函数或生成器后才需要重建 JSON。

```powershell
node --test --test-name-pattern="^01 " Tests/Automation/buildReports.test.js
node --test --test-name-pattern="^02 A " Tests/Automation/buildReports.test.js
node Workflows/weekly/build-workflow.js
node --test Tests/Automation/buildReports.test.js Tests/Automation/workflow.test.js
```

约定输入是两个普通对象数组和周一日期字符串，例如 2026-12-21。函数同步返回普通对象，不依赖文件、网络、当前日期或 n8n 全局变量，不修改原数组。

以下是单客户 A 的期望输出片段。完整样例还需要 B–E。calculated 仅用于本次练习，不能导入第二阶段客户端。没有草稿、版本或审批动作。

```json
{
  "week_start": "2026-12-21",
  "reports": [{
    "client_id":"A", "client_name":"Demo A", "manager":"Team 1",
    "status":"calculated",
    "current":{"spend_cents":110000,"leads":55,"closes":12,"revenue_cents":1200000},
    "previous":{"spend_cents":80000,"leads":40,"closes":8,"revenue_cents":800000},
    "metrics":{"cpl_cents":2000,"close_rate_pct":21.82,"roas":10.91,"leads_change_pct":37.5},
    "flags":[], "errors":[]
  }],
  "issues":[]
}
```

以下是原有业务测试各组的学习重点。

- **01**：返回对象、按文本 ID 区分、跳过停用客户。注意字符串 FALSE 在 JS 条件表达式中会被当作真值。
- **02**：先实现 A，再用 B–E 验证阈值、零分母和缺行。对照[契约](contract.md)和 [预期值](../../Tests/Automation/Fixtures/expected.json)。current 和 previous 为四个原始数值或整行 null。D 的 status 为 data_error，errors 为 ["MISSING_CURRENT"]，四个指标均为 null，flags 为空。
- **03–04**：用乱序和真正的数字、布尔值检查数据类型。保留 007 与 7 的区别。另用跨年周验证日期参数，排除两周之外的记录。不要依赖行号或固定周。
- **05–06**：先识别空字符串、空白、缺键和 null，再检查数值合法性。见 [cases.json](../../Tests/Automation/Fixtures/cases.json)。客户错误隔离为 data_error，禁止覆盖重复行。未知 ID 不生成报告，放入 issues，例如 [{"client_id":"X","week_start":"2026-12-21","code":"UNKNOWN_CLIENT"}]。
- **07–08**：展示值为 −30.00% 时，原始值仍可能大于 −30%。有上周记录但线索为零时，环比为 null，缺失基准标记只用于缺行。返回数字或 null，不能用百分号文本或 N/A 代替。

## 5　接回 n8n，记录故障练习

模板已完成两路输入适配。Build Reports 中的统计信息仅用于诊断，尚不构成带有草稿的桌面批次。

每次只改变一项，执行后恢复。只需保存脱敏输出。

|练习|预期|你的实测|
|---|---|---|
|原始样例|5 份，4 calculated，D 为 data_error，issues 为空|待填|
|打乱两表顺序，整行排序且保留表头|按 ID 比较结果不变|待填|
|复制 A 本周整行|A 为 DUPLICATE_WEEK，D 保持原错，其余不变|待填|
|增加 X 的本周行|issues 增加 UNKNOWN_CLIENT，客户数仍为 5|待填|
|清空 A 本周花费|EMPTY_CELL，不能被转换为零|待填|

固定周通过后，把 Report Week 里的 fixedWeek 改为空字符串，自动选取 America/Toronto 上个完整周及其对比周。以当地日历周计算，周一和周日各测一次，加入跨年和夏令时场景。可用固定的当地 2026-12-28 09:00 作基准，预期本期 2026-12-21、前期 2026-12-14。真实今天未必能匹配演示表。动态日期留在纯函数外。

提交复核时请发计数、类型和第一条失败的 expected / actual。不要发送完整表格地址、账号、认证截图或令牌。
