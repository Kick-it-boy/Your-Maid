# Your-Maid 联调与验收教程

[简体中文](weekly-zh.pdf) · [English](weekly-en.pdf) · [日本語](weekly-ja.pdf) · [Español](weekly-es.pdf) · [Français](weekly-fr.pdf)

打开聊天窗口右侧办公自动化栏，点击顶部「教程 PDF」阅读，或点击「导出练习包」保存 ZIP。两个按钮都按当前界面语言解析，包括跟随系统。切换语言后重新导出即可更换包内的 Guide.pdf。不会切换或关闭已打开的阅读器。请为每次导出选择新文件名，再将 ZIP 全部解压。

练习包共 9 个文件，包括 Clients.csv、Performance.csv、measurements.csv、03、04-Mock、04、05 四份独立工作流 JSON、start-local-model.ps1 和 Guide.pdf。文件从程序内嵌资源导出，用户无需源码或 LaTeX。包内不含个人配置、数据库、凭据、模型权重或推理程序。Google 服务仍需要网络，模拟版也会写入真实测试工作簿。

v0.4.2 可在「本地环境」直达工作流、启动模型 API 并复制完整授权值。使用桌面模式请保持程序运行。手动备用方式是在解压目录运行 `.\start-local-model.ps1 -CheckOnly` 检查默认安装文件。自定义安装请追加 `-AppDir "D:\Apps\Your-Maid"` 并替换为实际安装目录。显示 OK 表示两个文件存在，去掉 -CheckOnly 才会启动进程。导出本身不会运行脚本。不要同时使用两种启动方式。

## 维护

五个 weekly-*.tex 入口共用 [manual.tex](manual.tex)，语言参数顺序为简中、英、日、西、法。修改共享正文后在 Windows 项目根目录执行下列命令。字体需要 Segoe UI、Consolas、Microsoft YaHei、Yu Gothic。首次运行 Tectonic 可能需要下载 TeX 包，缓存齐备后可加 --only-cached。

~~~powershell
Push-Location docs/automation/manual
try {
    foreach ($lang in 'zh','en','ja','es','fr') {
        tectonic "weekly-$lang.tex"
        if ($LASTEXITCODE) { throw "PDF build failed for $lang" }
    }
} finally { Pop-Location }
~~~

核对每份 PDF 有 11 页及书签。若增减章节，请同步更新页脚总数和首页导航。重新构建 Your-Maid.csproj 的 Release 配置，运行 Tests/Test-Automation.ps1。普通应用构建直接嵌入成品，无需调用 LaTeX。手测时切换语言后重新点击按钮，检查对应文本、复制命令及离线打开效果。
