namespace MaidRecovery;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.Run(new RecoveryForm());
    }
}

internal sealed class RecoveryForm : Form
{
    readonly TextBox path = new() { Dock=DockStyle.Fill, ReadOnly=true, PlaceholderText="选择原始 ZIP 文件" };
    readonly TextBox updates = Code();
    readonly TextBox skills = Code();
    readonly Label status = new() { Dock=DockStyle.Fill, Text="首次使用请先自测。恢复只写入当前 Windows 账户，不会配置云端权限。", ForeColor=Color.FromArgb(90,64,80) };
    readonly Button browse = ActionButton("选择备份");
    readonly Button test = ActionButton("仅自测");
    readonly Button restore = ActionButton("恢复到此账户");
    bool busy;

    static TextBox Code() => new() { Dock=DockStyle.Fill,UseSystemPasswordChar=true,MaxLength=128 };
    static Button ActionButton(string text) => new() { Text=text,Dock=DockStyle.Fill, BackColor=Color.White, FlatStyle=FlatStyle.Flat };

    internal RecoveryForm()
    {
        Text="Your-Maid  |  签名密钥恢复";
        Font=new Font("Microsoft YaHei UI",11);
        BackColor=Color.FromArgb(255,246,249);
        ForeColor=Color.FromArgb(72,38,60);
        StartPosition=FormStartPosition.CenterScreen;
        AutoScaleMode=AutoScaleMode.Dpi;
        AutoScroll=true;
        ClientSize=new Size(660,470);
        var grid=new TableLayoutPanel { Dock=DockStyle.Fill,Padding=new Padding(24),ColumnCount=2,RowCount=9,MinimumSize=new Size(610,458) };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,70));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,30));
        foreach(int h in new[]{51,32,45,32,45,32,45,52}) grid.RowStyles.Add(new RowStyle(SizeType.Absolute,h));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        Controls.Add(grid);
        void Line(string text,int row,bool heading=false)
        {
            var l=new Label {Text=text,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,Font=heading ? new Font(Font.FontFamily,17,FontStyle.Bold):Font};
            grid.Controls.Add(l,0,row);
            grid.SetColumnSpan(l,2);
        }
        Line("恢复发布密钥  ·  v2",0,true);
        Line("加密备份包  /  Your-Maid-v2-encrypted.zip",1);
        grid.Controls.Add(path,0,2);
        grid.Controls.Add(browse,1,2);
        Line("自动更新恢复码  /  Updates",3);
        grid.Controls.Add(updates,0,4);
        grid.SetColumnSpan(updates,2);
        Line("技能库恢复码  /  SkillCatalog",5);
        grid.Controls.Add(skills,0,6);
        grid.SetColumnSpan(skills,2);
        grid.Controls.Add(test,0,7);
        grid.Controls.Add(restore,1,7);
        restore.BackColor=Color.FromArgb(158,40,91);
        restore.ForeColor=Color.White;
        grid.Controls.Add(status,0,8);
        grid.SetColumnSpan(status,2);
        var nearby=Path.Combine(AppContext.BaseDirectory,"Your-Maid-v2-encrypted.zip");
        if(File.Exists(nearby)) path.Text=nearby;
        browse.Click+=(_,_)=>{
            using var dialog=new OpenFileDialog { Filter="加密备份 (*.zip)|*.zip",RestoreDirectory=true };
            if(dialog.ShowDialog(this)==DialogResult.OK) path.Text=dialog.FileName;
        };
        test.Click+=async (_,_)=>await Process(false);
        restore.Click+=async (_,_)=>await Process(true);
        FormClosing+=(_,e)=>{ if(busy && e.CloseReason==CloseReason.UserClosing) e.Cancel=true; };
    }

    async Task Process(bool install)
    {
        if(busy) return;
        if(!File.Exists(path.Text)||updates.Text.Trim().Length!=64||skills.Text.Trim().Length!=64)
        {status.Text="请选择加密 ZIP，并分别输入两个 64 位恢复码。"; return;}
        if(install && MessageBox.Show(this,"确认将两把 v2 密钥恢复到当前 Windows 账户？已有密钥必须匹配。不会更改 v1、发布文件或注册续签任务。","确认恢复",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
        busy=true;
        restore.Enabled=test.Enabled=browse.Enabled=updates.Enabled=skills.Enabled=false;
        status.Text="正在离线验证备份和密钥…";
        var file=path.Text;
        var a=updates.Text;
        var b=skills.Text;
        try
        {
            status.Text=await Task.Run(()=>Recovery.Run(file,a,b,install));
            if(install) {updates.Clear();skills.Clear();}
        }
        catch(InvalidDataException ex) {status.Text=ex.Message;}
        catch(Exception) {status.Text="检查未完成。请检查文件、账户权限和密钥容器。保留原机及备份，解决问题后可重试。";}
        finally { busy=false;restore.Enabled=test.Enabled=browse.Enabled=updates.Enabled=skills.Enabled=true; }
    }
}
