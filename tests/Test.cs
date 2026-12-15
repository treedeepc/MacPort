using System;
using System.IO;
using System.Linq;
class Test {
 static void Verify(string path,long offset,string format){
  using(var vol=new Volume()){
   vol.Load(path,offset,new FileInfo(path).Length-offset);
   if(vol.Format!=format)throw new Exception("format");
   Console.WriteLine(vol.Format+" "+vol.Items.Count+" offset "+offset);
   if(format=="APFS")return;
   var e=vol.Items.Single(x=>!x.Dir);
   var f=Path.GetTempFileName();
   try{vol.Copy(e,f);throw new Exception("overwrite");}catch(IOException){}
   File.Delete(f);
   vol.Copy(e,f);
   if(File.ReadAllText(f)!="Hello from Mac\n"||e.Name!="旅行记录.txt")throw new Exception("content");
   File.Delete(f);
  }
 }
 static void Main(){
  byte[] layout=new byte[192];layout[0]=layout[4]=layout[48]=layout[72]=1;
  long offset=0x200000000L,length=4096408207360L;
  BitConverter.GetBytes(offset).CopyTo(layout,56);
  BitConverter.GetBytes(length).CopyTo(layout,64);
  new Guid("7C3457EF-0000-11AA-AA11-00306543ECAC").ToByteArray().CopyTo(layout,80);
  var part=LegacyLayout.Parse(1,layout,192).Single();
  if(part.Start!=offset||part.Length!=length||LegacyLayout.Parse(1,layout,191).Count!=0)throw new Exception("GPT 64-bit bounds");
  Console.WriteLine("GPT offsets PASS "+(IntPtr.Size*8)+" bit");
  Verify("tests/fixtures/files.hfs",0,"HFS");
  Verify("tests/fixtures/sample.apfs",0,"APFS");
  string temp=Path.GetTempFileName();
  try{
   using(var f=File.OpenWrite(temp)){
    f.Position=1048576;
    using(var src=File.OpenRead("tests/fixtures/files.hfs"))src.CopyTo(f);
   }
   Verify(temp,1048576,"HFS");
   try{Verify(temp,0,"HFS");throw new Exception("bad signature");}catch(IOException){}
  }finally{File.Delete(temp);}
  Console.WriteLine("PASS");
 }
}

