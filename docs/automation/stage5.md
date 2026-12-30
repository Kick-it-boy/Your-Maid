# 阶段五 · n8n 只读同步

在右侧办公自动化边栏展开 **n8n · 只读同步**。默认关闭。生成仍由第四阶段工作流负责，桌面端无后台轮询。桌面使用 GET，仅发送 week_start 与 X-Your-Maid-Key 认证头，不上传聊天、项目文件、模型配置或本地报告。

## 配置查询工作流

1. 在测试工作簿中完成一次第四阶段生成，确认 Batches 有完成清单，Reports 中每个键和版本均可找到。不要用真实客户资料。
2. 新建 n8n 工作流，导入 [Your-Maid-Weekly-05.json](../../Workflows/weekly/Your-Maid-Weekly-05.json)。保留第四阶段的生成工作流。两个查询节点 Read Batches 和 Read Reports 选择同一工作簿，优先使用只有读取权限的 Google 凭据。
3. 在 Weekly GET 的 Header Auth 凭据中填写名称 X-Your-Maid-Key，值使用密码管理器生成的独立随机密钥，例如 48 位随机字母和数字。无需 Bearer 前缀。不要复用模型密钥。避免记录请求头和正文，录屏隐藏凭据、完整地址及 Webhook 输入。
4. 先用 API 客户端在 Webhook 测试监听期间发送 GET，查询参数 week_start 填 2026-12-21。每次测试按需重新启动监听。分别验证正确密钥、错误密钥、无认证。正确时应直接返回 schema_version、batch_id、week_start、generated_at_utc、reports 五字段对象，无外层数组。错误或缺失凭据必须拒绝且不返回客户内容。
5. 发布查询工作流，复制生产地址。桌面端勾选启用，填写地址本身，不附查询参数、账号或片段。仅允许 HTTPS 或 HTTP 回环主机 127.0.0.1、localhost、[::1]。确认目的地后填写同一密钥，保存设置。修改地址会清空密钥。设置文件位于聊天数据库旁，后缀 .weekly.dat，由 Windows 当前用户 DPAPI 保护。
6. 填写周一日期 YYYY-MM-DD，默认多伦多上一完整周。先点测试连接，它会下载并校验批次，不导入。再点同步，检查右侧栏客户及最近同步结果。旧演示数据若同键同版本但内容不同会产生冲突，请用隔离测试环境。同步属于普通导入，清除演示数据不会删除它。
7. 样例预期首次新增 5 条，4 条待审核，D 为数据错误。重跑新增 0，跳过 5。若已存在相同版本，首次也会跳过。读取期间可以取消，数据库提交开始后不再提供取消。失败后检查原有数据仍在。

## 协议与诊断

- 先按周选完成时间最新的清单，再精确查找每个 report_key 与 revision。首次写入的 batch_id 可与本次清单不同。仅投影 payload_json.report，忽略未完成的新版本。不要按客户分别取最大版本。
- 400 表示日期非法。401 和 403 请检查认证。404 NOT_READY 表示该周没有完成清单，也应核对生产地址与工作流是否已发布。409 INCOMPLETE_BATCH 表示清单或引用损坏。429 请降低频率。
- 单次请求 15 秒，临时网络错误、408、429、500、502、503、504 最多重试一次，间隔 1 秒。若服务要求等待更久则停止。拒绝重定向、超过 5 MiB 的响应、错误周次及无效批次。服务应返回 HTTP 200 和 application/json。
- 仅在测试环境运行 `node Tests/Automation/mock-weekly.js` 可启动本机模拟服务。使用终端打印的地址、公开测试值 mock-only 和样例日期。可把路径 /ok 改为 /401、/403、/429、/wrong、/invalid、/large、/slow。按 Ctrl+C 结束。推荐使用下方自动测试，它使用隔离的临时数据库。

## 定时与回退

在第四阶段生成工作流中清空 Report Week 的 fixedWeek，设置工作流时区 America/Toronto，把 Schedule Trigger 接入 Report Week。先设置几分钟后的触发，确认执行历史和 Batches 都出现新记录，再改为周一 09:00。确认本机、npm n8n 和模型服务届时在线。手动执行不能验证定时。第五阶段查询工作流不添加定时器。

回退时取消勾选并保存以删除连接配置和上次结果，停用查询工作流并撤销对应凭据。已有本机周报保留，可继续离线导入 JSON。若要移除代码，按进度文件清单还原第五阶段变更，保留之前阶段的未提交工作。

## 离线复验

在仓库根目录使用 Visual Studio 开发者 PowerShell。

~~~powershell
MSBuild.exe Your-Maid.csproj /p:Configuration=Release
node Workflows/weekly/build-query.js
node --test Tests/Automation/*.test.js
node Tests/Automation/mock-weekly.js --test
~~~

## 自测

1. 为什么查询时要按完成清单指定的版本读取，不能取每个客户最新一行？
2. 测试连接成功后，哪些本地版本冲突仍会导致同步回滚？
3. 为什么 Windows 凭据保护无法替代 HTTPS 和服务器访问控制？
