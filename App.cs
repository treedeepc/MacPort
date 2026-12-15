using System;
using System.IO;
using System.Linq;
using System.Management;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using Microsoft.Win32;
using System.Windows.Media.Imaging;

class Partition {
 public string Path,Name,Id;
 public long Start,Length;
 public static string Format(string type){
  return type=="7C3457EF-0000-11AA-AA11-00306543ECAC"?"APFS":type=="48465300-0000-11AA-AA11-00306543ECAC"?"HFS+":null;
 }
 public static List<Partition> Scan(){
  if(Environment.OSVersion.Version<new Version(6,2))return LegacyLayout.Scan();
  var list=new List<Partition>();
  const string scope=@"\\.\root\Microsoft\Windows\Storage";
  using(var disks=new ManagementObjectSearcher(scope,"SELECT * FROM MSFT_Disk"))
  foreach(ManagementObject disk in disks.Get()){
   if(!false.Equals(disk["IsBoot"])||!false.Equals(disk["IsSystem"])||!false.Equals(disk["IsOffline"]))continue;
   uint n=(uint)disk["Number"];
   using(var parts=new ManagementObjectSearcher(scope,"SELECT * FROM MSFT_Partition"))
   foreach(ManagementObject p in parts.Get()){
    if(!n.Equals(p["DiskNumber"]))continue;
    string type=Convert.ToString(p["GptType"]).Trim('{','}').ToUpperInvariant();
    string fs=Format(type);
    if(fs==null)continue;
    list.Add(new Partition{Path=@"\\.\PhysicalDrive"+n,Id=disk["UniqueId"]+"|"+p["Guid"],Start=Convert.ToInt64(p["Offset"]),Length=Convert.ToInt64(p["Size"]),Name=fs+"   ·   磁盘 "+n+" / 分区 "+p["PartitionNumber"]});
   }
  }
  return list;
 }
}
partial class App {
 Window win; Volume vol; string folder="";
 T Get<T>(string key) where T:class{return win.FindName(key) as T;}
 Button Btn(string key){return Get<Button>(key);}
 TextBlock Label(string key){return Get<TextBlock>(key);}
 ListView Files{get{return Get<ListView>("Files");}}
 bool busy;
 static readonly SolidColorBrush ErrorColor=new SolidColorBrush(Color.FromRgb(191,32,45));
 void ClearError(){
  if(Secret.Tag!=null){
   Secret.Tag=null;
   Label("PasswordTitle").ClearValue(TextBlock.ForegroundProperty);
  }
  var status=Label("Status");
  if(status.Foreground==ErrorColor){
   status.Foreground=new SolidColorBrush(Color.FromRgb(51,90,112));
   status.FontWeight=FontWeights.Normal;
   status.Text="请输入密码后点击「解锁并挂载」。";
  }
 }
 async Task Run(string message,Func<Task> action){
  if(busy)return;
  ClearError();busy=true;RefreshTray();((UIElement)win.Content).IsEnabled=false;Label("Status").Text=message;
  try{await action();}
  catch(Exception ex){
   if(ex is PasswordError){Secret.Tag="Error";Label("PasswordTitle").Foreground=ErrorColor;}
   Label("Status").Foreground=ErrorColor;Label("Status").FontWeight=FontWeights.SemiBold;
   Label("Status").Text="操作失败 · "+(ex is DllNotFoundException?"缺少读取组件，请重新安装 MacPort。":ex is System.ComponentModel.Win32Exception && ((System.ComponentModel.Win32Exception)ex).NativeErrorCode==5?"访问被拒绝。读取真实硬盘时，请右键以管理员身份运行。":ex.Message);}
  finally{busy=false;RefreshTray();((UIElement)win.Content).IsEnabled=true;if(Secret.Tag!=null&&win.IsVisible)Secret.Focus();}
 }
 sealed class Session {
  public Bridge Source;
  public MacDrive Drive;
  public Partition Part;
  public string Point;
  public VolumeOptions Options;
  public void Drop(){
   if(Drive!=null){Drive.Dispose();Drive=null;}
   if(Source!=null){Source.Dispose();Source=null;}
  }
  public void Attach(){
   var next=new MacDrive(Source);
   try{next.Mount(Point);Drive=next;}catch{next.Dispose();throw;}
  }
 }
 readonly List<Session> mounts=new List<Session>();
 Session selected=new Session();
 Bridge bridge{get{return selected.Source;}}
 MacDrive drive{get{return selected.Drive;}}
 Partition current{get{return selected.Part;}}
 string point{get{return selected.Point;}}
 VolumeOptions options{get{return selected.Options;}set{selected.Options=value;}}
 Session FindMount(Partition p){
  return mounts.FirstOrDefault(m=>p.Id!=null?m.Part.Id==p.Id:
   m.Part.Id==null&&p.Start==m.Part.Start&&String.Equals(p.Path,m.Part.Path,StringComparison.OrdinalIgnoreCase));
 }
 List<string> Available(){
  return FreeLetters(Environment.GetLogicalDrives()).Except(mounts.Select(m=>m.Point)).ToList();
 }
 PasswordBox Secret{get{return Get<PasswordBox>("Secret");}}
 ComboBox Letters{get{return Get<ComboBox>("Letter");}}
 static List<string> FreeLetters(string[] drives){
  return "DEFGHIJKLMNOPQRSTUVWXYZ".Select(x=>x+":").Where(x=>!drives.Contains(x+"\\",StringComparer.OrdinalIgnoreCase)).ToList();
 }
 async Task<Session> Connect(Partition part){
  var session=new Bridge();
  try{
   await Task.Run(()=>{
#if TEST
    if(part.Id!=null&&part.Id.StartsWith("Fixture|")&&part.Path==Path.GetFullPath("tests/sample.apfs")){
     session.Start(part.Path,part.Start,part.Length);return;
    }
#endif
    if(part.Id!=null&&!Partition.Scan().Any(x=>x.Id==part.Id&&x.Path==part.Path&&x.Length==part.Length&&x.Start==part.Start))throw new IOException("分区已变更，请重新检测");
    session.Start(part.Path,part.Start,part.Length,part.Id==null?null:part);
   });
   return new Session{Source=session,Part=part,Options=Eligible(part)&&session.VolumeId!=Guid.Empty?new VolumeOptions(part.Id,session.VolumeId):null};
  }catch{session.Dispose();throw;}
 }
 async Task Prepare(Partition part){
  selected=FindMount(part)??await Connect(part);
  if(part.Id!=null)attempted.Add(part.Id);
  ShowSession();
 }
 void ShowSession(){
  var part=current;
  Get<StackPanel>("MountActions").Visibility=Visibility.Visible;
  Label("Title").Text=bridge.Name;Label("Details").Text=part.Name+"    /    APFS    /    "+Entry.Format(part.Length);
  Get<StackPanel>("Empty").Visibility=Visibility.Collapsed;
  Get<StackPanel>("MountPanel").Visibility=Visibility.Visible;
  Get<StackPanel>("Controls").Visibility=Visibility.Visible;
  Get<StackPanel>("Mounted").Visibility=Visibility.Collapsed;
  Get<StackPanel>("UnlockPanel").Visibility=bridge.Locked?Visibility.Visible:Visibility.Collapsed;
  Label("State").Text="尚未挂载";Label("Encryption").Text=bridge.Locked?"已加密  ·  需要解锁":"未加密";
  Label("Capacity").Text="已分配 "+Entry.Format(bridge.Allocated)+"    /    容器容量 "+Entry.Format(bridge.Capacity);
  Get<ProgressBar>("Space").Value=100.0*bridge.Allocated/bridge.Capacity;
  if(drive!=null){ShowMounted();return;}
  var free=Available();
  Letters.ItemsSource=free;Letters.SelectedIndex=0;
  Btn("Mount").Content=bridge.Locked?"解锁并挂载":"只读挂载";
  RefreshOptions();
  Label("Status").Text=options==null?"请选择一个可用盘符。":options.Auto?"已开启自动挂载，Windows 仍可能请求设备访问权限。":"成功挂载后保存所选设置。自动挂载仅在 MacPort 运行时生效。";
 }
 async Task Mount(){
  if(drive!=null||FindMount(current)!=null)throw new IOException("此分区已挂载。");
  selected.Point=Letters.SelectedItem as string;
  if(point==null||!Available().Contains(point)){
   Letters.ItemsSource=Available();Letters.SelectedIndex=0;
   throw new IOException("请选择可用盘符");
  }
  var pass=PasswordBytes(Secret);
  bool fromSaved=bridge.Locked&&pass.Length==0&&options!=null&&options.Saved;
  byte[] encrypted=null;
  bool remember=options!=null&&bridge.Locked&&Remember.IsChecked==true;
  bool auto=options!=null&&Automatic.IsChecked==true;
  bool started=false,unlocked=false;
  Exception failure=null;
  try{
   if(fromSaved)pass=options.Read();
   if(bridge.Locked&&pass.Length==0)throw new PasswordError("请输入 APFS 密码。");
   if(remember)encrypted=options.Seal(pass);
   started=true;
   await Task.Run(()=>{
    bridge.Unlock(pass);unlocked=true;
    selected.Attach();
   });
  }catch(System.Security.Cryptography.CryptographicException){
   throw new PasswordError("无法读取本机凭据，请点击「清除保存密码」后重新输入。");
  }catch(Exception ex){failure=ex;}
  finally{Array.Clear(pass,0,pass.Length);}
  if(failure!=null){
   if(failure is PasswordError&&fromSaved)throw new PasswordError("已保存的密码无法解锁此卷，请重新输入或点击「清除保存密码」。");
   if(!started||failure is PasswordError)throw failure;

   await Release();
   if(fromSaved&&!unlocked)throw new IOException("已停止自动尝试。请重新选择分区，输入密码或点击「清除保存密码」。");
   throw new IOException("挂载失败，请重新选择分区并核对密码、盘符。"+failure.Message);
  }
  mounts.Add(selected);
  ShowMounted();
  if(options!=null){
   try{options.Save(auto,point,encrypted);}
   catch(Exception){Label("Status").Text="已挂载，但未能保存密码或自动挂载设置。";}
   RefreshOptions();
  }
 }
 void ShowMounted(){
  Label("State").Text=point+"   已挂载";
  Label("Encryption").Text=bridge.Locked?"已解锁  ·  只读":"只读";
  Get<StackPanel>("Controls").Visibility=Visibility.Collapsed;
  Get<StackPanel>("MountActions").Visibility=Visibility.Collapsed;
  Get<StackPanel>("Mounted").Visibility=Visibility.Visible;
  UpdateSidebar();
  RefreshOptions();
  Label("Status").Text="关闭窗口后继续在托盘运行。拔盘前请先卸载盘符。";
 }
 // Changing the detail page only disposes unmounted readers.
 async Task Release(){
  var previous=selected;selected=new Session();
  Secret.Clear();Get<StackPanel>("MountPanel").Visibility=Visibility.Collapsed;
  if(previous.Source!=null&&!mounts.Contains(previous))await Task.Run(()=>previous.Drop());
  var old=vol;vol=null;Files.ItemsSource=null;
  Get<DockPanel>("Browser").Visibility=Visibility.Collapsed;Get<StackPanel>("Empty").Visibility=Visibility.Visible;
  Label("Title").Text="文件浏览";Label("Details").Text="从 Mac 移动硬盘复制文件到 Windows";
  if(old!=null)await Task.Run(()=>old.Dispose());
 }
 async Task Eject(Session m){
  if(!mounts.Contains(m))return;
  if(!m.Drive.PrepareUpgrade())throw new IOException(m.Point+" 仍有文件打开，请关闭后重试。");
  try{await Task.Run(()=>m.Drop());}
  catch{
   if(m.Drive!=null){m.Drive.CancelUpgrade();throw;}
  }
  mounts.Remove(m);
  if(m==selected){selected=new Session();await Release();}
  UpdateSidebar();
  RefreshLetters();
  Label("Status").Text="已卸载 "+m.Point+"   ·   还有 "+mounts.Count+" 个挂载盘符";
 }
 void RefreshLetters(){
  if(bridge==null||drive!=null)return;
  var letter=Letters.SelectedItem;Letters.ItemsSource=Available();
  if(Letters.Items.Contains(letter))Letters.SelectedItem=letter;else Letters.SelectedIndex=0;
 }
 async Task EjectAll(){
  var targets=mounts.ToArray();
  try{
   foreach(var m in targets)if(!m.Drive.PrepareUpgrade())throw new IOException(m.Point+" 仍有文件打开，请关闭后重试。");
   foreach(var m in targets)await Eject(m);
   Label("Status").Text="已卸载全部 MacPort 盘符。";
  }finally{foreach(var m in mounts)m.Drive.CancelUpgrade();}
 }
 async Task Scan(){
  await Release();
  RenderDevices(await Task.Run(()=>Partition.Scan()));
 }
 void RenderDevices(List<Partition> parts){
  detected=parts;
  attempted.RemoveWhere(id=>!parts.Any(p=>p.Id==id));
  UpdateSidebar();
  Label("Prompt").Text=parts.Count==0&&mounts.Count==0?"连接 Mac 移动硬盘":"选择左侧的分区";
  Label("Status").Text="检测到 "+parts.Count+" 个支持的分区   ·   已挂载 "+mounts.Count+" 个盘符";
 }
 void UpdateSidebar(){
  var panel=Get<StackPanel>("Devices");panel.Children.Clear();
  var parts=mounts.OrderBy(m=>m.Point).Select(m=>m.Part).Concat(detected.Where(p=>FindMount(p)==null)).ToList();
  if(parts.Count==0)panel.Children.Add(new TextBlock{Text="未检测到支持的分区",Foreground=Brushes.LightSteelBlue,FontSize=13});
  foreach(var part in parts){
   var m=FindMount(part);
   var text=m==null?part.Name+"\n"+Entry.Format(part.Length):m.Point+"   "+m.Source.Name+"\n已挂载   ·   "+Entry.Format(part.Length);
   var b=new Button{Content=text,Template=(ControlTemplate)win.FindResource("PartitionButton"),Tag=m==null?null:"Mounted",
    ToolTip=m==null?part.Name:m.Point+"   "+m.Source.Name+"\n"+part.Name,FontSize=13,Margin=new Thickness(0,3,0,4),
    Background=new SolidColorBrush(m==selected?Color.FromRgb(9,111,106):Color.FromRgb(32,73,92)),Foreground=Brushes.White};
   b.Click+=async delegate{await Run("正在读取分区…",()=>Open(part));};panel.Children.Add(b);
  }
 }
 async Task Open(Partition part){
  await Release();
  UpdateSidebar();
  if(part.Name.StartsWith("APFS")||part.Path.EndsWith(".apfs",StringComparison.OrdinalIgnoreCase)){await Prepare(part);return;}
  var next=new Volume();
  await Task.Run(()=>{
   try{
    if(part.Id!=null && !Partition.Scan().Any(x=>x.Id==part.Id&&x.Path==part.Path&&x.Length==part.Length&&x.Start==part.Start))throw new IOException("设备已变化，请重新检测");
    next.Load(part.Path,part.Start,part.Length);
   }catch{next.Dispose();throw;}
  });
  vol=next;
  Label("Title").Text=part.Name;
  Label("Details").Text=(vol.Format=="HFS"?"HFS+":vol.Format)+"    /    "+Entry.Format(part.Length)+"    /    "+vol.Items.Count+" 项";
  Get<StackPanel>("Empty").Visibility=Visibility.Collapsed;Get<DockPanel>("Browser").Visibility=Visibility.Visible;
  Show("");
 }
 static string Parent(string name){int i=name.LastIndexOf('\\');return i<0?"":name.Substring(0,i);}
 void Show(string dir){
  folder=dir;Label("Location").Text="/"+dir.Replace('\\','/');Btn("Up").IsEnabled=dir!="";
  var entries=vol.Items.Where(x=>Parent(x.Full)==dir).OrderByDescending(x=>x.Dir).ThenBy(x=>x.Name).ToList();
  Files.ItemsSource=entries;Btn("Export").IsEnabled=false;
  Label("Status").Text=entries.Count==0?"此目录没有可显示的项目":entries.Count+" 项   ·   双击文件夹打开，选中文件后复制到电脑";
 }
 async Task Export(){
  var e=Files.SelectedItem as Entry;if(e==null||e.Dir)return;
  string name=String.Concat(e.Name.Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'_':c)).TrimEnd(' ','.');
  var dialog=new SaveFileDialog{FileName=name,Title="复制到 Windows · 请使用新文件名",OverwritePrompt=false,AddExtension=false};
  if(dialog.ShowDialog(win)!=true)return;
  await Run("正在复制，请保持硬盘连接…",async ()=>{
   if(File.Exists(dialog.FileName))throw new IOException("文件已存在，请换一个文件名。");
   await Task.Run(()=>vol.Copy(e,dialog.FileName));Label("Status").Text="已复制到 "+dialog.FileName;
  });
 }
 async Task Image(string path){
  await Open(new Partition{Path=Path.GetFullPath(path),Length=new FileInfo(path).Length,Name=Path.GetFileName(path)});
 }
 void Init(){
  using(var s=typeof(App).Assembly.GetManifestResourceStream("Main.xaml"))win=(Window)XamlReader.Load(s);
  using(var icon=typeof(App).Assembly.GetManifestResourceStream("MacPort.ico")){
   var frames=new IconBitmapDecoder(icon,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames;
   win.Icon=frames.OrderByDescending(f=>f.PixelWidth).First();
   Get<System.Windows.Controls.Image>("BrandIcon").Source=win.Icon;
  }
  Secret.PasswordChanged+=delegate{if(Secret.Tag!=null)ClearError();RefreshPasswordMask();};
  if(!Environment.Is64BitProcess)Btn("About").Content=Btn("About").Content.ToString().Replace("x64","x86");
  InitOptions();
  Btn("About").Click+=delegate{
   var box=new Window{Title="关于 MacPort",Owner=win,Icon=win.Icon,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,SizeToContent=SizeToContent.WidthAndHeight,FontFamily=win.FontFamily,Background=Brushes.White,Foreground=win.Foreground};
   var panel=new StackPanel{Margin=new Thickness(28,22,28,22)};
   panel.Children.Add(new TextBlock{Text="MacPort",FontSize=23,FontWeight=FontWeights.Bold});
   panel.Children.Add(new TextBlock{Text="TreeDeep   ·   "+Btn("About").Content.ToString(),Margin=new Thickness(0,4,0,18)});
   panel.Children.Add(new Separator());
   panel.Children.Add(new TextBlock{Text="WinFsp - Windows File System Proxy, Copyright (C) Bill Zissimopoulos",Margin=new Thickness(0,16,0,6)});
   var link=new System.Windows.Documents.Hyperlink(new System.Windows.Documents.Run("https://github.com/winfsp/winfsp"));
   link.Click+=delegate{System.Diagnostics.Process.Start("https://github.com/winfsp/winfsp");};
   var line=new TextBlock();line.Inlines.Add(link);panel.Children.Add(line);
   var close=new Button{Content="关闭",IsCancel=true,IsDefault=true,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,24,0,0),Padding=new Thickness(22,6,22,6)};
   close.Click+=delegate{box.Close();};panel.Children.Add(close);
   box.Content=panel;box.ShowDialog();
  };

  Btn("Scan").Click+=async delegate{await Run("正在检测设备…",Scan);};
  Btn("Image").Click+=async delegate{
   var d=new OpenFileDialog{Filter="分区镜像|*.img;*.hfs;*.hfsx;*.apfs;*.raw;*.bin|所有文件|*.*"};
   if(d.ShowDialog(win)==true)await Run("正在读取目录…",()=>Image(d.FileName));
  };
  Files.SelectionChanged+=delegate{var e=Files.SelectedItem as Entry;Btn("Export").IsEnabled=e!=null&&!e.Dir;};
  Files.MouseDoubleClick+=delegate{var e=Files.SelectedItem as Entry;if(e!=null&&e.Dir)Show(e.Full);};
  Btn("Up").Click+=delegate{Show(Parent(folder));};
  Btn("Export").Click+=async delegate{await Export();};
  Btn("Mount").Click+=async delegate{await Run("正在打开卷，请保持连接…",Mount);};
  Btn("Eject").Click+=async delegate{await Run("正在卸载…",()=>Eject(selected));};
  Btn("Browse").Click+=delegate{Browse(selected);};
  win.Closed+=delegate{
   foreach(var m in mounts.Concat(new[]{selected}).Distinct())try{m.Drop();}catch(Exception){}
   if(vol!=null)Task.Run(()=>vol.Dispose()).Wait();
  };
 }
 [STAThread] static void Main(string[] args){
  if(args.Length==3&&args[0]=="--device"){DiskPipe.Serve(args[1],args[2]);return;}
#if TEST
  var app=new App();app.Init();
  if(args.Length==1&&(args[0]=="--tray-test"||args[0]=="--upgrade-test"||args[0]=="--legacy-test")){
   var desktop=new Application();
   app.win.WindowStartupLocation=WindowStartupLocation.Manual;
   app.win.Left=-25000;app.win.Top=-25000;app.win.ShowActivated=false;app.win.ShowInTaskbar=false;
   app.hinted=true;app.InitTray();
   desktop.SessionEnding+=delegate{app.quitting=true;};
   app.win.Loaded+=async delegate{
    try{
     await app.Image("tests/sample.apfs");
     await app.CheckPreferences();
     if(app.Letters.Items.Count==0)throw new Exception("no free test drive");
     app.Letters.SelectedIndex=app.Letters.Items.Count-1;
     await app.Mount();app.RefreshTray();
     if(!app.tray.Visible||!app.ejectItem.Enabled)throw new Exception("tray not active");
     app.win.Close();
     if(app.win.IsVisible||new DriveInfo(app.point).VolumeLabel!="Studio")throw new Exception("close did not retain mount");
     if(args[0]!="--tray-test"){
      await app.AddTestImage();
      if(args[0]=="--legacy-test")((System.Windows.Interop.HwndSource)PresentationSource.FromVisual(app.win)).RemoveHook(app.UpgradeRequest);
      File.WriteAllLines(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ready.txt"),app.mounts.Select(m=>m.Point));
      return;
     }
     var click=typeof(System.Windows.Forms.NotifyIcon).GetMethod("OnMouseClick",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
     click.Invoke(app.tray,new object[]{new System.Windows.Forms.MouseEventArgs(System.Windows.Forms.MouseButtons.Right,1,0,0,0)});
     if(app.win.IsVisible)throw new Exception("Right click restored window");
     click.Invoke(app.tray,new object[]{new System.Windows.Forms.MouseEventArgs(System.Windows.Forms.MouseButtons.Left,1,0,0,0)});
     if(!app.win.IsVisible)throw new Exception("restore failed");
     app.win.WindowState=WindowState.Minimized;
     if(app.win.IsVisible||!Directory.Exists(app.point+"\\"))throw new Exception("minimize failed");
     app.menu.Items[0].PerformClick();
     if(!app.win.IsVisible||app.win.WindowState==WindowState.Minimized)throw new Exception("Tray menu restore failed");
     await app.CheckMultiple();
     app.win.Close();app.exitItem.PerformClick();
     if(app.tray!=null)throw new Exception("tray still active");
    }catch(Exception e){
     File.WriteAllText("tests/tray-error.txt",e.ToString());Environment.ExitCode=1;
     app.quitting=true;app.win.Close();
    }
   };
   desktop.Run(app.win);return;
  }
  if(args.Length==1 && args[0]=="--check"){
   app.win.Dispatcher.InvokeAsync(async ()=>{await app.Scan();
   await app.Image("tests/files.hfs");
   app.Show("Studio");
   if(app.Files.Items.Count!=1)throw new Exception("Directory test");
   app.Files.SelectedIndex=0;
   var body=(FrameworkElement)app.win.Content;
   body.Measure(new Size(1024,650));body.Arrange(new Rect(0,0,1024,650));body.UpdateLayout();
   var bmp=new RenderTargetBitmap(1024,650,96,96,PixelFormats.Pbgra32);bmp.Render(body);
   var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
   using(var f=File.Create("tests/preview.png"))png.Save(f);
   var free=FreeLetters(new[]{"E:\\","m:\\","Z:\\"});
   if(String.Join("",free)!="D:F:G:H:I:J:K:L:N:O:P:Q:R:S:T:U:V:W:X:Y:")throw new Exception("Drive order");
   var picker=app.Letters;
   picker.ItemsSource=free;picker.SelectedIndex=0;
   app.Get<DockPanel>("Browser").Visibility=Visibility.Collapsed;
   app.Get<StackPanel>("MountPanel").Visibility=Visibility.Visible;
   body.UpdateLayout();
   if(picker.Template.FindName("Arrow",picker)==null)throw new Exception("Arrow");
   var button=new RenderTargetBitmap(112,48,96,96,PixelFormats.Pbgra32);button.Render(picker);
   var preview=new PngBitmapEncoder();preview.Frames.Add(BitmapFrame.Create(button));
   using(var f=File.Create("tests/letter.png"))preview.Save(f);
   var popup=(System.Windows.Controls.Primitives.Popup)picker.Template.FindName("PART_Popup",picker);
   var panel=(FrameworkElement)popup.Child;
   panel.Measure(new Size(112,300));panel.Arrange(new Rect(0,0,112,276));panel.UpdateLayout();
   var menu=new RenderTargetBitmap(112,276,96,96,PixelFormats.Pbgra32);menu.Render(panel);
   var shot=new PngBitmapEncoder();shot.Frames.Add(BitmapFrame.Create(menu));
   using(var f=File.Create("tests/menu.png"))shot.Save(f);
   await app.Release();app.win.Dispatcher.InvokeShutdown();});System.Windows.Threading.Dispatcher.Run();return;
  }
#endif
  RunDesktop(args);
 }
}










