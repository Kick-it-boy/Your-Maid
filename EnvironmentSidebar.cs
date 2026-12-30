using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Your_Maid
{
    public partial class ChatWindow
    {
        private bool editorBusy, editorReady, apiBusy, apiOccupied;
        private string environmentMessage, editorIssue;

        private void RenderEnvironment()
        {
            if (EnvironmentView.Visibility!=Visibility.Visible) return;
            EditorStatus.Text="Node.js · "+R(AutomationEnvironment.Node()!=null?"EnvFound":"EnvAbsent")+"   /   n8n · "+
                R(editorBusy?"EnvChecking":editorReady?"EnvRunning":editorIssue ??
                    (AutomationEnvironment.Installed?"EnvOff":"EnvAbsent"));
            LaunchEditor.Content=R(editorReady?"EnvOpen":"EnvLaunch");
            LaunchEditor.IsEnabled=CheckEnvironment.IsEnabled=!editorBusy;
            ApiStatus.Text=R(apiBusy?"EnvChecking":engine.ApiReady?"EnvRunning":apiOccupied?"EnvPort":"EnvOff");
            LaunchApi.Content=R(engine.ApiEnabled?"EnvApiOff":"EnvApiOn");
            LaunchApi.IsEnabled=!apiBusy && generation==null && engine.State!=EngineState.Loading &&
                engine.State!=EngineState.Generating && (engine.ApiEnabled || !apiOccupied);
            CopyApi.IsEnabled=engine.ApiReady;
            EnvironmentNote.Text=environmentMessage==null?"":R(environmentMessage);
        }

        private void ToggleEnvironment(object sender,RoutedEventArgs e)
        {
            bool show=EnvironmentView.Visibility!=Visibility.Visible;
            EnvironmentView.Visibility=show?Visibility.Visible:Visibility.Collapsed;
            ReportWorkspace.Visibility=SyncPanel.Visibility=show?Visibility.Collapsed:Visibility.Visible;
            EnvironmentButton.SetResourceReference(ContentControl.ContentProperty,show?"Ui.REnvBack":"Ui.REnv");
            if (show) CheckLocalServices(sender,e);
        }

        private async void CheckLocalServices(object sender,RoutedEventArgs e) => await UpdateEditor(false);
        private async void StartEditor(object sender,RoutedEventArgs e) => await UpdateEditor(true);

        private async Task UpdateEditor(bool launch)
        {
            if (editorBusy) return;
            editorBusy=true;
            editorIssue=environmentMessage=null;
            RenderEnvironment();
            try
            {
                if (launch) editorIssue=await AutomationEnvironment.EnsureEditorAsync(reading.Token);
                editorReady=launch ? editorIssue==null :
                    await AutomationEnvironment.ReadyAsync(AutomationEnvironment.EditorPort,reading.Token);
                reading.Token.ThrowIfCancellationRequested();
                if (!editorReady && editorIssue==null && AutomationEnvironment.PortInUse(AutomationEnvironment.EditorPort))
                    editorIssue="EnvPort";
                if (launch && editorReady)
                    Process.Start(new ProcessStartInfo(AutomationEnvironment.Workflows) {UseShellExecute=true})?.Dispose();
            }
            catch (OperationCanceledException) { }
            catch { editorReady=false; editorIssue="EnvFailed"; }
            finally
            {
                editorBusy=false;
                apiOccupied=!engine.ApiEnabled && AutomationEnvironment.PortInUse(AutomationEnvironment.ApiPort);
                RenderEnvironment();
            }
        }

        private async void ToggleModelApi(object sender,RoutedEventArgs e)
        {
            if (apiBusy || generation!=null) return;
            environmentMessage=null;
            apiBusy=true;
            RenderEnvironment();
            try
            {
                if (engine.ApiEnabled) engine.DisableApi();
                else
                {
                    string file=Path.GetFullPath(databasePath)+".model-api.dat";
                    string token=AutomationEnvironment.LoadOrCreateToken(file);
                    await engine.EnableApiAsync(token,reading.Token);
                }
            }
            catch (OperationCanceledException) { }
            catch { environmentMessage="EnvModelFailed"; }
            finally
            {
                apiBusy=false;
                apiOccupied=!engine.ApiEnabled && AutomationEnvironment.PortInUse(AutomationEnvironment.ApiPort);
                RenderEnvironment();
            }
        }

        private void CopyAuthorization(object sender,RoutedEventArgs e)
        {
            string value=engine.ApiAuthorization;
            if (value==null) return;
            try
            {
                Clipboard.SetText(value);
                environmentMessage="EnvCopied";
            }
            catch { environmentMessage="EnvCopyFailed"; }
            RenderEnvironment();
        }
    }
}
