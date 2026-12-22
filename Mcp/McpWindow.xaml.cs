using System;
using System.IO;
using System.Threading;
using System.Windows;

namespace Your_Maid
{
    public partial class ChatWindow
    {
        private OfficeDeployment office = new OfficeDeployment(Path.Combine(Path.GetDirectoryName(Preferences.FileName),"Mcp","Office"));

        private void OpenMcp(object sender,RoutedEventArgs e)
        {
            if (Busy) return;
            var window=new McpWindow(office,Input.Text,Input.MaxLength-Input.Text.Length) { Owner=this };
            if (window.ShowDialog()==true)
            {
                Input.AppendText((Input.Text.Length==0 ? "" : "\n")+window.Result.Text);
                Input.CaretIndex=Input.Text.Length;
                Input.Focus();
            }
        }
    }

    public partial class McpWindow : Window
    {
        private readonly OfficeDeployment service;
        private readonly int remaining;
        private readonly CancellationTokenSource closed=new CancellationTokenSource();

        internal McpWindow(OfficeDeployment deployment,string draft,int room)
        {
            service=deployment;
            remaining=room-(draft.Length==0 ? 0 : 1);
            InitializeComponent();
            MaxWidth=Math.Max(MinWidth,SystemParameters.WorkArea.Width);
            MaxHeight=Math.Max(MinHeight,SystemParameters.WorkArea.Height);
            if (Preferences.LargeText) FontSize=19;
            Sample.Text=draft;
            Automatic.IsChecked=service.Automatic;
            Closed+=(s,e)=>closed.Cancel();
            Update(service.Installed ? "OfficeInstalled" : "OfficeNew",false);
        }

        private void Update(string message,bool busy)
        {
            bool installed=service.Installed;
            Status.Text=L10n.Get(message);
            Deploy.Content=L10n.Get(installed ? "OfficeCheck" : "Mcp");
            Automatic.IsEnabled=Deploy.IsEnabled=Sample.IsEnabled=!busy;
            Calc.IsEnabled=Dates.IsEnabled=Excel.IsEnabled=Word.IsEnabled=installed && !busy;
            Remove.IsEnabled=Count.IsEnabled=Clock.IsEnabled=installed && !busy;
            Insert.IsEnabled=!busy && Result.Text.Length>0 && Result.Text.Length<=remaining;
            if (Result.Text.Length>remaining && Result.Text.Length>0) Status.Text+=" "+L10n.Get("OfficeFull");
        }

        private async void Run(object sender,RoutedEventArgs e)
        {
            string tool=sender==Clock ? "local_time" : sender==Count ? "text_count" : null;
            Result.Clear();
            Update("Loading",true);
            try
            {
                if (sender==Calc || sender==Dates)
                {
                    Result.Text=await OfficeTools.Calculate(service,sender==Calc ? "calculator" : "date_math",Sample.Text,closed.Token);
                    Update("OfficeReady",false);
                    return;
                }
                if (sender==Excel)
                {
                    var picker=new Microsoft.Win32.OpenFileDialog { Filter="Excel|*.xlsx;*.xls;*.xlsm;*.xlsb",Title=L10n.Get("XlStats") };
                    if (picker.ShowDialog(this)==true)
                        Result.Text=await OfficeTools.Excel(service,picker.FileName,closed.Token);
                    Update("OfficeInstalled",false);
                    return;
                }
                if (sender==Word)
                {
                    bool saved=await OfficeTools.SaveWord(this,service,Sample.Text,closed.Token);
                    Update(saved ? "WordSaved" : "OfficeInstalled",false);
                    return;
                }
                string value=await service.Execute(tool,tool=="text_count" ? Sample.Text : "",closed.Token);
                if (closed.IsCancellationRequested) return;
                if (tool=="text_count")
                {
                    var numbers=value.Split(',');
                    Result.Text=string.Format(L10n.Get("OfficeStats"),int.Parse(numbers[0]),int.Parse(numbers[1]));
                }
                else if (tool=="local_time") Result.Text=value;
                Update("OfficeReady",false);
            }
            catch (ArgumentException ex)
            {
                Update("OfficeInstalled",false);
                Status.Text=ex.Message;
            }
            catch (Exception)
            {
                if (!closed.IsCancellationRequested) Update("OfficeFail",false);
            }
        }

        private void ChangeAutomatic(object sender,RoutedEventArgs e)
        {
            try { service.Automatic=Automatic.IsChecked==true; }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Automatic.IsChecked=service.Automatic;
                Status.Text=L10n.Get("OfficeFail");
            }
        }

        private void CopyResult(object sender,RoutedEventArgs e) => DialogResult=true;

        private void Uninstall(object sender,RoutedEventArgs e)
        {
            Result.Clear();
            try { service.Remove(); Update("OfficeNew",false); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            { Update("OfficeFail",false); }
        }
    }
}
