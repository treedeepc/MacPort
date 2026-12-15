using System;
using System.Linq;
using System.Windows;
using System.Threading;
using System.Threading.Tasks;
using Forms=System.Windows.Forms;

partial class App {
 Forms.NotifyIcon tray;
 Forms.ContextMenuStrip menu;
 Forms.ToolStripItem ejectItem,exitItem;
 Session[] displayed;
 string trayLanguage;
 bool trayDark;
 System.Drawing.Icon smallIcon;
 bool quitting,hinted;
 WindowState previous=WindowState.Normal;
 [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
 static extern uint RegisterWindowMessage(string name);
 static readonly uint upgradeMessage=RegisterWindowMessage("TreeDeep.MacPort.PrepareUpgrade.1");
 IntPtr UpgradeRequest(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled){
  if(upgradeMessage==0||msg!=upgradeMessage)return IntPtr.Zero;
  handled=true;
  if(busy||quitting||dialog!=null||!win.IsEnabled)return new IntPtr(2);
  if(mounts.Any(m=>!m.Drive.PrepareUpgrade())){
   foreach(var m in mounts)m.Drive.CancelUpgrade();
   return new IntPtr(2);
  }
  busy=true;
  monitor.Stop();
  win.Dispatcher.BeginInvoke(new Action(async delegate{
   try{
    var mounted=mounts.Select(m=>m.Point).ToArray();
    await EjectAll();
    await Release();
    if(mounted.Any(p=>System.IO.Directory.Exists(p+"\\")))throw new System.IO.IOException(Lang.T("InUse"));
    quitting=true;
    win.Close();
   }catch(Exception ex){
    foreach(var m in mounts)m.Drive.CancelUpgrade();
    busy=quitting=false;monitor.Start();RefreshTray();
    Label("Status").Text=Lang.T("Failed")+" · "+ex.Message;
   }
  }));
  return new IntPtr(1);
 }

 void Restore(){
  if(quitting)return;
  if(dialog!=null){dialog.Activate();return;}
  if(win.WindowState==WindowState.Minimized)win.WindowState=previous;
  if(!win.IsVisible)win.Show();
  win.Activate();
 }
 void Background(){
  if(quitting||tray==null)return;
  Secret.Clear();
  win.Hide();
  if(!hinted){
   hinted=true;
   tray.ShowBalloonTip(3500,Lang.T("Background"),T("TrayHint"),Forms.ToolTipIcon.Info);
  }
 }
 void Browse(Session m){
  if(busy||dialog!=null||!mounts.Contains(m))return;
  try{System.Diagnostics.Process.Start("explorer.exe",m.Point+"\\");}
  catch(Exception ex){Restore();Label("Status").Text=Lang.T("Failed")+" · "+ex.Message;}
 }
 async Task ConfirmEject(Session m){
  if(busy||quitting||dialog!=null||(m!=null&&!mounts.Contains(m)))return;
  Restore();
  var name=m==null?String.Join(", ",mounts.Select(x=>Lang.Ltr(x.Point))):Lang.Ltr(m.Point);
  if(MessageBox.Show(win,T("Confirm",name),Lang.T("Eject"),MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No,Lang.RTL?MessageBoxOptions.RightAlign|MessageBoxOptions.RtlReading:MessageBoxOptions.None)==MessageBoxResult.Yes)
   await Run(Lang.T("Busy"),()=>m==null?EjectAll():Eject(m));
 }
 void RefreshTray(){
  if(tray==null)return;
  var list=mounts.OrderBy(m=>m.Point).ToArray();
  tray.Text="MacPort · "+(busy?T("Busy"):list.Length==0?T("Idle"):T("Mounted")+": "+(list.Length==1?Lang.Ltr(list[0].Point):list.Length.ToString()));
  if(trayLanguage!=Lang.Code||trayDark!=dark||displayed==null||!displayed.SequenceEqual(list)){
   trayLanguage=Lang.Code;trayDark=dark;
   tray.BalloonTipTitle=T("Background");
   tray.BalloonTipText=T("TrayHint");
   displayed=list;
   menu.RightToLeft=Lang.RTL?Forms.RightToLeft.Yes:Forms.RightToLeft.No;
   menu.BackColor=dark?System.Drawing.Color.FromArgb(24,39,51):System.Drawing.Color.White;
   menu.ForeColor=dark?System.Drawing.Color.White:System.Drawing.Color.Black;
   menu.RenderMode=Forms.ToolStripRenderMode.System;
   while(menu.Items.Count>0)menu.Items[0].Dispose();
   menu.Items.Add(Lang.T("Show"),null,delegate{Restore();});
   menu.Items.Add(new Forms.ToolStripSeparator());
   if(list.Length<2){
    var m=list.FirstOrDefault();
    menu.Items.Add(m==null?Lang.T("Browse"):T("OpenDrive",Lang.Ltr(m.Point)),null,delegate{Browse(m);});
    ejectItem=menu.Items.Add(m==null?Lang.T("Eject"):T("EjectDrive",Lang.Ltr(m.Point)),null,async delegate{await ConfirmEject(m);});
   }else{
    foreach(var item in list){
     var m=item;
     var name=m.Source.Name.Replace("\r"," ").Replace("\n"," ");
     if(name.Length>30)name=name.Substring(0,29)+"…";
     var group=new Forms.ToolStripMenuItem(Lang.Ltr(m.Point)+"   "+name.Replace("&","&&"));
     group.DropDown.RightToLeft=menu.RightToLeft;
     group.DropDown.BackColor=menu.BackColor;group.DropDown.ForeColor=menu.ForeColor;
     group.DropDownItems.Add(Lang.T("Browse"),null,delegate{Browse(m);});
     group.DropDownItems.Add(Lang.T("Details"),null,async delegate{
      if(busy||dialog!=null||!mounts.Contains(m))return;
      Restore();await Run(Lang.T("Busy"),()=>Open(m.Part));
     });
     group.DropDownItems.Add(T("EjectDrive",Lang.Ltr(m.Point)),null,async delegate{await ConfirmEject(m);});
     menu.Items.Add(group);
    }
    menu.Items.Add(new Forms.ToolStripSeparator());
    ejectItem=menu.Items.Add(Lang.T("All"),null,async delegate{await ConfirmEject(null);});
   }
   menu.Items.Add(new Forms.ToolStripSeparator());
   menu.Items.Add(T("Settings"),null,delegate{Settings();});
   menu.Items.Add(T("About"),null,delegate{if(!busy)Btn("About").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));});
   exitItem=menu.Items.Add(Lang.T("Exit"),null,delegate{ExitApp();});
  }
  for(int i=2;i<menu.Items.Count-4;i++)menu.Items[i].Enabled=list.Length>0&&!busy;
  menu.Items[menu.Items.Count-3].Enabled=menu.Items[menu.Items.Count-2].Enabled=exitItem.Enabled=!busy;
 }
 async void ExitApp(){
  if(busy||quitting||dialog!=null)return;
  if(mounts.Count>0){
   Restore();
   var points=String.Join(", ",mounts.Select(m=>Lang.Ltr(m.Point)).OrderBy(p=>p));
   if(MessageBox.Show(win,T("Confirm",points),Lang.T("Exit"),MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No,Lang.RTL?MessageBoxOptions.RightAlign|MessageBoxOptions.RtlReading:MessageBoxOptions.None)!=MessageBoxResult.Yes)return;
   await Run(Lang.T("Busy"),EjectAll);
   if(busy||mounts.Count>0)return;
  }
  quitting=true;
  win.Close();
 }
 void InitTray(){
  win.SourceInitialized+=delegate{
   ((System.Windows.Interop.HwndSource)PresentationSource.FromVisual(win)).AddHook(UpgradeRequest);
  };
  using(var stream=typeof(App).Assembly.GetManifestResourceStream("MacPort.ico"))
   smallIcon=new System.Drawing.Icon(stream,Forms.SystemInformation.SmallIconSize);
  menu=new Forms.ContextMenuStrip();
  tray=new Forms.NotifyIcon{Icon=smallIcon,ContextMenuStrip=menu};
  tray.MouseClick+=(s,e)=>{if(e.Button==Forms.MouseButtons.Left)Restore();};
  tray.BalloonTipClicked+=delegate{Restore();};
  RefreshTray();tray.Visible=true;
  win.StateChanged+=delegate{
   if(win.WindowState==WindowState.Minimized)Background();
   else previous=win.WindowState;
  };
  win.Closing+=(s,e)=>{if(!quitting){e.Cancel=true;Background();}};
  win.Closed+=delegate{DisposeTray();};
 }
 void DisposeTray(){
  if(tray==null)return;
  tray.Visible=false;tray.Dispose();tray=null;
  menu.Dispose();smallIcon.Dispose();
 }
 static void RunDesktop(string[] args){
  // Device helpers bypass this path. Keep elevated and standard sessions separate.
  var user=System.Security.Principal.WindowsIdentity.GetCurrent();
  var elevated=new System.Security.Principal.WindowsPrincipal(user).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
  bool first;
  using(var wake=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\MacPort.UI."+user.User.Value+"."+elevated,out first)){
   if(!first){if(!args.Contains("--tray"))wake.Set();return;}
   var desktop=new Application();
   var app=new App();app.Init();app.InitTray();
   bool silent=args.Contains("--tray");
   if(silent){app.win.ShowActivated=false;app.win.ShowInTaskbar=false;app.win.Opacity=0;}
   desktop.SessionEnding+=delegate{app.quitting=true;};
   bool started=false;
   app.win.Loaded+=async delegate{if(started)return;started=true;if(silent){app.win.Hide();app.win.Opacity=1;app.win.ShowInTaskbar=true;}await app.Run(Lang.T("Busy"),async ()=>{await app.Scan();
    if(args.Contains("--inspect")){var parts=await Task.Run(()=>Partition.Scan());if(parts.Count==1&&parts[0].Name.StartsWith("APFS"))await app.Open(parts[0]);}
   });
   app.monitor.Start();
   await app.TryAuto(app.detected);
   };
   var dispatcher=app.win.Dispatcher;
   var registration=ThreadPool.RegisterWaitForSingleObject(wake,delegate(object state,bool timeout){
    if(!dispatcher.HasShutdownStarted)dispatcher.BeginInvoke(new Action(app.Restore));
   },null,Timeout.Infinite,false);
   try{desktop.Run(app.win);}
   finally{registration.Unregister(null);app.DisposeTray();}
  }
 }
}
