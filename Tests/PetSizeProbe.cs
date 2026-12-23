using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

class PetSizeProbe
{
    [STAThread]
    static void Main()
    {
        var asm = Assembly.LoadFrom("Your-Maid.exe");

        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        const BindingFlags instance = BindingFlags.NonPublic | BindingFlags.Instance;
        const BindingFlags shared = BindingFlags.NonPublic | BindingFlags.Static;
        string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(root);
        try
        {

            var prefs = asm.GetType("Your_Maid.Preferences");
            string file = Path.Combine(root, "preferences.txt");
            var field = prefs.GetField("FileName",shared);
            field.GetValue(null);
            field.SetValue(null,file);
            if (!file.Equals(field.GetValue(null))) throw new Exception("Preferences isolation");
            var size = prefs.GetProperty("Size",shared);
            var readSize=prefs.GetMethod("ReadSize",shared);
            var legacy=readSize.Invoke(null,new object[]{new[]{"Balanced","System","False","False","True"}});
            if (legacy.ToString()!="Small") throw new Exception("Legacy default");
            size.SetValue(null,legacy);
            prefs.GetProperty("StartPrivate",shared).SetValue(null,false);
            asm.GetType("Your_Maid.L10n").GetMethod("Refresh",shared).Invoke(null,null);

            var pt = asm.GetType("Your_Maid.PetWindow");
            var pet = (Window)Activator.CreateInstance(pt);
            pet.Opacity=0;
            var args=Environment.GetCommandLineArgs();
            if (args.Length==3) {
                using (var ready=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.ManualReset,"YourMaid.Started."+args[2])) {
                    asm.GetType("Your_Maid.Updates.UpdateLaunch").GetMethod("ConfirmStartup",shared).Invoke(null,new object[]{pet});
                    pet.Show();
                    pet.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate {}));
                    if (!ready.WaitOne(0)) throw new Exception("Missing pet startup confirmation");
                    Console.WriteLine("PASS pet startup confirmation");
                }
            } else pet.Show();
            if (pet.Width!=96 || pet.Height!=96) throw new Exception("Small");
            var ct = asm.GetType("Your_Maid.ChatWindow");
            var chat=(Window)Activator.CreateInstance(ct,instance,null,new object[]{
                pt.GetField("engine",instance).GetValue(pet),Path.Combine(root,"chat.db")},null);
            chat.Opacity=0;
            chat.ShowInTaskbar=false;
            chat.Show();
            var web=ct.GetProperty("WebSearch",instance).GetValue(chat);
            var method=web.GetType().GetMethod("SearchAsync",instance);
            var parameters=method.GetParameters();
            foreach (bool temporary in new[]{false,true,false}) {
                ct.GetMethod("SetPrivate",instance).Invoke(chat,new object[]{temporary});
                var task=method.Invoke(web,new object[]{"offline",Enum.ToObject(parameters[1].ParameterType,0),
                    Enum.ToObject(parameters[2].ParameterType,0),System.Threading.CancellationToken.None});
                var result=task.GetType().GetProperty("Result").GetValue(task);
                if (result.GetType().GetProperty("Status",instance).GetValue(result).ToString() !=
                    (temporary ? "Private" : "Disabled")) throw new Exception("Web search isolation");
            }
            Console.WriteLine("PASS chat web search isolation");
            int previous=0;
            foreach (int index in new[]{2,1,0,1,-1})
            {
                app.Dispatcher.BeginInvoke(new Action(delegate {
                    foreach (Window window in app.Windows)
                    {
                        if (window.GetType().Name!="SettingsWindow") continue;
                        var choice=(ComboBox)window.FindName("SizeChoice");
                        if (choice.SelectedIndex!=previous) throw new Exception("Restored size");
                        choice.SelectedIndex=index<0?2:index;
                        var auto=(CheckBox)window.FindName("AutoUpdates");
                        if (auto.IsChecked!=(previous!=2)) throw new Exception("Update preference reload");
                        auto.IsChecked=index>=0 && index!=2;
                        if (index<0) window.DialogResult=false;
                        else window.GetType().GetMethod("Save",instance).Invoke(window,new object[]{null,null});
                        break;
                    }
                }),DispatcherPriority.Loaded);
                ct.GetMethod("Settings",instance).Invoke(chat,new object[]{null,null});
                if (index>=0) previous=index;
                if (bool.Parse(File.ReadAllLines(file)[6])!=(previous!=2))
                    throw new Exception("Update preference save or cancel");
                int side=96+48*previous;
                pet.UpdateLayout();
                if (pet.Width!=side || pet.Height!=side || File.ReadAllLines(file)[5]!=size.GetValue(null).ToString())
                    throw new Exception("Saved size");
                if (pet.Left+side>SystemParameters.WorkArea.Right+1 || pet.Top+side>SystemParameters.WorkArea.Bottom+1)
                    throw new Exception("Screen bounds");
                if (!readSize.Invoke(null,new object[]{File.ReadAllLines(file)}).Equals(size.GetValue(null)))
                    throw new Exception("Size reload");
                var safe=pt.GetMethod("SafeStep",shared);
                var box=new Rect(0,0,side,side);
                var next=new Rect(3,0,side,side);
                if ((bool)safe.Invoke(null,new object[]{box,next,new Point(side+12,side/2),180})
                    || !(bool)safe.Invoke(null,new object[]{box,next,new Point(side+350,side/2),180}))
                    throw new Exception("Wandering clearance");
                var head=pt.GetMethod("CheckHead",instance);
                head.Invoke(pet,new object[]{new Point(side*.6,side*.5)});
                if (!((System.Windows.Controls.Primitives.Popup)pt.GetField("bubble",instance).GetValue(pet)).IsOpen)
                    throw new Exception("Greeting");
                head.Invoke(pet,new object[]{new Point(0,0)});
                pt.GetMethod("MovePet",instance).Invoke(pet,new object[]{new Vector(-12,-5)});
                pt.GetMethod("EndDrag",instance).Invoke(pet,null);
                Console.WriteLine("PASS {0} x {0} {1}",side,index<0?"cancel":"save");
            }
            chat.Close();
            pet.Close();
        }
        catch (Exception ex)
        {
            for (;ex!=null;ex=ex.InnerException) Console.WriteLine(ex.GetType().Name+" "+ex.Message);
            Environment.ExitCode=1;
        }
        finally { Directory.Delete(root,true); }
    }
}
