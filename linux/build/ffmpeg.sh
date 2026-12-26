#!/bin/bash
# FFmpeg 과 그 안의 라이브러리를 소스에서 (판과 켜는 것은 .github/workflows/ffmpeg.yml 의 Windows 판과 같게). 만들 자리(rootfs.sh) 안에서:
#   bash ffmpeg.sh <x64|arm64>    → /ff/<arch>/{lib,include,bin} · /ff/src/SOURCES.txt
set -e; A=${1:?}; J=${J:-6}; FF=8.1.4 LAME=3.100 X264=b35605ace3ddf7c1a5d67a2eb553f034aef41d55; mkdir -p /ff/src; cd /ff/src
[ -d meson-1.2.3 ] || curl -sfL https://github.com/mesonbuild/meson/releases/download/1.2.3/meson-1.2.3.tar.gz | tar xz; meson(){ python3 /ff/src/meson-1.2.3/meson.py "$@"; }   # focal 의 meson · nasm 은 dav1d · swscale 에 너무 낡았다
if [ ! -x /ff/nasm/bin/nasm ]; then curl -sfL https://www.nasm.us/pub/nasm/releasebuilds/2.16.03/nasm-2.16.03.tar.xz | tar xJ; ( cd nasm-2.16.03; CC=gcc-10 ./configure --prefix=/ff/nasm; make -j$J nasm; mkdir -p /ff/nasm/bin; cp nasm /ff/nasm/bin/ ) > /ff/nasm.log 2>&1; fi; export PATH=/ff/nasm/bin:$PATH
if [ ! -f SOURCES.txt ]; then
  g(){ [ -d "$3" ] || git -c advice.detachedHead=false clone -q --depth 1 -b "$2" "$1" "$3"; }
  [ -d ffmpeg-$FF ] || curl -sfL https://ffmpeg.org/releases/ffmpeg-$FF.tar.xz | tar xJ; [ -d lame-$LAME ] || curl -sfL https://downloads.sourceforge.net/project/lame/lame/$LAME/lame-$LAME.tar.gz | tar xz
  g https://bitbucket.org/multicoreware/x265_git.git 4.2 x265; g https://gitlab.com/AOMediaCodec/SVT-AV1.git v4.2.0 svt; [ -d x264 ] || { git clone -q https://code.videolan.org/videolan/x264.git x264 && git -C x264 -c advice.detachedHead=false checkout -q $X264; }
  g https://code.videolan.org/videolan/dav1d.git 1.5.5 dav1d; g https://github.com/xiph/opus.git v1.6.1 opus; g https://github.com/madler/zlib.git v1.3.1 zlib; g https://github.com/FFmpeg/nv-codec-headers.git n13.0.19.1 nv; g https://github.com/georgmartius/vid.stab.git v1.1.1 vidstab
  for d in x264 x265 svt dav1d opus zlib nv vidstab; do echo "$d $(git -C $d rev-parse HEAD)"; done > S; echo "ffmpeg $FF / lame $LAME (release tarballs)" >> S; mv S SOURCES.txt
fi
if [ $A = arm64 ]; then T=aarch64-linux-gnu; CPU=aarch64; X=$T-; H="--host=$T"; else T=x86_64-linux-gnu; CPU=x86_64; X=; H=; fi
export CC=${X}gcc-10 CXX=${X}g++-10; AR=${X}ar; W=/ff/w-$A; P=$W/pfx; O=/ff/$A; mkdir -p $W $P/lib/pkgconfig $P/include; export CFLAGS="-O2 -fPIC" CXXFLAGS="-O2 -fPIC"
cat > $W/tc.cmake <<L
$([ $A = arm64 ] && echo "set(CMAKE_SYSTEM_NAME Linux)
set(CMAKE_SYSTEM_PROCESSOR aarch64)
set(CMAKE_FIND_ROOT_PATH $P /usr/$T)
set(CMAKE_FIND_ROOT_PATH_MODE_PROGRAM NEVER)
set(CMAKE_FIND_ROOT_PATH_MODE_LIBRARY ONLY)
set(CMAKE_FIND_ROOT_PATH_MODE_INCLUDE ONLY)")
set(CMAKE_C_COMPILER $CC)
set(CMAKE_CXX_COMPILER $CXX)
L
printf "[binaries]\nc = '$CC'\ncpp = '$CXX'\nar = '$AR'\nstrip = '${X}strip'\n[host_machine]\nsystem = 'linux'\ncpu_family = '$CPU'\ncpu = '$CPU'\nendian = 'little'\n" > $W/cross.ini
CM="cmake -G Ninja -DCMAKE_TOOLCHAIN_FILE=$W/tc.cmake -DCMAKE_INSTALL_PREFIX=$P -DCMAKE_INSTALL_LIBDIR=lib -DCMAKE_BUILD_TYPE=Release -DBUILD_SHARED_LIBS=OFF -DCMAKE_POSITION_INDEPENDENT_CODE=ON"
cpy(){ rm -rf $W/$1; cp -a /ff/src/$1 $W/$1; cd $W/$1; }; one(){ [ -f $W/$1.ok ] && return; echo "== $1"; ( set -e; b_$1 ) > $W/$1.log 2>&1 & wait $! || { tail -30 $W/$1.log; exit 1; }; touch $W/$1.ok; }
b_nv(){ make -C /ff/src/nv PREFIX=$P install; }
b_zlib(){ cpy zlib; ./configure --static --prefix=$P; make -j$J libz.a; cp libz.a $P/lib; cp zlib.h zconf.h $P/include; printf "prefix=$P\nlibdir=\${prefix}/lib\nincludedir=\${prefix}/include\nName: zlib\nDescription: zlib\nVersion: 1.3.1\nLibs: -L\${libdir} -lz\nCflags: -I\${includedir}\n" > $P/lib/pkgconfig/zlib.pc; }
b_x264(){ cpy x264; [ $A = arm64 ] && export AS=$CC; ./configure $H ${X:+--cross-prefix=$X} --prefix=$P --enable-static --enable-pic --disable-cli --disable-opencl; make -j$J; make install; }
b_x265(){ cpy x265; mkdir -p b8 b10; Q="-G Ninja -DCMAKE_TOOLCHAIN_FILE=$W/tc.cmake -DCMAKE_BUILD_TYPE=Release -DENABLE_SHARED=OFF -DENABLE_CLI=OFF -DENABLE_PIC=ON -DENABLE_LIBNUMA=OFF $([ $A = arm64 ] && echo -DCROSS_COMPILE_ARM64=ON -DENABLE_SVE=OFF -DENABLE_SVE2=OFF)"
  (cd b10; cmake ../source $Q -DHIGH_BIT_DEPTH=ON -DEXPORT_C_API=OFF; ninja -j$J; cp libx265.a ../b8/libx265_main10.a); cd b8; cmake ../source $Q -DCMAKE_INSTALL_PREFIX=$P -DLIB_INSTALL_DIR=lib -DEXTRA_LIB="x265_main10.a" -DEXTRA_LINK_FLAGS=-L. -DLINKED_10BIT=ON; ninja -j$J; mv libx265.a libx265_main.a; printf "CREATE libx265.a\nADDLIB libx265_main.a\nADDLIB libx265_main10.a\nSAVE\nEND\n" | $AR -M; ninja install; }
b_svt(){ cpy svt; mkdir -p b; cd b; $CM .. -DBUILD_APPS=OFF -DBUILD_DEC=OFF -DBUILD_TESTING=OFF -DSVT_AV1_LTO=OFF $([ $A = arm64 ] && echo -DENABLE_SVE=OFF -DENABLE_SVE2=OFF); ninja -j$J install; }
b_dav1d(){ cpy dav1d; meson setup b $([ $A = arm64 ] && echo --cross-file $W/cross.ini) --prefix=$P --libdir=lib --buildtype=release --default-library=static -Denable_tools=false -Denable_tests=false; ninja -j$J -C b install; }
b_opus(){ cpy opus; mkdir -p b; cd b; $CM .. -DOPUS_BUILD_TESTING=OFF -DOPUS_BUILD_PROGRAMS=OFF; ninja -j$J install; }
b_lame(){ rm -rf $W/lame; cp -a /ff/src/lame-$LAME $W/lame; cd $W/lame; cp /usr/share/misc/config.* . 2>/dev/null || true; ./configure $H --prefix=$P --enable-static --disable-shared --disable-frontend --disable-decoder; make -j$J; make install; }
b_vidstab(){ cpy vidstab; mkdir -p b; cd b; $CM .. -DUSE_OMP=OFF $([ $A = arm64 ] && echo "-DSSE2_FOUND=FALSE"); ninja -j$J install; }
b_ffmpeg(){ $CC -O2 -fPIC -fno-builtin -c /src/linux/build/compat.c -o $W/compat.o; rm -rf $W/ff; cp -a /ff/src/ffmpeg-$FF $W/ff; cd $W/ff; sed -i 's/-lgcc_s//g; s/-lgcc_eh//g' $P/lib/pkgconfig/*.pc
  PKG_CONFIG_LIBDIR=$P/lib/pkgconfig ./configure --prefix=$O --arch=$CPU --target-os=linux --enable-cross-compile --host-cc=gcc-10 ${X:+--cross-prefix=$X} --ar=$AR --cc=$CC --cxx=$CXX --pkg-config=pkg-config --pkg-config-flags=--static --enable-shared --disable-static --enable-gpl --enable-version3 --disable-autodetect --disable-doc --disable-debug --disable-network --disable-avdevice --disable-ffplay --enable-pthreads \
    --enable-ffnvcodec --enable-nvenc --enable-nvdec --enable-cuvid --enable-libx264 --enable-libx265 --enable-libsvtav1 --enable-libdav1d --enable-libopus --enable-libmp3lame --enable-libvidstab --enable-zlib --extra-cflags="-I$P/include" --extra-ldflags="$W/compat.o -L$P/lib -static-libgcc -static-libstdc++ -Wl,-rpath,'\$\$\$\$ORIGIN' -Wl,-Bsymbolic" --extra-libs="-Wl,-Bstatic -lstdc++ -Wl,-Bdynamic -lm -lpthread -ldl" || { tail -40 ffbuild/config.log; exit 1; }
  make -j$J; rm -rf $O; make install; ${X}strip --strip-unneeded $O/lib/*.so.*.*.* $O/bin/*; cp COPYING.GPLv3 /ff/src/SOURCES.txt $O/; }
for l in nv zlib x264 x265 svt dav1d opus lame vidstab ffmpeg; do one $l; done; ls -la $O/lib | awk '{print $5,$9}'; objdump -T $O/lib/libav*.so.*.*.* 2>/dev/null | grep -o 'GLIBC_2[0-9.]*' | sort -uV | tail -3
