using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

static class Lang {
 public static readonly string[] Codes;
 public static readonly string[] Names={"English","简体中文","繁體中文","Español","Français","Deutsch","Português","Русский","日本語","한국어","العربية","हिन्दी"};
 static readonly Dictionary<string,string[]> rows=new Dictionary<string,string[]>();
 static int column=1;
 static Lang(){
  using(var reader=new StreamReader(typeof(Lang).Assembly.GetManifestResourceStream("Languages.txt"))){
   Codes=reader.ReadLine().Split('|').Skip(1).ToArray();
   string line;
   while((line=reader.ReadLine())!=null){
    if(line.Length==0)continue;
    var parts=line.Split('|');
    rows.Add(parts[0],parts);
   }
  }
 }
 public static string Match(string locale){
  var tags=(locale??"").Replace('_','-').ToLowerInvariant().Split('-');
  if(tags[0]=="zh")return tags.Any(t=>t=="hant"||t=="tw"||t=="hk"||t=="mo"||t=="cht")?"zh-TW":"zh-CN";
  return Codes.Contains(tags[0])?tags[0]:"en";
 }
 public static bool RTL{get{return Codes[column-1]=="ar";}}
 public static string Code{get{return Codes[column-1];}}
 public static string T(string key,params object[] args){
  var r=rows[key];
  var value=column<r.Length&&!String.IsNullOrWhiteSpace(r[column])?r[column]:r[1];
  return args.Length==0?value:String.Format(value,args);
 }
 public static string Ltr(string s){return RTL?"\u200E"+s+"\u200E":s;}
 public static void Apply(Window window,string preference){
  string code=Match(preference==""?CultureInfo.CurrentUICulture.Name:preference);
  column=Array.IndexOf(Codes,code)+1;
  ((Grid)window.FindName("Body")).FlowDirection=RTL?FlowDirection.RightToLeft:FlowDirection.LeftToRight;
  window.FontFamily=new FontFamily(code=="zh-CN"?"Microsoft YaHei UI":code=="zh-TW"?"Microsoft JhengHei UI":code=="hi"?"Nirmala UI, Mangal":code=="ja"?"Yu Gothic UI, Meiryo UI":code=="ko"?"Malgun Gothic":"Segoe UI");
  window.Language=System.Windows.Markup.XmlLanguage.GetLanguage(code);
  foreach(var key in rows.Keys)window.Resources["L"+key]=T(key);
  var columns=((GridView)((ListView)window.FindName("Files")).View).Columns;
  columns[0].Header=T("Name");columns[1].Header=T("Type");columns[2].Header=T("Size");
  window.Title="MacPort   ·   "+T("Partitions");
 }
}

partial class App {
 static string T(string key,params object[] args){return Lang.T(key,args);}
 // Keep each Windows identifier and quantity together inside RTL text.
 static System.Windows.Documents.Run Latin(string value){
  return new System.Windows.Documents.Run(value){FlowDirection=FlowDirection.LeftToRight};
 }
 static void Compose(TextBlock block,params object[] parts){
  block.Inlines.Clear();
  foreach(var part in parts)block.Inlines.Add(part as System.Windows.Documents.Run??new System.Windows.Documents.Run((string)part));
 }
#if TEST
 static readonly string PrefPath=VolumeOptions.Root+@"\Interface";
 static readonly string RunPath=VolumeOptions.Root+@"\Run";
#else
 const string PrefPath=@"Software\MacPort\Interface";
 const string RunPath=@"Software\Microsoft\Windows\CurrentVersion\Run";
#endif
 string language="",theme="System";
 bool dark;
 Window dialog;
 Partition filePart;
 readonly DispatcherTimer appearanceTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};
 static string StartupCommand{get{return "\""+typeof(App).Assembly.Location+"\" --tray";}}
 static bool Starts(){
  using(var k=Registry.CurrentUser.OpenSubKey(RunPath))
   return k!=null&&String.Equals(k.GetValue("MacPort") as string,StartupCommand,StringComparison.OrdinalIgnoreCase);
 }
 static void WriteSettings(string code,string mode,bool startup){
  using(var k=Registry.CurrentUser.CreateSubKey(PrefPath)){
   k.SetValue("Language",code);k.SetValue("Theme",mode);
  }
  if(Starts()!=startup)using(var k=Registry.CurrentUser.CreateSubKey(RunPath)){
   if(startup)k.SetValue("MacPort",StartupCommand);
   else k.DeleteValue("MacPort",false);
  }
 }
 static bool SystemDark(){
  try{return Object.Equals(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1),0);}
  catch(Exception){return false;}
 }
 static SolidColorBrush Paint(string color){
  var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+color));b.Freeze();return b;
 }
 const int ImmersiveDarkMode=20,CaptionColor=35,CaptionTextColor=36;
 [DllImport("dwmapi.dll")]
 static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
 int CaptionBrush(string key){
  var color=((SolidColorBrush)win.Resources[key]).Color;
  return color.R|(color.G<<8)|(color.B<<16);
 }
 bool highContrast;
 void UpdateCaption(Window window){
  if(window==null)return;
  var handle=new WindowInteropHelper(window).Handle;
  if(handle==IntPtr.Zero)return;
  // A fractionally sized dialog can expose the native surface at its edge.
  if(window!=win){
   var source=HwndSource.FromHwnd(handle);
   if(source!=null&&source.CompositionTarget!=null)
    source.CompositionTarget.BackgroundColor=((SolidColorBrush)win.Resources["Card"]).Color;
  }
  int mode=dark&&!highContrast?1:0;
  int background=highContrast?-1:CaptionBrush("Canvas");
  int text=highContrast?-1:CaptionBrush("Ink");
  // Unsupported attributes return an HRESULT. Leave the native frame in place.
  DwmSetWindowAttribute(handle,ImmersiveDarkMode,ref mode,sizeof(int));
  int bgResult=DwmSetWindowAttribute(handle,CaptionColor,ref background,sizeof(int));
  int fgResult=DwmSetWindowAttribute(handle,CaptionTextColor,ref text,sizeof(int));
#if TEST
  applied[window]=new[]{bgResult,fgResult,background,text};
#else
  if(bgResult<0||fgResult<0)System.Diagnostics.Debug.WriteLine("Native caption colors unavailable.");
#endif
 }
 void Palette(){
  dark=theme=="Dark"||theme=="System"&&SystemDark();
  highContrast=SystemParameters.HighContrast;
  var colors=new[]{"Canvas F5F7FA 101922","Card FFFFFF 182733","Ink 172E42 EAF3FA","Text 335A70 C4DBE9","Muted 61788B A7C1D4","Soft EEF4F7 223745","Border C8D9E4 3B5668","Warning 8A5C29 F6C382","Tint DBF4ED 164540","Accent 087A71 60E1CA","ErrorBg FFF2F2 4B242C"};
  foreach(var color in colors){
   var p=color.Split(' ');win.Resources[p[0]]=Paint(p[dark?2:1]);
  }
  win.Resources[SystemColors.HighlightBrushKey]=Paint("087A71");
  win.Resources[SystemColors.ControlBrushKey]=win.Resources["Soft"];
  win.Resources[SystemColors.ControlTextBrushKey]=win.Resources["Ink"];
  win.Resources[SystemColors.WindowBrushKey]=win.Resources["Card"];
  win.Resources[SystemColors.WindowTextBrushKey]=win.Resources["Ink"];
  bool error=Label("Status").Foreground==ErrorColor;
  ErrorColor=Paint(dark?"FF979C":"BF202D");
  if(error)Label("Status").Foreground=ErrorColor;
  if(Secret.Tag!=null)Label("PasswordTitle").Foreground=ErrorColor;
  UpdateCaption(win);
  UpdateCaption(dialog);
 }
 void InitAppearance(){
#if TEST
  language="zh-CN";theme="Light";
#else
  try{
   using(var k=Registry.CurrentUser.OpenSubKey(PrefPath)){
    if(k!=null){
     var code=k.GetValue("Language") as string;
     if(Lang.Codes.Contains(code))language=code;
     var mode=k.GetValue("Theme") as string;
     if(mode=="Dark"||mode=="Light")theme=mode;
    }
   }
  }catch(Exception){}
#endif
  win.SourceInitialized+=delegate{UpdateCaption(win);};
  Lang.Apply(win,language);Palette();
  Btn("Settings").Click+=delegate{Settings();};
  appearanceTimer.Tick+=delegate{
   if((theme=="System"&&dark!=SystemDark())||highContrast!=SystemParameters.HighContrast){Palette();RefreshTray();}
  };
  appearanceTimer.Start();
  win.Closed+=delegate{appearanceTimer.Stop();};
 }
 string Counts(){return T("Scanned")+": "+detected.Count+"   ·   "+T("Mounted")+": "+mounts.Count;}
 void ChangeAppearance(string code,string mode){
  language=code;theme=mode;
  Lang.Apply(win,language);Palette();RefreshTray();
  var remember=Remember.IsChecked;var automatic=Automatic.IsChecked;var letter=Letters.SelectedItem;
  if(bridge!=null){
   ShowSession();
   Remember.IsChecked=remember;Automatic.IsChecked=automatic;
   if(letter!=null&&Letters.Items.Contains(letter))Letters.SelectedItem=letter;
   if(Secret.Tag!=null)Label("Status").Text=T("Wrong");
  }else if(vol!=null){
   Label("Title").Text=filePart.Name;
   FileDetails();
   Files.Items.Refresh();Label("Status").Text=T("Items")+": "+Files.Items.Count;
  }else{
   Label("Title").Text=T("Browser");Label("Details").Text=T("Intro");
   Label("Prompt").Text=T(detected.Count+mounts.Count==0?"Connect":"Select");
   Label("Status").Text=Counts();
  }
  UpdateSidebar();
 }
 Window NewDialog(string title){
  return new Window{Title=title,Owner=win,Icon=win.Icon,WindowStartupLocation=win.IsVisible?WindowStartupLocation.CenterOwner:WindowStartupLocation.CenterScreen,
   ResizeMode=ResizeMode.NoResize,SizeToContent=SizeToContent.WidthAndHeight,
   UseLayoutRounding=true,SnapsToDevicePixels=true,
   FontFamily=win.FontFamily,FontSize=14,
   ShowInTaskbar=!win.IsVisible,Resources=win.Resources};
 }
 void Modal(Window box){
  var content=(FrameworkElement)box.Content;
  box.Content=null;
  content.FlowDirection=Get<Grid>("Body").FlowDirection;
  box.SetResourceReference(Window.BackgroundProperty,"Card");
  box.SetResourceReference(Window.ForegroundProperty,"Ink");
  box.Content=new Border{FlowDirection=FlowDirection.LeftToRight,Child=content};
  box.SourceInitialized+=delegate{UpdateCaption(box);};
  dialog=box;
#if TEST
  box.WindowStartupLocation=WindowStartupLocation.Manual;
  box.Left=-25000;box.Top=-25000;box.ShowInTaskbar=false;
  box.Loaded+=delegate{box.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,new Action(()=>testDialog(box)));};
#endif
  try{box.ShowDialog();}finally{dialog=null;}
 }
#if TEST
 readonly Dictionary<Window,int[]> applied=new Dictionary<Window,int[]>();
 [DllImport("user32.dll")]
 static extern bool GetClientRect(IntPtr handle,[Out] int[] rect);
 void CheckDialogEdges(Window box){
  var source=(HwndSource)PresentationSource.FromVisual(box);
  var target=source.CompositionTarget;
  var view=(FrameworkElement)box.Content;
  view.UpdateLayout();
  var size=target.TransformToDevice.Transform(new Vector(view.ActualWidth,view.ActualHeight));
  var rect=new int[4];
  if(!GetClientRect(source.Handle,rect))throw new Exception("Missing dialog bounds");
  File.AppendAllText("build/tests/captions.log",box.Title+" scale="+target.TransformToDevice.M11+
   " content="+size+" client="+rect[2]+"x"+rect[3]+Environment.NewLine);
  if(Math.Abs(size.X-rect[2])>0.01||Math.Abs(size.Y-rect[3])>0.01||
     target.BackgroundColor!=((SolidColorBrush)box.Background).Color)
   throw new Exception("Dialog edge mismatch "+box.Title);
 }
 void CheckCaption(Window window){
  if(window!=win)CheckDialogEdges(window);
  if(highContrast)return;
  var values=applied[window];
  File.AppendAllText("build/tests/captions.log",IntPtr.Size*8+" "+window.Title+" "+String.Join(",",values)+Environment.NewLine);
  int build=Convert.ToInt32(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion","CurrentBuildNumber","0"));
  if((build>=22000&&values.Take(2).Any(v=>v<0))||values[2]!=CaptionBrush("Canvas")||values[3]!=CaptionBrush("Ink"))
   throw new Exception("Caption mismatch "+window.Title);
 }
 Action<Window> testDialog;
 void Snapshot(FrameworkElement view,string path){
  view.UpdateLayout();
  var image=new System.Windows.Media.Imaging.RenderTargetBitmap((int)view.ActualWidth,(int)view.ActualHeight,96,96,PixelFormats.Pbgra32);
  image.Render(view);
  var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
  encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));
  using(var file=File.Create("build/tests/"+path+".png"))encoder.Save(file);
 }
 void CheckTrayLanguage(){
  var items=tray.ContextMenuStrip.Items;
  var list=mounts.OrderBy(m=>m.Point).ToArray();
  if((menu.RightToLeft==Forms.RightToLeft.Yes)!=Lang.RTL||items[0].Text!=T("Show")||
     items[items.Count-3].Text!=T("Settings")||items[items.Count-2].Text!=T("About")||
     items[items.Count-1].Text!=T("Exit")||tray.BalloonTipTitle!=T("Background")||
     tray.BalloonTipText!=T("TrayHint")||!tray.Text.Contains(T(list.Length==0?"Idle":"Mounted")))
   throw new Exception("Tray locale "+Lang.Code+" "+tray.Text);
  if(list.Length<2){
   if(items[2].Text!=(list.Length==0?T("Browse"):T("OpenDrive",Lang.Ltr(list[0].Point)))||
      items[3].Text!=(list.Length==0?T("Eject"):T("EjectDrive",Lang.Ltr(list[0].Point))))
    throw new Exception("Tray drive locale "+Lang.Code);
   return;
  }
  if(ejectItem.Text!=T("All"))throw new Exception("Tray unmount all "+Lang.Code);
  for(int i=0;i<list.Length;i++){
   var group=(Forms.ToolStripMenuItem)items[i+2];
   if(group.DropDown.RightToLeft!=menu.RightToLeft||group.DropDownItems[0].Text!=T("Browse")||
      group.DropDownItems[1].Text!=T("Details")||group.DropDownItems[2].Text!=T("EjectDrive",Lang.Ltr(list[i].Point)))
    throw new Exception("Tray submenu "+Lang.Code);
  }
 }
 void CheckLanguages(){
  if(Lang.Match("zh-HK")!="zh-TW"||Lang.Match("zh-SG")!="zh-CN"||Lang.Match("ar-EG")!="ar"||Lang.Match("sv-SE")!="en"||Lang.Match("pt-BR")!="pt")throw new Exception("Locale mapping");
  var original=point;
  var body=Get<Grid>("Body");
  foreach(var code in Lang.Codes){
   ChangeAppearance(code,"Dark");
   CheckTrayLanguage();
   CheckCaption(win);
   body.UpdateLayout();
   if(Lang.Code!=code||!dark||body.FlowDirection!=(code=="ar"?FlowDirection.RightToLeft:FlowDirection.LeftToRight)||
      Btn("Browse").Content.ToString()!=T("Browse")||!Directory.Exists(original+"\\")||point!=original)
    throw new Exception("Locale "+code);
   var root=(FrameworkElement)win.Content;
   var side=Btn("Scan").TranslatePoint(new Point(Btn("Scan").ActualWidth/2,0),root).X;
   if((side>root.ActualWidth/2)!=(code=="ar"))throw new Exception("Sidebar direction "+code);
   if(code=="en"||code=="ar"||code=="hi")Snapshot((FrameworkElement)win.Content,code+"-dark");
  }
  ChangeAppearance("zh-CN","Light");
  CheckCaption(win);
  Exception error=null;
  testDialog=box=>{
   try{CheckCaption(box);Snapshot((FrameworkElement)box.Content,"about-zh");}
   catch(Exception ex){error=ex;}finally{box.Close();}
  };
  Btn("About").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if(error!=null)throw error;
  testDialog=box=>{
   try{
    CheckCaption(box);
    var panel=(StackPanel)((Border)box.Content).Child;
    Snapshot((FrameworkElement)box.Content,"settings-zh");
    var lists=panel.Children.OfType<ComboBox>().ToArray();
    lists[0].SelectedIndex=Array.IndexOf(Lang.Codes,"ar")+1;
    lists[1].SelectedIndex=2;
    panel.Children.OfType<CheckBox>().Single().IsChecked=true;
    panel.Children.OfType<StackPanel>().Single().Children.OfType<Button>().Single(b=>b.IsDefault).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   }catch(Exception ex){error=ex;box.Close();}
  };
  menu.Items[menu.Items.Count-3].PerformClick();
  if(error!=null)throw error;
  CheckTrayLanguage();
  if(!Starts()||!dark||!Lang.RTL)throw new Exception("Settings save");
  testDialog=box=>{
   try{CheckCaption(box);Snapshot((FrameworkElement)box.Content,box.Title==T("Settings")?"settings-ar":"about-ar");}
   catch(Exception ex){error=ex;}finally{box.Close();}
  };
  Btn("Settings").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  menu.Items[menu.Items.Count-2].PerformClick();
  if(error!=null)throw error;
  WriteSettings("","System",false);
  if(Starts())throw new Exception("Startup removal");
  ChangeAppearance("zh-CN","Light");
 }
#endif
 void Settings(){
  if(dialog!=null){dialog.Activate();return;}
  if(busy||quitting)return;
  var box=NewDialog(T("Settings"));
  var panel=new StackPanel{Width=370,Margin=new Thickness(26,21,26,22)};
  var title=new TextBlock{Text=T("Settings"),FontSize=23,FontWeight=FontWeights.Bold};
  panel.Children.Add(title);
  Func<string,string[],int,ComboBox> picker=(label,values,index)=>{
   var name=new TextBlock{Text=T(label),Margin=new Thickness(0,17,0,6),FontWeight=FontWeights.SemiBold};
   panel.Children.Add(name);
   var list=new ComboBox{ItemsSource=values,SelectedIndex=index,Height=40,Style=(Style)win.FindResource("DrivePicker"),FontFamily=win.FontFamily,FontSize=14};
   System.Windows.Automation.AutomationProperties.SetLabeledBy(list,name);
   panel.Children.Add(list);return list;
  };
  var languages=picker("Language",new[]{T("System")}.Concat(Lang.Names).ToArray(),Array.IndexOf(Lang.Codes,language)+1);
  var modes=new[]{"System","Light","Dark"};
  var themes=picker("Theme",new[]{T("Follow"),T("Light"),T("Dark")},Array.IndexOf(modes,theme));
  var start=new CheckBox{Content=new TextBlock{Text=T("Startup"),TextWrapping=TextWrapping.Wrap,MaxWidth=312},Margin=new Thickness(0,20,0,20)};
  try{start.IsChecked=Starts();}catch(Exception){start.IsEnabled=false;}
  panel.Children.Add(start);
  var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
  var cancel=new Button{Content=T("Cancel"),IsCancel=true,Background=(Brush)win.Resources["Soft"],MinWidth=95};
  var save=new Button{Content=T("Save"),IsDefault=true,Background=Paint("087A71"),Foreground=Brushes.White,MinWidth=95,Margin=new Thickness(10,0,0,0)};
  buttons.Children.Add(cancel);buttons.Children.Add(save);panel.Children.Add(buttons);box.Content=panel;
  save.Click+=delegate{
   string code=languages.SelectedIndex<=0?"":Lang.Codes[languages.SelectedIndex-1];
   string mode=modes[themes.SelectedIndex];
   try{WriteSettings(code,mode,start.IsChecked==true);}
   catch(Exception){MessageBox.Show(box,T("SaveError"),T("Settings"));return;}
   box.Close();ChangeAppearance(code,mode);
  };
  Modal(box);
 }
}
