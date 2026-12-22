# Your-Maid 第八阶段测试记录

使用 Windows x64、.NET Framework 4.8 Release 构建。测试机可见物理内存约 31.6 GiB，32 个逻辑处理器。测试数据、聊天数据库和服务副本使用临时目录。未改用户的正式聊天、技能或发布版本。

## 低配评估

本地 Qwen3.5-4B Q4_K_M 采用节能档，限制测试进程与推理子进程使用两个逻辑处理器，关闭 GPU。模型就绪约 1.81–1.93 秒，两轮测试首次正文延迟分别为 457 与 456 毫秒。收到第一段文字后取消，随后新请求成功，首段延迟 268–274 毫秒。推理子进程峰值工作集约 2939 MiB。首次测量输出上限为 48 tokens，最后一次复测使用较短的三个月份问题并输出完整答案。

峰值工作集不等于整机内存需求。4、8、16 GiB 为构造参数测试，验证了 CPU 均衡模式的上下文分别为 2048、2048、4096。未人为耗尽内存，也未模拟旧 CPU、慢盘或低内存换页。4 GiB 机器运行系统与本地模型的余量很小，尚不能承诺流畅度。建议用 8 GiB 真机进一步实测大附件和多任务。

## 办公与项目压力

| 场景 | 结果 |
|---|---|
| Excel 10 列 × 10000 行 | 单遍优化后多次耗时 228–283 ms，核对 A 列数量、总和、均值和极值，另有双工作表测试 |
| Excel 100001 个数值、损坏文件、读取取消 | 分别拒绝、报错或中止，未返回截断统计 |
| Word 64000 字符 | 生成、写入并由内置读取器读回约 155–179 ms；另测中文与 XML 特殊字符 |
| TXT 900000 字符 | 24 ms，另验证了 32 MiB + 1 字节被拒绝 |
| PDF 300 页 | 800 ms，校验全部页标记。每页只含短文本，未覆盖扫描版或复杂图片 |
| 10000 个项目文件 | 首次 149 ms，无改动 26 ms，变更 100 个文件 20 ms，测试宿主工作集增加约 40 MiB |

Excel 计时包含启动工具与本地进程通信，限两个逻辑处理器。基线三次为 280、241、281 ms，测试宿主峰值约 150 MiB。优化后宿主峰值约 145–147 MiB，不含 MCP 子进程。耗时区间重叠，不能据此承诺稳定提速。Word 复读为程序内测试，未在不同版本的 Microsoft Office 中逐一人工检查。

## 异常恢复与安全检查

- 通过真实 MCP 子进程测试正常握手、错误输入、取消、意外退出、再次调用、二进制损坏修复、部署失败回滚、外部配置拒绝及卸载。
- 检查服务映像时保持只读文件句柄到进程退出，阻止常规写入或替换。拒绝服务映像重解析点和非预期配置。该检查不等同于沙箱。
- 技能测试包括损坏、重复、超限、缺少正文、未允许的工具与命令、修复后重载。测试断网、目录签名和正文哈希不匹配，新增正文与预览的当前语言标题、说明和工具声明核对。
- 使用正式客户端从 R2 公网读取目录并安装 team-update、team-faq，验证哈希与重载，未向 R2 写入。
- 重新还原并启用 NuGetAudit 和传递依赖检查，未见相关告警。这是针对上述路径的检查，未覆盖全部第三方组件和运行环境。

## 五语言界面

中、英、日、西、法五种语言，每种渲染普通和窄窗口大字两组，覆盖聊天、技能中心、MCP、工作日志授权、常规设置、存储与隐私共 60 个样本。未发现明显按钮重叠或关键文字裁切。窄窗口下的列表与工具面板需要滚动，已限制窗口高度适应屏幕工作区。使用 WPF 离屏渲染，未覆盖多显示器切换和所有系统 DPI。

## 重跑

从项目根目录编译 Release 后，在 Windows PowerShell 运行下列脚本。CPU 测试依赖本地模型和推理引擎。公网验证单独执行。离线签名测试需要已有 dist/skills/v1/index.txt。

```powershell
powershell.exe -NoProfile -STA -ExecutionPolicy RemoteSigned -File .\Test-ChatHistory.ps1
powershell.exe -NoProfile -STA -ExecutionPolicy RemoteSigned -File .\Test-Mcp.ps1 -Stress
powershell.exe -NoProfile -STA -ExecutionPolicy RemoteSigned -File .\Test-ProjectStress.ps1
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\Tests\Run-Probes.ps1 -Cpu
powershell.exe -NoProfile -STA -ExecutionPolicy RemoteSigned -File .\Tests\VerifyPublicSkills.ps1
```

界面图输出到 obj/UI0.png 和 obj/UI1.png，顺序为普通、窄窗口大字。
