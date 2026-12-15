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
 System.Drawing.Icon smallIcon;
 bool quitting,hinted;
 WindowState previous=WindowState.Normal;
 [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
 static extern uint RegisterWindowMessage(string name);
 static readonly uint upgradeMessage=RegisterWindowMessage("TreeDeep.MacPort.PrepareUpgrade.1");
 IntPtr UpgradeRequest(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled){
  if(upgradeMessage==0||msg!=upgradeMessage)return IntPtr.Zero;
  handled=true;
  if(busy||quitting||!win.IsEnabled)return new IntPtr(2);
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
    if(mounted.Any(p=>System.IO.Directory.Exists(p+"\\")))throw new System.IO.IOException("盘符仍在使用。");
    quitting=true;
    win.Close();
   }catch(Exception ex){
    foreach(var m in mounts)m.Drive.CancelUpgrade();
    busy=quitting=false;monitor.Start();RefreshTray();
    Label("Status").Text="无法退出 · "+ex.Message;
   }
  }));
  return new IntPtr(1);
 }

 void Restore(){
  if(quitting)return;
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
   tray.ShowBalloonTip(3500,"MacPort 正在后台运行","左键单击托盘图标恢复窗口，右键可卸载盘符或退出。",Forms.ToolTipIcon.Info);
  }
 }
 void Browse(Session m){
  if(busy||!mounts.Contains(m))return;
  try{System.Diagnostics.Process.Start("explorer.exe",m.Point+"\\");}
  catch(Exception ex){Restore();Label("Status").Text="打开盘符失败 · "+ex.Message;}
 }
 async Task ConfirmEject(Session m){
  if(busy||quitting||(m!=null&&!mounts.Contains(m)))return;
  Restore();
  var name=m==null?"全部 MacPort 盘符":m.Point;
  if(MessageBox.Show(win,"请先关闭正在读取的文件。确定卸载 "+name+" 吗？","卸载盘符",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)
   await Run("正在卸载…",()=>m==null?EjectAll():Eject(m));
 }
 void RefreshTray(){
  if(tray==null)return;
  var list=mounts.OrderBy(m=>m.Point).ToArray();
  tray.Text=busy?"MacPort · 正在处理":list.Length==0?"MacPort · 未挂载":
   list.Length==1?"MacPort · "+list[0].Point+" 已挂载（只读）":"MacPort · 已挂载 "+list.Length+" 个盘符（只读）";
  if(displayed==null||!displayed.SequenceEqual(list)){
   displayed=list;
   while(menu.Items.Count>0)menu.Items[0].Dispose();
   menu.Items.Add("显示主窗口",null,delegate{Restore();});
   menu.Items.Add(new Forms.ToolStripSeparator());
   if(list.Length<2){
    var m=list.FirstOrDefault();
    menu.Items.Add(m==null?"打开盘符":"打开 "+m.Point+" 盘",null,delegate{Browse(m);});
    ejectItem=menu.Items.Add(m==null?"卸载盘符":"卸载 "+m.Point+" 盘",null,async delegate{await ConfirmEject(m);});
   }else{
    foreach(var item in list){
     var m=item;
     var name=m.Source.Name.Replace("\r"," ").Replace("\n"," ");
     if(name.Length>30)name=name.Substring(0,29)+"…";
     var group=new Forms.ToolStripMenuItem(m.Point+"   "+name.Replace("&","&&"));
     group.DropDownItems.Add("在资源管理器中打开",null,delegate{Browse(m);});
     group.DropDownItems.Add("查看磁盘详情",null,async delegate{
      if(busy||!mounts.Contains(m))return;
      Restore();await Run("正在打开磁盘详情…",()=>Open(m.Part));
     });
     group.DropDownItems.Add("卸载 "+m.Point+" 盘",null,async delegate{await ConfirmEject(m);});
     menu.Items.Add(group);
    }
    menu.Items.Add(new Forms.ToolStripSeparator());
    ejectItem=menu.Items.Add("卸载全部磁盘",null,async delegate{await ConfirmEject(null);});
   }
   menu.Items.Add(new Forms.ToolStripSeparator());
   exitItem=menu.Items.Add("退出 MacPort",null,delegate{ExitApp();});
  }
  for(int i=2;i<menu.Items.Count-2;i++)menu.Items[i].Enabled=list.Length>0&&!busy;
  exitItem.Enabled=!busy;
 }
 async void ExitApp(){
  if(busy||quitting)return;
  if(mounts.Count>0){
   Restore();
   var points=String.Join("、",mounts.Select(m=>m.Point).OrderBy(p=>p));
   if(MessageBox.Show(win,"退出会卸载 "+points+"。请先关闭正在读取的文件，再确认退出。","退出 MacPort",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   await Run("正在卸载…",EjectAll);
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
   if(!first){wake.Set();return;}
   var desktop=new Application();
   var app=new App();app.Init();app.InitTray();
   desktop.SessionEnding+=delegate{app.quitting=true;};
   bool started=false;
   app.win.Loaded+=async delegate{if(started)return;started=true;await app.Run("正在检测设备…",async ()=>{await app.Scan();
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




