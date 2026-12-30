# 周报契约 v1

## 输入

UTF-8 CSV 首行为精确列名。字符串 ID 区分大小写，保留前导零，禁止空值和竖线。固定 CAD，同一批线索归因，跨周成交暂不覆盖。

- Clients 为 client_id,client_name,manager,active。前三项文本，ID 唯一，active 只接受 TRUE/FALSE。建议重复主键或非法开关阻止发布，避免猜测归属。
- Performance 为 client_id,week_start,spend_cents,leads,closes,revenue_cents。按 ID 和日期关联，不依赖排序。周一 09:00 America/Toronto 取上一完整自然周和再前一周，以当地周一 YYYY-MM-DD 标识。样例运行日 2026-12-28，本期 21 日，对比期 14 日。
- 停用跳过，未知 ID 单列 UNKNOWN_CLIENT，不造客户。两周分别检查唯一行、四个非负整数、成交不超过线索。空白先判错。缺本期或任一已有行非法均为该客户 data_error，跳过 AI。缺对比行允许出稿。

## 传输与值

阶段二本机限制为 UTF-8（可带 BOM）、最多 5 MiB、每批 1–5000 个客户。批次和客户 ID 最多 128 字符，客户名称和负责人最多 256 字符。revision 为正 Int32。原始非负整数不超过 JavaScript 安全整数上限，错误单元格用 null 表示。摘要上限 2000 字符，建议及每条观察上限 1000 字符。按序保留观察，按序号规则排序 flags、errors 后比较，代码使用大写英文、数字和下划线。批次 ID 重用时必须匹配原周次和成员版本。时间和属性顺序不参与报告版本比较。

本地文件与认证 GET 查询 week_start 使用同一 UTF-8 JSON。仅 HTTPS 或回环 HTTP，Header 认证，禁止跨主机跳转。建议初始上限 5 MiB，读取时限制，待实测。以下字段均必填，示例见 [batch.json](../../Tests/Automation/Fixtures/batch.json)。

- 根对象 schema_version 为整数 1，batch_id 非空文本，week_start 为请求周一，generated_at_utc 为完成时间 ISO 8601 UTC Z，reports 为客户唯一的数组。
- 每项 client_id、client_name、manager 为文本，revision 为正整数，status 为来源状态。current 和 previous 只含四个原始数值键，沿用 Performance 名称。建议缺行或无可靠唯一行时整个对象为 null，非法单元格可置 null 并报告错误，禁止补零。
- metrics 四键均为数值或 null。cpl_cents 为本期花费分除以线索，四舍五入到整数分。close_rate_pct 为成交除以线索乘 100，roas 为收入除以花费，leads_change_pct 为本期与前期线索之差除以前期线索乘 100。示例后三项传两位小数精度，显示补足两位，百分数按百分点数值传输。零分母或缺基准对应值为 null，显示 N/A。
- flags 为不重复代码数组。未舍入环比 ≤ −30% 加 LEADS_DOWN，本期零线索加 ZERO_LEADS，可并存。缺前期加 NO_BASELINE。前期存在但为零时环比无定义，不标缺行。
- errors 为安全代码数组，不含原文。ready 要求无错误且 draft 有非空英文 summary、suggested_action 和一至三条字符串 observations，无额外字段。data_error 时四指标全 null，draft 为 null，错误见样例。draft_error 保留有效指标与风险，draft 为 null，错误如 INVALID_DRAFT、DRAFT_TIMEOUT。错误状态至少一个代码。样例为人工模拟。
- 只有 ready 可进入本地 pending_review。退回须记录原因，编辑后可再送审。保留来源、编辑副本和操作时间，批准绑定版本及编辑内容，任何修改或新版均需重审，旧版只读。

## 一致性

Reports 表头 report_key,revision,batch_id,payload_json。键为 client_id|week_start，版本从 1 递增。建议 payload_json 保存报告项及内部规则和提示词版本，查询只投影报告项。按规范化两周输入、客户字段和规则及提示词版本比较最近成功结果，未变复用，无需再调 AI。失败可重试，修复或内容变化追加新版。相同失败不重复写。batch_id 保留首次写入批次。

Batches 表头 batch_id,week_start,completed_at_utc,manifest_json。串行单写入者，全部落表后最后追加清单，数组示例见 expected.json。按请求周取最近完成清单，逐个精确匹配键和版本，允许引用旧批次。无清单返回 NOT_READY，缺版本返回 INCOMPLETE_BATCH，不拼接各客户最新行。Sheets 无事务保障。

本机分批次、成员、报告版本、导入记录保存。规范化比较类型和字段，忽略属性顺序与批次元数据，保留文案顺序。相同客户、周、版本同内容跳过，冲突拒绝并在回滚后记安全码。旧版不得覆盖新版。结构错误、重复客户、未知版本、周期不符、截断均整批回滚。合法客户级错误随批保存。
