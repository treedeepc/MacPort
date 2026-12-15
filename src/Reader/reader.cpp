#include <cstring>
#ifdef _WIN32
#include <fcntl.h>
#include <io.h>
#endif
// SPDX-License-Identifier: GPL-2.0-or-later
#include <ApfsLib/Device.h>
#include <ApfsLib/ApfsContainer.h>
#include <ApfsLib/ApfsVolume.h>
#include <ApfsLib/ApfsDir.h>
#include <unistd.h>
#include <memory>
#include <cstdio>
#include <cstdlib>
#include <sys/stat.h>
static int channel;
static void send(const void *p,size_t n){
 while(n){auto r=write(channel,p,n);if(r<=0) _exit(1);p=(char*)p+r;n-=r;}
}
static void number(uint64_t n){send(&n,8);}
struct Reader:Device{
 uint64_t length;
 bool Open(const char*)override{return true;}
 void Close()override{}
 uint64_t GetSize()const override{return length;}
 bool Read(void *data,uint64_t off,uint64_t len)override{
  if(off>length||len>length-off)return false;
  while(len){
   uint64_t n=std::min<uint64_t>(len,1048576);
   number(1);number(off);number(n);
   if(fread(data,1,n,stdin)!=n)return false;
   data=(char*)data+n;off+=n;len-=n;
  }
  return true;
 }
};
int main(int argc,char**argv){
 if(argc!=2)return 1;
 #ifdef _WIN32
 _setmode(0,_O_BINARY);_setmode(1,_O_BINARY);
 #endif
 channel=dup(1);dup2(2,1);
 Reader reader;reader.length=strtoull(argv[1],nullptr,10);
 ApfsContainer disk(&reader,0,reader.length);
 if(!disk.Init()){number(6);return 1;}
 apfs_superblock_t sb;
 if(!disk.GetVolumeInfo(0,sb)){number(7);return 1;}
 if((sb.apfs_fs_flags&3)!=APFS_FS_UNENCRYPTED && !disk.IsUnencrypted())number(8);else number(10);
 auto name=(const char*)sb.apfs_volname;
 auto len=strnlen(name,256);number(len);send(name,len);
 number(sb.apfs_fs_alloc_count*disk.GetBlocksize());
 send(&sb.apfs_vol_uuid,16);
 std::unique_ptr<ApfsVolume> v;
 while(!v){
 uint64_t size=0;
 if(fread(&size,8,1,stdin)!=1 || size>2048)return 1;
 std::string pass(size,0);
 if(size && fread(&pass[0],1,size,stdin)!=size)return 1;
 v.reset(disk.GetVolume(0,pass));
 std::fill(pass.begin(),pass.end(),0);
 if(!v)number(9);
 }
 ApfsDir dir(*v);
 number(4);
 uint64_t cmd[4];
 while(fread(cmd,8,4,stdin)==4){
  if(cmd[0]==0)break;
  bool ok=false;
  if(cmd[0]==1){
   std::vector<ApfsDir::DirRec> entries;
   ok=dir.ListDirectory(entries,cmd[1]);
   for(auto &e:entries){
    ApfsDir::Inode rec;
    if(!dir.GetInode(rec,e.file_id)){ok=false;break;}
    number(2);number(e.file_id);
    number(S_ISDIR(rec.mode)?1:(!S_ISREG(rec.mode)||(rec.bsd_flags&APFS_UF_COMPRESSED))?2:0);
    number(rec.ds_size);number(e.name.size());send(e.name.data(),e.name.size());
   }
  }else{
   ApfsDir::Inode rec;
   ok=dir.GetInode(rec,cmd[1])&&S_ISREG(rec.mode)&&!(rec.bsd_flags&APFS_UF_COMPRESSED);
   uint64_t off=cmd[2],n=cmd[3];
   if(n>1048576 || off>rec.ds_size || n>rec.ds_size-off)ok=false;
   if(ok){
    std::vector<uint8_t> buf(n);
    ok=dir.ReadFile(buf.data(),rec.private_id,off,n);
    if(ok){number(3);number(n);send(buf.data(),n);}
   }
  }
  number(ok?4:5);
 }
}




