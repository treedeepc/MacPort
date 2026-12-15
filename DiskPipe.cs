using System;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

// Only the short-lived device reader runs elevated. The password, APFS parser
// and drive stay in the interactive user's session.
class DiskPipe:IDisposable{
 [DllImport("kernel32")] static extern bool GetNamedPipeServerProcessId(SafePipeHandle h,out uint pid);
 [DllImport("kernel32")] static extern bool GetNamedPipeClientProcessId(SafePipeHandle h,out uint pid);
 NamedPipeServerStream pipe;
 BinaryWriter tx;BinaryReader rx;
 public void Connect(Partition p){
  string token=Guid.NewGuid().ToString("N");
  var acl=new PipeSecurity();
  acl.SetAccessRuleProtection(true,false);
  acl.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User,PipeAccessRights.FullControl,AccessControlType.Allow));
  pipe=new NamedPipeServerStream("MacPort-"+token,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,65536,65536,acl);
  var pending=pipe.BeginWaitForConnection(null,null);
  var start=new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName,"--device "+token+" "+Process.GetCurrentProcess().Id);
  start.UseShellExecute=true;start.Verb="runas";start.WindowStyle=ProcessWindowStyle.Hidden;
  using(var proc=Process.Start(start)){
   if(!pending.AsyncWaitHandle.WaitOne(15000))throw new IOException(Lang.T("Timeout"));
   pipe.EndWaitForConnection(pending);
   uint pid;if(!GetNamedPipeClientProcessId(pipe.SafePipeHandle,out pid)||pid!=proc.Id)throw new IOException(Lang.T("Mismatch"));
  }
  tx=new BinaryWriter(pipe);rx=new BinaryReader(pipe);
  tx.Write(p.Id);tx.Write(p.Path);tx.Write(p.Start);tx.Write(p.Length);tx.Flush();
  if(rx.ReadByte()!=1)throw new IOException(Lang.T("Changed"));
 }
 public void Fetch(long at,byte[] buf,int n){
  tx.Write(at);tx.Write(n);tx.Flush();
  int offset=0;
  while(offset<n){int k=rx.Read(buf,offset,n-offset);if(k==0)throw new EndOfStreamException();offset+=k;}
 }
 public void Dispose(){if(pipe!=null)pipe.Dispose();}
 public static void Serve(string token,string parent){
  try{
   Guid guid;if(!Guid.TryParseExact(token,"N",out guid))return;
   using(var pipe=new NamedPipeClientStream(".","MacPort-"+token,PipeDirection.InOut,PipeOptions.None,TokenImpersonationLevel.Identification)){
    pipe.Connect(10000);
    uint pid;if(!GetNamedPipeServerProcessId(pipe.SafePipeHandle,out pid)||pid.ToString()!=parent)return;
    using(var owner=Process.GetProcessById((int)pid)){
     if(!String.Equals(owner.MainModule.FileName,Process.GetCurrentProcess().MainModule.FileName,StringComparison.OrdinalIgnoreCase))return;
    }
    var rx=new BinaryReader(pipe);var tx=new BinaryWriter(pipe);
    var id=rx.ReadString();var path=rx.ReadString();long offset=rx.ReadInt64(),length=rx.ReadInt64();
    var part=Partition.Scan().SingleOrDefault(x=>x.Id==id&&x.Path==path&&x.Start==offset&&x.Length==length&&x.Name.StartsWith("APFS"));
    if(part==null)return;
    using(var source=new Source(part.Path,offset,length)){
     byte[] buf=new byte[524288];IntPtr mem=Marshal.AllocHGlobal(buf.Length);
     try{
      if(source.Read(mem,4096,IntPtr.Zero)!=0||Marshal.ReadInt32(mem,32)!=0x4253584E)return;
      tx.Write((byte)1);tx.Flush();
      while(true){
       long at=rx.ReadInt64();int n=rx.ReadInt32();
       if(n<=0||n>buf.Length||at<0||at>length-n)return;
       if(source.Seek(at,0,IntPtr.Zero)!=0||source.Read(mem,(uint)n,IntPtr.Zero)!=0)return;
       Marshal.Copy(mem,buf,0,n);tx.Write(buf,0,n);tx.Flush();
      }
     }finally{Marshal.FreeHGlobal(mem);}
    }
   }
  }catch(Exception){return;}
 }
}