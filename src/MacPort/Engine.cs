using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

[ComVisible(true), Guid("23170F69-40C1-278A-0000-000300030000"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface Input {
 [PreserveSig] int Read(IntPtr data,uint count,IntPtr done);
 [PreserveSig] int Seek(long delta,uint mode,IntPtr result);
}
[ComVisible(true),Guid("23170F69-40C1-278A-0000-000300020000"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface Output { [PreserveSig] int Write(IntPtr data,uint count,IntPtr done); }
[ComVisible(true),Guid("23170F69-40C1-278A-0000-000600200000"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface Callback {
 [PreserveSig] int Total(ulong size);
 [PreserveSig] int Completed(IntPtr size);
 [PreserveSig] int Stream(uint index,[MarshalAs(UnmanagedType.Interface)] out Output file,int mode);
 [PreserveSig] int Prepare(int mode);
 [PreserveSig] int Result(int code);
}
[ComImport, Guid("23170F69-40C1-278A-0000-000600600000"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Archive {
 [PreserveSig] int Open(Input stream,ref ulong limit,IntPtr callback);
 void Close();
 void Count(out uint count);
 void Property(uint i,uint id,IntPtr value);
 [PreserveSig] int Extract(ref uint index,uint count,int test,Callback callback);
}
[ComVisible(true),ClassInterface(ClassInterfaceType.None)]
public sealed class Source : Input,IDisposable {
 [DllImport("kernel32",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern SafeFileHandle CreateFile(string name,uint access,int share,IntPtr sa,int creation,int flags,IntPtr template);
 [DllImport("kernel32",SetLastError=true)] static extern bool SetFilePointerEx(SafeFileHandle h,long pos,IntPtr current,uint mode);
 [DllImport("kernel32",SetLastError=true)] static extern bool ReadFile(SafeFileHandle h,byte[] data,int size,out int got,IntPtr ov);
 public int Error; public int Reads; readonly SafeFileHandle handle;
 readonly long start,length;
 long pos;
 readonly byte[] buffer=new byte[1024*1024];
 public Source(string path,long offset,long size) {
   if(offset<0 || size<4096 || offset%4096!=0 || size>long.MaxValue-offset) throw new IOException(Lang.T("Alignment"));
   handle=CreateFile(path,0x80000000,3,IntPtr.Zero,3,0,IntPtr.Zero);
   if(handle.IsInvalid) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
   start=offset;length=size;
 }
 public int Seek(long delta,uint mode,IntPtr result) {
   try {
    long p=checked((mode==0?0:mode==1?pos:length)+delta);
    if(mode>2 || p<0) return -1;
    pos=p;if(result!=IntPtr.Zero)Marshal.WriteInt64(result,p);return 0;
   }catch{return -1;}
 }
 public int Read(IntPtr target,uint count,IntPtr done) {
   try {
    if(done!=IntPtr.Zero)Marshal.WriteInt32(done,0);
    if(pos>=length || count==0)return 0;
    int skip=(int)(pos%4096),got;
    int take=(int)Math.Min(Math.Min(length-pos,count),buffer.Length-skip);
    int aligned=(int)Math.Min(length-pos+skip,(take+skip+4095)&~4095);
    Reads++;if(!SetFilePointerEx(handle,start+pos-skip,IntPtr.Zero,0)||!ReadFile(handle,buffer,aligned,out got,IntPtr.Zero)||got<skip+take){Error=Marshal.GetLastWin32Error();return -1;}
    if(checkpoint!=null && pos<4096)Array.Copy(checkpoint,0,buffer,0,4096);
    Marshal.Copy(buffer,skip,target,take);pos+=take;
    if(done!=IntPtr.Zero)Marshal.WriteInt32(done,take);return 0;
   }catch{return -1;}
 }
 // For 4 KiB APFS containers, present the newest checksum-valid NX header
 // to the reader. The substitution is confined to the in-memory read buffer.
 byte[] checkpoint;
 static bool Valid(byte[] block){
  ulong a=0,b=0; const ulong mod=0xffffffff;
  for(int i=8;i<4096;i+=4){a=(a+BitConverter.ToUInt32(block,i))%mod;b=(b+a)%mod;}
  ulong lo=mod-(a+b)%mod,hi=mod-(a+lo)%mod;
  return (lo|(hi<<32))==BitConverter.ToUInt64(block,0);
 }
 void Checkpoints(){
  var first=buffer.Take(4096).ToArray();
  if(BitConverter.ToUInt32(first,36)!=4096 || !Valid(first))return;
  long block=BitConverter.ToInt64(first,112);
  uint count=BitConverter.ToUInt32(first,104);
  if(block<=0 || count>8192 || block>length/4096-count)return;
  ulong xid=BitConverter.ToUInt64(first,16);
  var page=new byte[4096];
  for(int i=0;i<count;i++){
   int got;
   if(!SetFilePointerEx(handle,start+(block+i)*4096,IntPtr.Zero,0)||!ReadFile(handle,page,4096,out got,IntPtr.Zero)||got!=4096)throw new IOException(Lang.T("ReadError"));
   ulong next=BitConverter.ToUInt64(page,16);
   if(next<=xid || BitConverter.ToUInt32(page,32)!=0x4253584E || !Valid(page))continue;
   if(!page.Skip(72).Take(16).SequenceEqual(first.Skip(72).Take(16)) || BitConverter.ToUInt64(page,40)!=BitConverter.ToUInt64(first,40) || BitConverter.ToUInt32(page,36)!=4096)continue;
   checkpoint=(byte[])page.Clone();xid=next;
  }
 }
 public string Detect(){
   IntPtr b=Marshal.AllocHGlobal(4096);
   try {
    if(Read(b,4096,IntPtr.Zero)!=0)throw new IOException(Lang.T("ReadError"));
    pos=0;
    if(BitConverter.ToUInt32(buffer,32)==0x4253584E){Checkpoints();return "APFS";}
    if(buffer[1024]==72 && (buffer[1025]==43 || buffer[1025]==88))return "HFS";
    throw new IOException(Lang.T("FormatError"));
   }finally{Marshal.FreeHGlobal(b);}
 }
 public void Dispose(){handle.Dispose();}
}
[ComVisible(true),ClassInterface(ClassInterfaceType.None)]
public sealed class Sink:Callback,Output {
 public FileStream File; public int Status=-1; public long Expected; public uint Index;
 readonly byte[] buf=new byte[65536];
 public int Total(ulong n){return 0;}
 public int Completed(IntPtr n){return 0;}
 public int Stream(uint i,out Output stream,int mode){stream=i==Index && mode==0?this:null;return 0;}
 public int Prepare(int mode){return 0;}
 public int Result(int code){Status=code;return 0;}
 public int Write(IntPtr data,uint count,IntPtr done){
  try{
   if(count>Expected-File.Position)return -1;
   int n=(int)Math.Min(count,buf.Length);
   Marshal.Copy(data,buf,0,n);File.Write(buf,0,n);
   if(done!=IntPtr.Zero)Marshal.WriteInt32(done,n);return 0;
  }catch{return -1;}
 }
}
public class Entry {
 public uint Index; public string Full; public bool Dir; public long Bytes;
 public string Name {get{return Full.Substring(Full.LastIndexOf('\\')+1);}}
 public string Icon {get{return Dir?"M1,4 L7,4 9,6 17,6 17,15 1,15 Z":"M4,1 L10,1 15,6 15,17 4,17 Z M10,1 V6 H15";}}
 public string Kind {get{return Dir?Lang.T("Folder"):Path.GetExtension(Name).TrimStart('.').ToUpperInvariant()+" "+Lang.T("File");}}
 public string Size {get{return Dir?"—":Format(Bytes);}}
 public static string Format(long n){double x=n;int i=0;while(x>=1024 && i<4){i++;x/=1024;}return x.ToString("0.##")+" "+new[]{"B","KB","MB","GB","TB"}[i];}
}
class Volume:IDisposable {
 const string dll="7z.dll";
 [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.System32)]
 [DllImport(dll)] static extern int GetNumberOfFormats(out uint n);
 [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.System32)]
 [DllImport(dll)] static extern int GetHandlerProperty2(uint i,uint id,IntPtr v);
 [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.System32)]
 [DllImport(dll)] static extern int CreateObject(ref Guid cls,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out Archive a);
 [DllImport("ole32")] static extern int PropVariantClear(IntPtr v);
 Archive a; Source input;
 public string Format;
 public List<Entry> Items=new List<Entry>();
 static object Value(Action<IntPtr> get,bool guid=false){
  IntPtr v=Marshal.AllocHGlobal(24);Marshal.WriteInt64(v,0);
  try{
   get(v);
   if(guid)return Marshal.PtrToStructure(Marshal.ReadIntPtr(v,8),typeof(Guid));
   return Marshal.GetObjectForNativeVariant(v);
  }finally{PropVariantClear(v);Marshal.FreeHGlobal(v);}
 }
 public void Load(string path,long offset,long length){
  input=new Source(path,offset,length);
  Format=input.Detect();
  uint n;GetNumberOfFormats(out n);
  for(uint j=0;j<n;j++){
   if((string)Value(v=>GetHandlerProperty2(j,0,v))!=Format)continue;
   Guid cls=(Guid)Value(v=>GetHandlerProperty2(j,1,v),true),iid=typeof(Archive).GUID;
   Marshal.ThrowExceptionForHR(CreateObject(ref cls,ref iid,out a));break;
  }
  ulong zero=0;
  if(a==null)throw new IOException(Lang.T("Missing"));
  int result=a.Open(input,ref zero,IntPtr.Zero);
  if(result!=0)throw new IOException(Lang.T("FormatError"),input.Error!=0?10000+input.Error:result==1?20000+Math.Min(9999,input.Reads):result);
  a.Count(out n);
  if(n>1500000)throw new IOException(Lang.T("Limit"));
  for(uint j=0;j<n;j++){
   string name=(string)Value(v=>a.Property(j,3,v));
   if(String.IsNullOrEmpty(name))continue;
   Items.Add(new Entry{Full=name.Replace('/','\\'),Index=j,Dir=Convert.ToBoolean(Value(v=>a.Property(j,6,v))),Bytes=Convert.ToInt64(Value(v=>a.Property(j,7,v)))});
  }
 }
 public void Copy(Entry e,string target){
  if(e.Dir)throw new IOException(Lang.T("ChooseFile"));
  bool complete=false;
  using(var f=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
   try{
    var sink=new Sink{File=f,Expected=e.Bytes,Index=e.Index};
    uint i=e.Index;
    if(a.Extract(ref i,1,0,sink)!=0||sink.Status!=0||f.Length!=e.Bytes)throw new IOException(Lang.T("Extract"));
    f.Flush(true);complete=true;
   }finally{if(!complete){f.Dispose();File.Delete(target);}}
  }
 }
 public void Dispose(){if(a!=null){try{a.Close();}finally{Marshal.FinalReleaseComObject(a);a=null;}}if(input!=null)input.Dispose();}
}