# 阶段四 · 本机生成周报草稿

先用模拟版确认表结构和版本行为，再用本机版测试模型。两份导出均继承第三阶段的计算节点，均为手动触发。**模拟版只模拟 AI，执行时仍会写 Google Sheets。** 请用独立测试工作簿，每次只运行一个工作流，等其结束再重跑。两版建议分别使用干净的工作簿副本。

## 一、准备工作簿

1. 按[第三阶段指南](stage3.md)导入 Clients 和 Performance 两份合成 CSV。保留原列名，日期用 ISO 文本。新建以下两个工作表，各列名分别填入第一行的 A 到 D 列，下面留空。

|工作表|A|B|C|D|
|---|---|---|---|---|
|Reports|report_key|revision|batch_id|payload_json|
|Batches|batch_id|week_start|completed_at_utc|manifest_json|

2. 在本机 npm 运行的 n8n 新建工作流，选择 Import from File，导入[模拟版](../../Workflows/weekly/Your-Maid-Weekly-04-Mock.json)。保留第三阶段只读版。确认 Report Week 为 2026-12-21。
3. 在 Read Clients、Read Performance、Read Reports、Append Reports、Verify Reports、Append Batches 逐一选择同一个有读写权限的 Google 凭据和同一工作簿。保留各节点指定的工作表名。两个 Append 节点按列名自动映射，使用 RAW 写入。检查第一行拼写。不要固定节点输出。

## 二、验证重跑和恢复

每次从手动触发器完整运行，在 Completed Batch 看 stats。attempts 统计生成尝试，模拟版不访问模型。下表为模拟版预期，行数不含表头。

|操作|attempts|Reports 累计|Batches 累计|结果|
|---|---:|---:|---:|---|
|首次运行|4|5|1|A、B、C、E 为 ready，D 为 data_error 且 draft 为空|
|原样重跑|0|5|2|reused 为 5，清单引用原版本|
|仅将 A 当周 leads 从 55 改为 56|1|6|3|A 升到 revision 2，其余复用|

另用空输出表的副本做失败实验。在模拟版 Draft Provider 的 mockResponse 函数内，紧挨 return { statusCode:200 前插入下行。

~~~js
if (flags.includes('ZERO_LEADS')) delete draft.suggested_action;
~~~

运行后 C 应为 draft_error，错误码 INVALID_DRAFT，无可审核正文。原样重跑只尝试 C，Reports 仍为 5 行。移除此行再跑，C 应恢复为 ready，版本升为 2，Reports 共 6 行。D 缺本周记录，始终跳过模型。

## 三、复用小女仆自带模型

桌面端 [InferenceEngine](../../InferenceEngine.cs) 使用临时端口、临时密钥，并会空闲卸载。这里独立启动同一份 Qwen3.5-4B-Q4_K_M.gguf 和 llama-server.exe。无需另装推理框架。先退出桌面端以减少内存竞争。Google Sheets 仍需网络。

1. 在密码管理器生成并保存一段 32–128 位随机英文字母和数字。仓库根目录打开专用 PowerShell 终端，运行下行，在隐藏输入提示处输入该密钥。等待模型加载完成，保持终端开启。脚本通过进程环境变量传入密钥，勿将其写入工作流或日志。

~~~powershell
.\Workflows\weekly\start-local-model.ps1
~~~

2. 新建工作流，导入[本机版](../../Workflows/weekly/Your-Maid-Weekly-04.json)，按第一节配置六个表格节点。Draft Provider 使用 Header Auth，在 n8n 凭据管理器中设置 Name 为 Authorization，Value 为 Bearer 加一个空格和同一密钥。不要把密钥发到聊天中。
3. 确认节点 POST 到 http://127.0.0.1:18084/v1/chat/completions，Plan Versions 的 model 为 your-maid-weekly。仅适用于 n8n 与模型同机运行。端口冲突时同步修改脚本和节点，保持绑定回环地址。若本机策略限制访问回环地址，先检查 n8n 执行日志，勿公开模型端口。
4. 完整执行，对照第二节检查结果。真实模型可能返回不合规文本。DRAFT_AUTH 先核对凭据，DRAFT_SERVICE 检查进程与地址，DRAFT_TIMEOUT 检查本机负载。单次超时 180 秒，暂时性失败最多再试两次，退避 2 秒和 4 秒。非法内容不在本次自动重试。结束后在模型终端按 Ctrl+C。

## 四、理解契约与回滚

- Request Context 只将指标与 flags 放入模型用户消息。保持合成数据测试。英文草稿限定 summary、observations 和 suggested_action，每段最多 240 字符，观察项 1–3 条。校验器过滤数字和部分风险措辞，无法证明结论正确。人工核查原因、趋势和建议后再决定是否批准。ready 仅表示可审核。
- Reports 的 payload_json 包含 meta 和 report。meta 保存 rules、prompt、mode、model。更改计算规则或提示词时同步更新 Plan Versions 中的相应版本。比较同一客户同周的最新版本，输入或配置变化才重新生成成功草稿。切换模拟和本机模式也会触发重新计算。
- 先写新版本，再回读逐条比对，最后写入 Batches。manifest_json 包含全部 report_key 和 revision。中断时只认已完成清单，查清写入结果后完整重跑。Sheets 无事务或跨进程锁，禁止并发写同一工作簿。出现重复键和版本时先备份并核查，勿自动覆盖。
- 桌面端手动导入只保存 Completed Batch 的 batch 对象为 UTF-8 JSON。使用独立测试数据环境，避免和已有同键同版本的演示数据冲突。尚未接入自动同步。
- 回滚时停止本机模型，停用第四阶段工作流，继续使用第三阶段只读版。保留测试工作簿以便核查。

## 五、离线复验与自测

~~~powershell
node Workflows/weekly/build-drafts.js
node Workflows/weekly/validate-draft.js
node --test Tests/Automation/buildReports.test.js Tests/Automation/workflow.test.js Tests/Automation/drafts.test.js
~~~

验证单份草稿可在 validate-draft.js 后追加 JSON 文件路径。重建导出会覆盖仓库里的两份第四阶段 JSON，修改逻辑请编辑生成器及源文件。

1. 为什么相同输入重跑时 Reports 行数不变，Batches 仍然增加？
2. 为什么非法 JSON 与网络超时采用不同的重试策略？
3. 写完部分客户后进程退出，读取方如何避免混用不同批次？
