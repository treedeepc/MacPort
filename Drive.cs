using System;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using Fsp;
using Info=Fsp.Interop.FileInfo;
using VI=Fsp.Interop.VolumeInfo;

class MacDrive:FileSystemBase,IDisposable {
 readonly Bridge b;
 readonly Node root=new Node{Id=2,Name="",Kind=1};
 readonly Dictionary<long,List<Node>> cache=new Dictionary<long,List<Node>>();
 readonly byte[] acl;
 FileSystemHost host;
 readonly object handles=new object();
 int openFiles;
 bool stopping;
 public bool PrepareUpgrade(){
  lock(handles){
   if(openFiles!=0)return false;
   stopping=true;
   return true;
  }
 }
 public void CancelUpgrade(){lock(handles)stopping=false;}
 public MacDrive(Bridge bridge){
  b=bridge;
  string sid=WindowsIdentity.GetCurrent().User.Value;
  var sd=new RawSecurityDescriptor("O:"+sid+"G:SYD:P(A;;FRFX;;;"+sid+")(A;;FRFX;;;SY)");
  acl=new byte[sd.BinaryLength];sd.GetBinaryForm(acl,0);
 }
 List<Node> List(Node dir){
  lock(cache){
   List<Node> items;
   if(!cache.TryGetValue(dir.Id,out items)){
    items=b.List(dir.Id).OrderBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).ToList();
    if(items.Any(x=>x.Name==""||x.Name=="."||x.Name==".."||x.Name.Length>255||x.Name.IndexOfAny(System.IO.Path.GetInvalidFileNameChars())>=0)||items.Select(x=>x.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=items.Count)
      throw new System.IO.IOException(Lang.T("Conflict"));
    cache.Add(dir.Id,items);
   }
   return items;
  }
 }
 Node Find(string path){
  Node n=root;
  foreach(var part in path.Split(new[]{'\\'},StringSplitOptions.RemoveEmptyEntries)){
   if(n==null||!n.Dir)return null;
   n=List(n).FirstOrDefault(x=>String.Equals(x.Name,part,StringComparison.OrdinalIgnoreCase));
  }
  return n;
 }
 public void Mount(string point){
  List(root);
  host=new FileSystemHost(this);
  int result=host.Mount(point,null,true,0);
  if(result<0){host.Dispose();host=null;throw new System.IO.IOException(Lang.T("Failed")+" · "+result.ToString("X8"));}
 }
 public void Dispose(){if(host!=null){host.Unmount();host.Dispose();host=null;}}
 public override int Init(object o){
  var h=(FileSystemHost)o;
  h.SectorSize=4096;h.SectorsPerAllocationUnit=1;h.MaxComponentLength=255;
  h.UnicodeOnDisk=true;h.CasePreservedNames=true;h.PersistentAcls=true;
  h.FileInfoTimeout=5000;h.FileSystemName="MacPort";
  return 0;
 }
 public override int GetVolumeInfo(out VI info){
  info=new VI();info.TotalSize=(ulong)b.Capacity;info.FreeSize=(ulong)Math.Max(0,b.Capacity-b.Allocated);
  info.SetVolumeLabel(b.Name);return 0;
 }
 static Info Stat(Node n){
  Info i=new Info();i.FileAttributes=n.Dir?17U:1U;i.IndexNumber=(ulong)n.Id;
  i.FileSize=n.Dir?0:(ulong)n.Size;i.AllocationSize=(i.FileSize+4095)&~4095UL;
  return i;
 }
 public override int GetSecurityByName(string path,out uint attr,ref byte[] sd){
  attr=0;var n=Find(path);if(n==null)return STATUS_OBJECT_NAME_NOT_FOUND;
  attr=Stat(n).FileAttributes;if(sd!=null)sd=acl;return 0;
 }
 public override int GetSecurity(object n,object d,ref byte[] sd){sd=acl;return 0;}
 public override int Open(string path,uint options,uint access,out object node,out object desc,out Info info,out string normalized){
  var n=Find(path);node=n;desc=null;normalized=null;info=new Info();
  if(n==null)return STATUS_OBJECT_NAME_NOT_FOUND;
  if((access&0xD0156)!=0)return STATUS_ACCESS_DENIED;
  lock(handles){
   if(stopping)return STATUS_ACCESS_DENIED;
   if(!n.Dir)openFiles++;
  }
  info=Stat(n);return 0;
 }
 public override void Close(object node,object desc){
  if(node is Node&&!((Node)node).Dir)lock(handles)openFiles--;
 }
 public override int GetFileInfo(object n,object d,out Info info){info=Stat((Node)n);return 0;}
 public override int Read(object node,object d,IntPtr buffer,ulong offset,uint length,out uint transferred){
  transferred=0;var n=(Node)node;
  if(n.Kind!=0)return STATUS_NOT_SUPPORTED;
  if(offset>=(ulong)n.Size)return STATUS_END_OF_FILE;
  int count=(int)Math.Min(length,(ulong)n.Size-offset);
  while(transferred<count){
   int k=Math.Min(1048576,count-(int)transferred);
   byte[] data=b.Read(n.Id,(long)offset+transferred,k);
   Marshal.Copy(data,0,IntPtr.Add(buffer,(int)transferred),k);transferred+=(uint)k;
  }
  return 0;
 }
 public override bool ReadDirectoryEntry(object node,object d,string pattern,string marker,ref object context,out string name,out Info info){
  var list=List((Node)node);int i=0;
  if(context!=null)i=(int)context;
  else if(marker!=null)while(i<list.Count&&StringComparer.OrdinalIgnoreCase.Compare(list[i].Name,marker)<=0)i++;
  if(i>=list.Count){name=null;info=new Info();return false;}
  context=i+1;name=list[i].Name;info=Stat(list[i]);return true;
 }
}