using System;
using System.Collections.Generic;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

// Windows 7 does not provide the MSFT_Disk storage namespace.
static class LegacyLayout {
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr security,uint creation,uint flags,IntPtr template);
 [DllImport("kernel32.dll",SetLastError=true)]
 static extern bool DeviceIoControl(SafeFileHandle handle,uint code,IntPtr input,int inSize,[Out] byte[] data,int capacity,out int returned,IntPtr overlapped);
 static Guid Id(byte[] data,int offset){
  var guid=new byte[16];Buffer.BlockCopy(data,offset,guid,0,16);return new Guid(guid);
 }
 internal static List<Partition> Parse(uint number,byte[] data,int size){
  var result=new List<Partition>();
  // DRIVE_LAYOUT_INFORMATION_EX and PARTITION_INFORMATION_EX use 8-byte packing on both targets.
  const int header=48,stride=144;
  if(size<header||size>data.Length||BitConverter.ToUInt32(data,0)!=1)return result;
  uint count=BitConverter.ToUInt32(data,4);
  if(count>(size-header)/stride)return result;
  var disk=Id(data,8);
  for(int i=0;i<count;i++){
   int pos=header+i*stride;
   if(BitConverter.ToUInt32(data,pos)!=1)continue;
   string type=Id(data,pos+32).ToString("D").ToUpperInvariant();
   string fs=Partition.Format(type);
   long start=BitConverter.ToInt64(data,pos+8),length=BitConverter.ToInt64(data,pos+16);
   uint index=BitConverter.ToUInt32(data,pos+24);
   if(fs==null||start<0||length<4096||start>long.MaxValue-length||index==0)continue;
   result.Add(new Partition{Path=@"\\.\PhysicalDrive"+number,FormatName=fs,DiskNumber=number,PartitionNumber=index,Id=disk.ToString("B")+"|"+Id(data,pos+48).ToString("B"),Start=start,Length=length});
  }
  return result;
 }
 internal static List<Partition> Scan(){
  var excluded=new HashSet<uint>();
  string drive=Path.GetPathRoot(Environment.SystemDirectory).Substring(0,2);
  using(var system=new ManagementObjectSearcher("ASSOCIATORS OF {Win32_LogicalDisk.DeviceID='"+drive+"'} WHERE AssocClass=Win32_LogicalDiskToPartition"))
  foreach(ManagementObject part in system.Get())excluded.Add((uint)part["DiskIndex"]);
  if(excluded.Count==0)throw new IOException(Lang.T("SystemDisk"));
  using(var boot=new ManagementObjectSearcher("SELECT DiskIndex FROM Win32_DiskPartition WHERE BootPartition=True OR Bootable=True"))
  foreach(ManagementObject part in boot.Get())excluded.Add((uint)part["DiskIndex"]);
  var result=new List<Partition>();bool denied=false;
  using(var disks=new ManagementObjectSearcher("SELECT Index FROM Win32_DiskDrive"))
  foreach(ManagementObject disk in disks.Get()){
   uint n=(uint)disk["Index"];
   if(excluded.Contains(n))continue;
   string path=@"\\.\PhysicalDrive"+n;
   using(var file=CreateFile(path,0,3,IntPtr.Zero,3,0,IntPtr.Zero)){
    if(file.IsInvalid){denied|=Marshal.GetLastWin32Error()==5;continue;}
    byte[] data=new byte[48+144*4096];int size;
    if(DeviceIoControl(file,0x70050,IntPtr.Zero,0,data,data.Length,out size,IntPtr.Zero))result.AddRange(Parse(n,data,size));
    else denied|=Marshal.GetLastWin32Error()==5;
   }
  }
  if(denied&&result.Count==0)throw new UnauthorizedAccessException(Lang.T("Access"));
  return result;
 }
}