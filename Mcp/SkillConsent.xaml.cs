using System;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace Your_Maid
{
    public partial class SkillConsent : Window
    {
        internal SkillConsent(SkillDefinition skill, bool installed)
        {
            InitializeComponent();
            if (Preferences.LargeText) FontSize=19;
            MaxHeight=SystemParameters.WorkArea.Height;
            NameLabel.Text=skill.Title+" · "+skill.Id;
            Service.Text=L10n.Get(installed ? "SkillReuse" : "SkillDeploy");
            Scope.Text=string.Join("\n\n",skill.Tools.Select(t=>L10n.Get(
                OfficeTools.Scope(t))));
            Allow.Content=L10n.Get(installed ? "SkillAllow" : "SkillInstallAllow");
            Loaded+=(s,e)=>Reject.Focus();
        }

        private void Approve(object sender,RoutedEventArgs e) => DialogResult=true;
    }

    public partial class ChatWindow
    {
        // Only called after explicit approval of this skill and this send.
        private async Task<string> RunSkillTools(SkillDefinition skill,string message,CancellationToken token)
        {
            var data=new StringBuilder();
            try
            {
                foreach (var tool in skill.Tools)
                {
                    token.ThrowIfCancellationRequested();
                    if (tool=="word_document")
                    {
                        await office.Execute(null,"",token);
                        continue;
                    }
                    if (tool=="excel_stats")
                    {
                        data.AppendLine(await OfficeTools.Excel(office,OfficeTools.SingleWorkbook(files.Keys),token));
                        continue;
                    }
                    if (tool=="calculator" || tool=="date_math")
                    {
                        data.AppendLine(await OfficeTools.Calculate(office,tool,message,token));
                        continue;
                    }
                    var value=await office.Execute(tool,tool=="text_count" ? message : "",token);
                    token.ThrowIfCancellationRequested();
                    if (tool=="local_time") data.AppendLine(L10n.Get("ToolClock")+" "+value);
                    else
                    {
                        var counts=value.Split(',');
                        data.AppendLine(L10n.Get("SkillMessageStats")+" · "+
                            string.Format(L10n.Get("OfficeStats"),int.Parse(counts[0]),int.Parse(counts[1])));
                    }
                }
                return data.ToString().TrimEnd();
            }
            catch (ArgumentException) { throw; }
            catch (Exception)
            {
                token.ThrowIfCancellationRequested();
                throw new InvalidOperationException(L10n.Get("SkillToolFailed"));
            }
        }
    }
}
