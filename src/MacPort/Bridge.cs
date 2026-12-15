using System;
using System.Text;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;
class Node{
 public string Name; public long Id,Kind,Size;
 public bool Dir{get{return Kind==1;}}
}
class PasswordError:IOException{public PasswordError(string message):base(message){}}
class Bridge:IDisposable{
 Source source;DiskPipe remote;
 Process child;
 BinaryWriter tx;
 BinaryReader rx;
 public Guid VolumeId;
 public bool Locked;
 public string Name;
 public long Allocated,Capacity;
 byte[] bytes=new byte[524288];
 IntPtr temp=IntPtr.Zero;
 public void Start(string path,long offset,long length,Partition part=null){
  Capacity=length;
  if(part!=null){remote=new DiskPipe();remote.Connect(part);}else source=new Source(path,offset,length);
  temp=Marshal.AllocHGlobal(bytes.Length);
  var psi=new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"MacPortReader.exe"),length.ToString(System.Globalization.CultureInfo.InvariantCulture));
  psi.WorkingDirectory=AppDomain.CurrentDomain.BaseDirectory;
  psi.UseShellExecute=false;psi.CreateNoWindow=true;psi.RedirectStandardInput=psi.RedirectStandardOutput=psi.RedirectStandardError=true;
  child=Process.Start(psi);child.BeginErrorReadLine();
  tx=new BinaryWriter(child.StandardInput.BaseStream);rx=new BinaryReader(child.StandardOutput.BaseStream);
  long code=Next();
  if(code!=8 && code!=10)throw new IOException(Lang.T("FormatError")+" (APFS "+code+")");
  Locked=code==8;Name=Text();Allocated=rx.ReadInt64();VolumeId=new Guid(rx.ReadBytes(16));
 }
 string Text(){
  long n=rx.ReadInt64();if(n<0||n>4096)throw new IOException();
  return Encoding.UTF8.GetString(rx.ReadBytes((int)n));
 }
 long Next(){
  long code;
  while((code=rx.ReadInt64())==1){
   long at=rx.ReadInt64(),n=rx.ReadInt64();
   if(at<0||n<1||n>1048576||at>Capacity-n)throw new IOException(Lang.T("ReadError")+" (offset)");
   while(n>0){
    int chunk=(int)Math.Min(n,bytes.Length);
    if(remote!=null)remote.Fetch(at,bytes,chunk);else{
    if(source.Seek(at,0,IntPtr.Zero)!=0||source.Read(temp,(uint)chunk,IntPtr.Zero)!=0)throw new IOException(Lang.T("ReadError"));
    Marshal.Copy(temp,bytes,0,chunk);}
    tx.Write(bytes,0,chunk);n-=chunk;at+=chunk;
   }
   tx.Flush();
  }
  return code;
 }
 public void Unlock(byte[] pass){
  try{tx.Write((long)pass.Length);tx.Write(pass);tx.Flush();}finally{Array.Clear(pass,0,pass.Length);}
  long result=Next();
  if(result==9&&Locked)throw new PasswordError(Lang.T("Wrong"));
  if(result!=4)throw new IOException(Lang.T("FormatError"));
 }
 public List<Node> List(long id){
  lock(this){
   tx.Write(1L);tx.Write(id);tx.Write(0L);tx.Write(0L);tx.Flush();
   var items=new List<Node>();long code;
   while((code=Next())==2){
    items.Add(new Node{Id=rx.ReadInt64(),Kind=rx.ReadInt64(),Size=rx.ReadInt64(),Name=Text()});
   }
   if(code!=4)throw new IOException(Lang.T("ReadError"));
   return items;
  }
 }
 public byte[] Read(long id,long off,int n){
  lock(this){
   tx.Write(2L);tx.Write(id);tx.Write(off);tx.Write((long)n);tx.Flush();
   if(Next()!=3||rx.ReadInt64()!=n)throw new IOException();
   var data=rx.ReadBytes(n);if(data.Length!=n||Next()!=4)throw new IOException();return data;
  }
 }
 public void Dispose(){
  if(remote!=null)remote.Dispose();
  if(tx!=null)tx.Close();
  if(child!=null){child.WaitForExit(2000);child.Dispose();}
  if(source!=null)source.Dispose();
  if(temp!=IntPtr.Zero){Marshal.FreeHGlobal(temp);temp=IntPtr.Zero;}
 }
}