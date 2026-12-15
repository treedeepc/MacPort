using System;
using System.IO;
class Verify{
 static int Main(){
  using(var b=new Bridge()){
   b.Start("tests/fixtures/sample.apfs",0,67108864);
   Console.WriteLine(b.Name);
   b.Unlock(new byte[0]);Console.WriteLine(b.List(2).Count);
   using(var drive=new MacDrive(b)){
    if(Directory.Exists(@"R:\"))return 2;
    drive.Mount("R:");
    Console.WriteLine(new DriveInfo("R").VolumeLabel);
    Console.WriteLine(Directory.GetFileSystemEntries(@"R:\").Length);
    try{using(File.Open(@"R:\MacPort-test.tmp",FileMode.CreateNew,FileAccess.Write)){}return 3;}catch(UnauthorizedAccessException){}catch(IOException e){Console.WriteLine(e.Message);}
   }
   if(Directory.Exists(@"R:\"))return 4;
   return 0;
  }
 }
}
