using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Your_Maid
{
    public partial class ChatWindow
    {
        private void VersionPicker(ReviewSnapshot s)
        {
            if (!s.Current) Line(R("Historical"),true);
            if (s.Versions.Count<2) return;
            var picker = new ComboBox { ItemsSource=s.Versions.Select(v=>"v"+v).ToList(),
                SelectedIndex=s.Versions.IndexOf(s.Report.Revision), Margin=new Thickness(0,6,0,0) };
            picker.SelectionChanged += (sender,e) => {
                if (picker.SelectedIndex<0 || reportBusy) return;
                try { ShowDetail(reportStore.Review(s.Report.Id,s.Week,s.Versions[picker.SelectedIndex]).Report); }
                catch { Notice("Database"); }
            };
            DetailLines.Children.Add(picker);
        }

        private void ReviewPanel(ReviewSnapshot s)
        {
            Line(R("LocalReview"),true);
            var body = new TextBox { Text=s.Body, IsReadOnly=!s.Current, AcceptsReturn=true,
                TextWrapping=TextWrapping.Wrap, Padding=new Thickness(7), MaxLength=12000,
                MaxHeight=240, VerticalScrollBarVisibility=ScrollBarVisibility.Auto };
            DetailLines.Children.Add(body);
            if (s.Current)
            {
                var reason=new TextBox { MaxLength=500, TextWrapping=TextWrapping.Wrap, Padding=new Thickness(6) };
                if (s.State=="pending_review")
                {
                    Line(R("Reason"));
                    DetailLines.Children.Add(reason);
                }
                var repeat=new CheckBox { Content=new TextBlock { Text=R("Repeat"),TextWrapping=TextWrapping.Wrap },
                    Margin=new Thickness(0,6,0,0) };
                if (s.CanExport && s.Exported) DetailLines.Children.Add(repeat);
                var bar=new WrapPanel { Margin=new Thickness(0,7,0,3) };
                DetailLines.Children.Add(bar);
                var feedback=new TextBlock { TextWrapping=TextWrapping.Wrap, Foreground=System.Windows.Media.Brushes.Maroon };
                DetailLines.Children.Add(feedback);
                Func<string,Button> add=key=>{
                    var b=new Button { Content=R(key),Tag=key,Margin=new Thickness(0,0,6,5),Padding=new Thickness(9,5,9,5) };
                    bar.Children.Add(b);
                    b.Click+=(sender,e)=>{
                        if (reportBusy) return;
                        if (key=="Discard") { body.Text=s.Body; reason.Clear(); return; }
                        string path=null;
                        if (key=="Export")
                        {
                            var dialog=new SaveFileDialog { Filter="Word (*.docx)|*.docx", DefaultExt=".docx",
                                FileName="Weekly-"+s.Week+"-v"+s.Report.Revision+".docx",OverwritePrompt=false };
                            if (dialog.ShowDialog(this)!=true) return;
                            path=dialog.FileName;
                            if (System.IO.File.Exists(path)) { feedback.Text=R("Exists"); return; }
                        }
                        try
                        {
                            reportStore.ApplyReview(s,key,body.Text,reason.Text,path,repeat.IsChecked==true);
                            var fresh=reportStore.Review(s.Report.Id,s.Week,s.Report.Revision);
                            reportPage.States[s.Report.Id]=fresh.State;
                            RenderRows();
                            double offset=DetailScroll.VerticalOffset;
                            ShowDetail(fresh.Report);
                            DetailScroll.ScrollToVerticalOffset(offset);
                            Notice(key=="Export"?"Exported":"Recorded");
                        }
                        catch (System.IO.InvalidDataException) { feedback.Text=R("ReviewConflict"); }
                        catch { feedback.Text=R(key=="Export"?"WriteFailed":"Database"); }
                    };
                    return b;
                };
                var save=add("Edit");
                var discard=add("Discard");
                var approve=s.State=="pending_review"?add("Approve"):null;
                var reject=s.State=="pending_review"?add("Return"):null;
                var submit=s.State=="revised"?add("Submit"):null;
                var export=s.CanExport?add("Export"):null;
                Action refresh=()=>{
                    bool dirty=body.Text!=s.Body;
                    bool why=!string.IsNullOrWhiteSpace(reason.Text);
                    save.IsEnabled=dirty && !string.IsNullOrWhiteSpace(body.Text);
                    discard.IsEnabled=dirty || why;
                    if (approve!=null) approve.IsEnabled=!dirty && !why;
                    if (reject!=null) reject.IsEnabled=!dirty && why;
                    if (submit!=null) submit.IsEnabled=!dirty;
                    if (export!=null) export.IsEnabled=!dirty && (!s.Exported || repeat.IsChecked==true);
                    feedback.Text=dirty?R("Unsaved"):"";
                };
                body.TextChanged+=(o,e)=>refresh();
                reason.TextChanged+=(o,e)=>refresh();
                repeat.Click+=(o,e)=>refresh();
                refresh();
            }
            if (s.Events.Count!=0) Line(R("Audit"),true);
            foreach (var entry in s.Events.AsEnumerable().Reverse())
                Line(entry[0]+" UTC · "+R(entry[1])+(entry[2]==null?"":" · "+entry[2]));
        }
    }
}
