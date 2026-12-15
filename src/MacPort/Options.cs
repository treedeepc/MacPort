using System;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Win32;

sealed class VolumeOptions {
#if TEST
 internal static readonly string Root=@"Software\MacPort\Tests\"+Guid.NewGuid().ToString("N");
#else
 internal const string Root=@"Software\MacPort\Volumes";
#endif
 readonly string key;
 readonly Guid uuid;
 public bool Auto;
 public string Letter="";
 public byte[] Cipher;
 public bool Saved {get{return Cipher!=null&&Cipher.Length>0;}}
 public static string Key(string id){
  using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(id))).Replace("-","");
 }
 static string[] Record(string id){
  using(var k=Registry.CurrentUser.OpenSubKey(Root)){
   var s=k==null?null:k.GetValue(Key(id)) as string;
   return s==null?new string[0]:s.Split('|');
  }
 }
 public static bool Enabled(string id){
  var record=Record(id);
  return record.Length==4&&record[1]=="1";
 }
 public static bool Any(){
  using(var k=Registry.CurrentUser.OpenSubKey(Root)){
   return k!=null&&k.GetValueNames().Any(n=>((k.GetValue(n) as string)??"").Contains("|1|"));
  }
 }
 public VolumeOptions(string id,Guid volume){
  if(volume==Guid.Empty||String.IsNullOrEmpty(id))throw new InvalidDataException(Lang.T("Changed"));
  key=Key(id);uuid=volume;
  var r=Record(id);
  if(r.Length!=4||r[0]!=uuid.ToString("N"))return;
  Letter=r[2];Auto=r[1]=="1";
  try{if(r[3]!="")Cipher=Convert.FromBase64String(r[3]);}catch(FormatException){Auto=false;}
 }
 byte[] Entropy(){return Encoding.UTF8.GetBytes("MacPort/"+key+"/"+uuid.ToString("N"));}
 public byte[] Seal(byte[] password){return ProtectedData.Protect(password,Entropy(),DataProtectionScope.CurrentUser);}
 public byte[] Read(){return ProtectedData.Unprotect(Cipher,Entropy(),DataProtectionScope.CurrentUser);}
 public void Save(bool auto,string letter,byte[] encrypted){
  using(var k=Registry.CurrentUser.CreateSubKey(Root)){
   if(!auto&&encrypted==null)k.DeleteValue(key,false);
   else k.SetValue(key,uuid.ToString("N")+"|"+(auto?"1":"0")+"|"+letter+"|"+(encrypted==null?"":Convert.ToBase64String(encrypted)));
  }
  Cipher=encrypted;Auto=auto;Letter=letter;
 }
}

partial class App {
 CheckBox Remember{get{return Get<CheckBox>("Remember");}}
 CheckBox Automatic{get{return Get<CheckBox>("Automatic");}}
 readonly HashSet<string> attempted=new HashSet<string>();
 readonly DispatcherTimer monitor=new DispatcherTimer{Interval=TimeSpan.FromSeconds(5)};
 bool polling;
 List<Partition> detected=new List<Partition>();
 static bool Eligible(Partition p){
  Guid guid;
  return p.Id!=null&&p.Name.StartsWith("APFS")&&Guid.TryParse(p.Id.Split('|').Last(),out guid)&&guid!=Guid.Empty;
 }
 void RefreshPasswordMask(){
  // Visual placeholder only. Never insert the saved credential into the editor.
  using(var input=Secret.SecurePassword)
   Label("SavedPasswordMask").Visibility=options!=null&&options.Saved&&drive==null&&input.Length==0
    ?Visibility.Visible:Visibility.Collapsed;
 }
 void RefreshOptions(){
  var physical=options!=null;
  var saved=physical&&options.Saved;
  Get<DockPanel>("Preferences").Margin=new Thickness(0,drive==null&&bridge.Locked?12:4,0,0);
  Get<DockPanel>("Preferences").Visibility=physical?Visibility.Visible:Visibility.Collapsed;
  Remember.Visibility=bridge.Locked?Visibility.Visible:Visibility.Collapsed;
  Remember.IsChecked=saved;
  Automatic.IsChecked=physical&&options.Auto&&(!bridge.Locked||saved);
  Remember.IsEnabled=drive==null||saved;
  Automatic.IsEnabled=drive==null||!bridge.Locked||saved;
  Label("PasswordTitle").Text=saved?Lang.T("Saved"):Lang.T("Password");
  RefreshPasswordMask();
  Btn("Forget").Visibility=saved?Visibility.Visible:Visibility.Collapsed;
  if(physical&&Letters.Items.Contains(options.Letter))Letters.SelectedItem=options.Letter;
 }
 void ChangeOptions(object sender,RoutedEventArgs e){
  if(options==null||busy)return;
  try{
   if(sender==Btn("Forget")||sender==Remember&&Remember.IsChecked!=true){
    if(options.Saved)options.Save(false,"",null);
    ClearError();Secret.Clear();RefreshOptions();Label("Status").Text=T("Off")+" · "+T("ForgetHelp");return;
   }
   if(bridge.Locked&&Automatic.IsChecked==true)Remember.IsChecked=true;
   if(drive!=null||options.Saved||options.Auto&&Automatic.IsChecked!=true){
    options.Save(Automatic.IsChecked==true,drive==null?(Letters.SelectedItem as string??""):point,options.Cipher);
    Label("Status").Text=options.Auto?Lang.T("AutoHelp"):Lang.T("Off");
   }else Label("Status").Text=Lang.T("SaveHelp");
  }catch(Exception){RefreshOptions();Label("Status").Text=Lang.T("SaveError");}
 }
 static byte[] PasswordBytes(PasswordBox box){
  using(var secure=box.SecurePassword){
   var ptr=Marshal.SecureStringToGlobalAllocUnicode(secure);
   char[] chars=new char[secure.Length];
   try{Marshal.Copy(ptr,chars,0,chars.Length);return Encoding.UTF8.GetBytes(chars);}
   finally{Array.Clear(chars,0,chars.Length);Marshal.ZeroFreeGlobalAllocUnicode(ptr);box.Clear();}
  }
 }
#if TEST
 async Task AddTestImage(){
  await Image(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"second.apfs"));
  Letters.SelectedIndex=Letters.Items.Count-1;
  await Mount();RefreshTray();
  if(mounts.Count!=2||mounts[0].Point==mounts[1].Point||mounts.Any(m=>new DriveInfo(m.Point).VolumeLabel!="Studio"))
   throw new Exception("independent mounts failed");
 }
 async Task CheckMultiple(){
  var first=selected;
  await AddTestImage();
  var second=selected;
  foreach(var code in Lang.Codes){ChangeAppearance(code,"Light");CheckTrayLanguage();}
  ChangeAppearance("zh-CN","Light");
  if(menu.Items.Count!=10||ejectItem.Text!=Lang.T("All"))throw new Exception("multiple tray actions");
  var groups=menu.Items.OfType<System.Windows.Forms.ToolStripMenuItem>().Where(x=>x.HasDropDownItems).ToList();
  if(groups.Count!=2||groups.Any(g=>g.DropDownItems.Count!=3)||!groups[0].Text.StartsWith(second.Point))throw new Exception("tray ordering");
  groups[1].DropDownItems[1].PerformClick();
  if(selected!=first||mounts.Count!=2)throw new Exception("detail selection");
  await Image("tests/fixtures/files.hfs");
  if(vol==null||mounts.Count!=2)throw new Exception("switch to HFS");
  await Scan();
  if(mounts.Any(m=>!Directory.Exists(m.Point+"\\")))throw new Exception("scan dropped mount");
  await Image("tests/fixtures/sample.apfs");
  if(selected!=first)throw new Exception("duplicate mount");
  await Run("eject other",()=>Eject(second));
  if(selected!=first||Directory.Exists(second.Point+"\\")||!Directory.Exists(first.Point+"\\")||ejectItem.Text!=T("EjectDrive",first.Point))throw new Exception("single eject");
  await Run("unmount",()=>Eject(first));
  if(Directory.Exists(first.Point+"\\")||ejectItem.Enabled)throw new Exception("unmount failed");
  foreach(var code in Lang.Codes){ChangeAppearance(code,"Light");CheckTrayLanguage();}
  ChangeAppearance("zh-CN","Light");
  var parts=new List<Partition>();
  try{
   for(int i=0;i<2;i++){
    var p=new Partition{Id="Fixture|"+Guid.NewGuid().ToString("B"),Path=Path.GetFullPath("tests/fixtures/sample.apfs"),Name="APFS test "+i,Length=67108864};
    await Prepare(p);
    options.Save(true,first.Point,null);
    parts.Add(p);
    await Release();
   }
   attempted.Clear();
   await TryAuto(parts);
   if(mounts.Count!=2||mounts[0].Point!=first.Point||mounts[0].Point==mounts[1].Point)throw new Exception("auto conflict "+Label("Status").Text);
   var paths=mounts.Select(m=>m.Point+"\\").ToArray();
   await Run("eject all",EjectAll);
   if(mounts.Count!=0||paths.Any(Directory.Exists)||Candidate(parts)!=null)throw new Exception("eject all");
  }finally{Registry.CurrentUser.DeleteSubKeyTree(VolumeOptions.Root,false);}
 }
 async Task CheckPreferences(){
  string id="Fixture|"+Guid.NewGuid().ToString("B");
  var p=new Partition{Id=id,FormatName="APFS",DiskNumber=1,PartitionNumber=1,Path=Path.GetFullPath("tests/fixtures/sample.apfs"),Length=67108864};
  var parts=new List<Partition>{p};
  try{
   if(bridge.VolumeId==Guid.Empty)throw new Exception("No volume UUID");
   options=new VolumeOptions(id,bridge.VolumeId);
   bridge.Locked=true;RefreshOptions();
   Label("Encryption").Text=Lang.T("Locked");
   Btn("Mount").Content=Lang.T("Unlock");
   Get<StackPanel>("UnlockPanel").Visibility=Visibility.Visible;
   if(Remember.IsChecked==true||Automatic.IsChecked==true)throw new Exception("Consent defaults");
   Automatic.IsChecked=true;ChangeOptions(Automatic,null);
   if(Remember.IsChecked!=true||VolumeOptions.Any())throw new Exception("Consent gate");
   var body=(FrameworkElement)win.Content;
   var previousParts=detected;
   detected=parts;UpdateSidebar();
   body.Measure(new Size(1064,650));body.Arrange(new Rect(0,0,1064,650));body.UpdateLayout();
   var idleTile=(Button)Get<StackPanel>("Devices").Children[0];
   var idleTitle=(TextBlock)((StackPanel)idleTile.Content).Children[0];
   if(idleTitle.Text!="APFS · "+T("Disk",1,1)||idleTitle.TextTrimming!=TextTrimming.None||
      idleTitle.TextWrapping!=TextWrapping.Wrap||idleTitle.ActualHeight<=0||idleTitle.ActualHeight>22)
    throw new Exception("Unmounted sidebar title layout");
   Snapshot(idleTile,"unmounted");
   detected=previousParts;UpdateSidebar();body.UpdateLayout();
   var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap(1064,650,96,96,System.Windows.Media.PixelFormats.Pbgra32);bmp.Render(body);
   var png=new System.Windows.Media.Imaging.PngBitmapEncoder();png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
   using(var f=File.Create("build/tests/preferences.png"))png.Save(f);
   await Run(Lang.T("Busy"),Mount);
   body.UpdateLayout();
   var field=(Border)Secret.Template.FindName("Field",Secret);
   if(Secret.Tag==null||field.BorderBrush.ToString()!="#FFD12D37"||Label("Status").Foreground!=ErrorColor)throw new Exception("Missing password warning");
   var errorImage=new System.Windows.Media.Imaging.RenderTargetBitmap(1064,650,96,96,System.Windows.Media.PixelFormats.Pbgra32);errorImage.Render(body);
   var errorPng=new System.Windows.Media.Imaging.PngBitmapEncoder();errorPng.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(errorImage));
   using(var f=File.Create("build/tests/password-error.png"))errorPng.Save(f);
   Secret.Password="test";body.UpdateLayout();
   if(Secret.Tag!=null||field.BorderBrush.ToString()=="#FFD12D37"||Label("Status").Foreground==ErrorColor)throw new Exception("Password error reset");
   Secret.Clear();
   var bytes=Encoding.UTF8.GetBytes("MacPort-fixture-"+Guid.NewGuid());
   options.Save(true,"Z:",options.Seal(bytes));
   options=new VolumeOptions(id,bridge.VolumeId);
   if(!options.Read().SequenceEqual(bytes)||options.Cipher.SequenceEqual(bytes)||new VolumeOptions(id,Guid.NewGuid()).Saved||new VolumeOptions("other",bridge.VolumeId).Saved)throw new Exception("Credential isolation");
   RefreshOptions();
   var mask=Label("SavedPasswordMask");
   body.UpdateLayout();
   if(mask.Visibility!=Visibility.Visible||mask.Text!="●●●●●●●●"||Secret.Password.Length!=0||mask.IsHitTestVisible)throw new Exception("Saved password mask");
   var preview=new System.Windows.Media.Imaging.RenderTargetBitmap(1064,650,96,96,System.Windows.Media.PixelFormats.Pbgra32);
   preview.Render(body);
   var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(preview));
   using(var f=File.Create("build/tests/saved-mask.png"))encoder.Save(f);
   Secret.Password="replacement";
   if(mask.Visibility!=Visibility.Collapsed)throw new Exception("Mask overlaps input");
   Secret.Clear();
   if(mask.Visibility!=Visibility.Visible)throw new Exception("Mask missing after clear");
   ChangeOptions(Btn("Forget"),null);
   if(mask.Visibility!=Visibility.Collapsed)throw new Exception("Mask remained after forget");
   if(new VolumeOptions(id,bridge.VolumeId).Saved||VolumeOptions.Any())throw new Exception("Forget");
   bridge.Locked=false;RefreshOptions();
   string letter=(string)Letters.Items[Letters.Items.Count-1];
   options.Save(true,letter,null);
   await Release();
   if(Candidate(parts)!=p)throw new Exception("Not found");
   await TryAuto(parts);
   if(drive==null||point!=letter||!Directory.Exists(point+"\\"))throw new Exception("Auto mount failed "+Label("Status").Text);
   await Eject(selected);
   if(Candidate(parts)!=null)throw new Exception("Manual eject immediately remounted");
   Candidate(new List<Partition>());
   if(Candidate(parts)!=p)throw new Exception("Reconnect not detected");
   await TryAuto(parts);
   if(drive==null)throw new Exception("Reconnect failed");
   bridge.Locked=true;Label("Encryption").Text=T("Unlocked")+" · "+T("ReadOnly");
   options.Save(true,letter,options.Seal(bytes));RefreshOptions();
   body.UpdateLayout();
   var pref=Get<DockPanel>("Preferences");
   var tile=(Button)Get<StackPanel>("Devices").Children[0];
   var light=(System.Windows.Shapes.Ellipse)tile.Template.FindName("Light",tile);
   if(light.Fill.ToString()!="#FF52FFAD")throw new Exception("Mounted indicator");
   if(Btn("Browse").TranslatePoint(new Point(),pref).Y-pref.ActualHeight<18||
      Math.Abs(Btn("Forget").TranslatePoint(new Point(),pref).X+Btn("Forget").ActualWidth-pref.ActualWidth)>2)
     throw new Exception("Mounted layout");
   if(Label("MountHint").ActualHeight>24||Label("MountHint").ActualHeight<=0)throw new Exception("Default Chinese hint wraps");
   var mounted=new System.Windows.Media.Imaging.RenderTargetBitmap(1064,650,96,96,System.Windows.Media.PixelFormats.Pbgra32);mounted.Render(body);
   var shot=new System.Windows.Media.Imaging.PngBitmapEncoder();shot.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(mounted));
   using(var f=File.Create("build/tests/mounted.png"))shot.Save(f);
   CheckLanguages();
   bridge.Locked=false;options.Save(true,letter,null);RefreshOptions();
   Automatic.IsChecked=false;ChangeOptions(Automatic,null);
   if(VolumeOptions.Any())throw new Exception("Disable auto");
   await Eject(selected);
   await Image("tests/fixtures/sample.apfs");
  }finally{Registry.CurrentUser.DeleteSubKeyTree(VolumeOptions.Root,false);}
 }
#endif
 void InitOptions(){
  Remember.Click+=ChangeOptions;Automatic.Click+=ChangeOptions;Btn("Forget").Click+=ChangeOptions;
  monitor.Tick+=async delegate{
   if(quitting||busy||polling||dialog!=null)return;
   polling=true;
   try{
    if(!VolumeOptions.Any())return;
    var parts=await Task.Run(()=>Partition.Scan());
    if(busy||quitting)return;
    if(bridge!=null&&drive==null&&current.Id!=null&&!parts.Any(p=>p.Id==current.Id)){
     await Run(Lang.T("Changed"),Scan);return;
    }
    await TryAuto(parts);
   }catch(Exception){monitor.Stop();Label("Status").Text=Lang.T("Changed");}
   finally{polling=false;}
  };
  win.Closed+=delegate{monitor.Stop();};
 }
 Partition Candidate(List<Partition> parts){
  attempted.RemoveWhere(id=>!parts.Any(p=>p.Id==id));
  return parts.FirstOrDefault(p=>Eligible(p)&&FindMount(p)==null&&!attempted.Contains(p.Id)&&VolumeOptions.Enabled(p.Id));
 }
 async Task TryAuto(List<Partition> parts){
  if(busy||quitting||dialog!=null||Candidate(parts)==null)return;
  int before=mounts.Count,failed=0;
  await Run(Lang.T("Busy"),async ()=>{
   detected=parts;
   Partition p;
   while((p=Candidate(parts))!=null){
    attempted.Add(p.Id);
    Session m=null;
    try{
     m=await Connect(p);
     var prefs=m.Options;
     if(prefs==null||!prefs.Auto||m.Source.Locked&&!prefs.Saved){failed++;continue;}
     var free=Available();
     m.Point=free.Contains(prefs.Letter)?prefs.Letter:free.FirstOrDefault();
     if(m.Point==null){failed++;continue;}
     var pass=m.Source.Locked?prefs.Read():new byte[0];
     try{await Task.Run(()=>{m.Source.Unlock(pass);m.Attach();});}
     finally{Array.Clear(pass,0,pass.Length);}
     mounts.Add(m);
     if(bridge==null&&vol==null){selected=m;ShowSession();}
    }catch(Exception){failed++;}
    finally{if(m!=null&&!mounts.Contains(m))m.Drop();}
   }
   UpdateSidebar();
   RefreshLetters();
   Label("Status").Text=T("Auto")+": "+(mounts.Count-before)+(failed>0?"   ·   "+T("Failed")+": "+failed+"   "+T("Manual"):"");
  });
  if(!win.IsVisible&&tray!=null)tray.ShowBalloonTip(4000,"MacPort",Label("Status").Text,System.Windows.Forms.ToolTipIcon.Info);
 }
}
