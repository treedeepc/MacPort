import struct
from pathlib import Path
b=bytearray(Path("tests/fixtures/sample.hfs").read_bytes())
p=struct.unpack_from(">I",b,1312)[0]*4096
n=p+4096
assert struct.unpack_from(">H",b,n+10)[0]==2
def put(i,f,*v): struct.pack_into(">"+f,b,i,*v)
name="旅行记录.txt".encode("utf-16-be")
payload=b"Hello from Mac\n"
s=n+struct.unpack_from(">H",b,n+4090)[0]
put(s,"HIH",6+len(name),2,len(name)//2)
b[s+8:s+8+len(name)]=name
r=s+8+len(name)
put(r,"H6xI",2,20)
put(r+42,"H",0x81a4)
put(r+88,"QIIII",len(payload),0,1,2048,1)
b[2048*4096:2048*4096+len(payload)]=payload
put(n+4088,"H",r+248-n)
put(n+10,"H",3)
put(n+38,"I",1)
put(p+20,"I",3)
put(1056,"I",1)
Path("tests/fixtures/files.hfs").write_bytes(b)
