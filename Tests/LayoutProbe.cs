using System;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Controls;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
class LayoutProbe {
 [STAThread] static void Main(){
 new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
 SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
 Test(); Dispatcher.Run();
 }
 static async void Test(){
 string path=Path.Combine(Path.GetTempPath(), Guid.NewGuid()+".db");
 try {
 var asm=Assembly.LoadFrom("Your-Maid.exe");
 asm.GetType("Your_Maid.L10n").GetMethod("Refresh",(BindingFlags)40).Invoke(null,null);
 var et=asm.GetType("Your_Maid.InferenceEngine");
 using(var engine=(IDisposable)Activator.CreateInstance(et,true)){
 var ct=asm.GetType("Your_Maid.ChatWindow");
 var flags=(BindingFlags)36;
 Func<Window> open=()=> (Window)Activator.CreateInstance(ct,flags,null,new object[]{engine,path},null);

 var ot=asm.GetType("Your_Maid.OfficeDeployment");
 var svc=Activator.CreateInstance(ot,flags,null,new object[]{path+".tools"},null);
 var catalog=asm.GetType("Your_Maid.SkillCatalog");
 var registry=catalog.GetMethod("Discover",(BindingFlags)40).Invoke(null,new object[]{Path.GetFullPath("Skills/BuiltIn"),path+".skills"});
 var entry=((System.Collections.IEnumerable)catalog.GetProperty("Entries",flags).GetValue(registry)).Cast<object>().First(e=>"work-log".Equals(e.GetType().GetProperty("Id",flags).GetValue(e)));
 var prefs=asm.GetType("Your_Maid.Preferences");
 for(int n=0;n<2;n++){
 var visual=new DrawingVisual();
 using(var g=visual.RenderOpen()){
 g.DrawRectangle(Brushes.White,null,new Rect(0,0,4000,3650));
 for(int i=1;i<=5;i++){
 prefs.GetProperty("LargeText",(BindingFlags)40).SetValue(null,n==1);
 prefs.GetProperty("Language",(BindingFlags)40).SetValue(null,Enum.ToObject(asm.GetType("Your_Maid.AppLanguage"),i));
 prefs.GetProperty("StartPrivate",(BindingFlags)40).SetValue(null,false);
 asm.GetType("Your_Maid.L10n").GetMethod("Refresh",(BindingFlags)40).Invoke(null,null);
 var center=asm.GetType("Your_Maid.SkillCenter");
 var ui=(Window)center.GetConstructors(flags)[0].Invoke(new object[]{null,null});
 center.GetField("catalog",flags).SetValue(ui,registry);
 center.GetMethod("Render",flags|BindingFlags.DeclaredOnly).Invoke(ui,null);
 var m=(Window)Activator.CreateInstance(asm.GetType("Your_Maid.McpWindow"),flags,null,new object[]{svc,"(120+80)*15%",3000},null);
 var consent=(Window)Activator.CreateInstance(asm.GetType("Your_Maid.SkillConsent"),flags,null,new object[]{entry,false},null);
 var settings=(Window)Activator.CreateInstance(asm.GetType("Your_Maid.SettingsWindow"));
 var privacy=(Window)Activator.CreateInstance(asm.GetType("Your_Maid.SettingsWindow"));
 ((TabControl)privacy.FindName("Tabs")).SelectedIndex=1;
 var w=open();
 ((Button)ui.FindName("ImportButton")).IsEnabled=true;
 ((Button)ui.FindName("BrowseButton")).IsEnabled=true;
 int x=0;
 foreach(var win in new[]{w,ui,m,consent,settings,privacy}){
 var c=(FrameworkElement)win.Content;
 var width=(int)win.Width-(win==w?0:18);
 if(n==1)width=win==w?800:win==ui?552:win==m?402:510;
 int height=win==w?480:win==ui?510:n==1?540:650;
 c.Measure(new Size(width,height));
 c.Arrange(new Rect(0,0,width,height));c.UpdateLayout();
 Check(c,i+"-"+n+" "+win.Title);
 var bmp=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
 bmp.Render(c);
 g.DrawRectangle(win.Background,null,new Rect(x,730*(i-1),width,height));
 g.DrawImage(bmp,new Rect(x,730*(i-1),width,height));
 x+=width+12;
 win.Close();
 }
 }
 }
 var result=new RenderTargetBitmap(2000,1825,48,48,PixelFormats.Pbgra32);
 result.Render(visual);
 var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(result));
 using(var output=File.Create("../../obj/UI"+n+".png"))encoder.Save(output);
 var panel=new CroppedBitmap(result,new Int32Rect(n==0?1435:1150,0,550,1825));
 var export=new PngBitmapEncoder();export.Frames.Add(BitmapFrame.Create(panel));
 using(var output=File.Create("../../obj/UISettings"+n+".png"))export.Save(output);
 }
 Console.WriteLine("Rendered 60 layout samples"); await Task.Delay(1);

 }
 }catch(Exception e){Console.WriteLine(e);Environment.ExitCode=1;}
 finally { if(File.Exists(path))File.Delete(path);Dispatcher.CurrentDispatcher.BeginInvokeShutdown(DispatcherPriority.Normal);}
 }

 static void Check(DependencyObject root,string id){
 var text=root as TextBlock;
 if(text!=null && text.ActualWidth>0 && text.TextWrapping==TextWrapping.NoWrap && text.TextTrimming==TextTrimming.None){
 var formatted=new FormattedText(text.Text,System.Globalization.CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,new Typeface(text.FontFamily,text.FontStyle,text.FontWeight,text.FontStretch),text.FontSize,Brushes.Black,1.0);
 if(formatted.Width>text.ActualWidth+2)Console.WriteLine("clip "+id+" "+text.Text+" "+(int)formatted.Width+"/"+(int)text.ActualWidth);
 }
 for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)Check(VisualTreeHelper.GetChild(root,i),id);
 }
}
