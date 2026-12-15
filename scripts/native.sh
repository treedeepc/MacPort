#!/bin/bash
set -euo pipefail
case "$1" in
 x86) prefix=i686-w64-mingw32; tools=macport-tools32;;
 x64) prefix=x86_64-w64-mingw32; tools=macport-tools;;
 *) echo "Usage: bash native.sh x86|x64"; exit 1;;
esac
export PATH="/var/tmp/$tools/usr/bin:$PATH"
cd "$(dirname "$0")/.."
root=$PWD/build/bin/$1
mkdir -p "$root"
work=$(mktemp -d)
cp -r third_party/apfs-fuse/{ApfsLib,Crypto} "$work/"
cp src/Reader/reader.rc src/Reader/reader.cpp "$work/"
cd "$work"
# Only block reads are exposed by MacPort. No paths, stdin password prompts, disk image decoders or compression codecs.
sed -i '/#include "DeviceWinFile.h"/,/^Device::Device()/c\Device::Device()' ApfsLib/Device.cpp
sed -i '/^Device \* Device::OpenDevice/,$d' ApfsLib/Device.cpp
sed -i '/#include <zlib.h>/,/^}/d; /^bool GetPassword/,/^int log2(/{ /^int log2(/!d; }' ApfsLib/Util.cpp
echo 'bool GetPassword(std::string &) {return false;}' >> ApfsLib/Util.cpp
cat > compat.h <<'EOF'
#include <cstdint>
#include <cstring>
#include <algorithm>
#include <cstdio>
#include <cstdarg>
#define gmtime_r(time,result) gmtime_s(result,time)
#define bswap_16 __builtin_bswap16
#define bswap_32 __builtin_bswap32
#define bswap_64 __builtin_bswap64
#define htobe16 bswap_16
#define htobe32 bswap_32
#define htobe64 bswap_64
#define be16toh bswap_16
#define be32toh bswap_32
#define be64toh bswap_64
#define htole16(x) (x)
#define htole32(x) (x)
#define htole64(x) (x)
#define le16toh(x) (x)
#define le32toh(x) (x)
#define le64toh(x) (x)
EOF
sed -i 's/_rotr(/apfs_rotr(/g' Crypto/Sha256.cpp
CXX=$prefix-g++-posix
printf '%s\n' reader.cpp Crypto/*.cpp ApfsLib/{ApfsContainer,ApfsDir,ApfsNodeMapper,ApfsNodeMapperBTree,ApfsVolume,BlockDumper,BTree,CheckPointMap,Crc32,Device,KeyMgmt,Util,Unicode}.cpp | xargs -P5 -n1 "$CXX" -D_WIN32_WINNT=0x0601 -std=c++17 -DNDEBUG -O2 -I. -I./ApfsLib -include compat.h -c
$prefix-windres --preprocessor=$prefix-gcc-posix --preprocessor-arg=-E --preprocessor-arg=-xc -I. -i reader.rc -o resource.o -O coff
"$CXX" -static -s *.o -o "$root/MacPortReader.exe"
$prefix-objdump -p "$root/MacPortReader.exe" | grep 'DLL Name'
