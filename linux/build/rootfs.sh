#!/bin/bash
# CutSmith 리눅스판의 FFmpeg 과 엔진을 만드는 자리: 오래된 glibc(2.31)의 Ubuntu 20.04 뿌리 폴더. linux-kit-test 의 root 로
#   bash rootfs.sh <깨끗한 focal 뿌리> <만들 자리>
set -e; [ -d "$2/usr" ] || { mkdir -p "$2"; cp -a "$1/." "$2/"; }; R=$2; cp /etc/resolv.conf $R/etc/resolv.conf.tmp 2>/dev/null && mv -f $R/etc/resolv.conf.tmp $R/etc/resolv.conf || true
cat > $R/etc/apt/sources.list <<L
deb http://archive.ubuntu.com/ubuntu focal main universe
deb http://archive.ubuntu.com/ubuntu focal-updates main universe
L
cat > $R/in.sh <<'I'
export DEBIAN_FRONTEND=noninteractive HOME=/root; apt-get update -q; apt-get install -yq --no-install-recommends ca-certificates curl git xz-utils bzip2 make gcc-10 g++-10 gcc-10-aarch64-linux-gnu g++-10-aarch64-linux-gnu nasm meson ninja-build cmake pkg-config autoconf automake libtool patchelf file libpulse-dev
I
unshare -m bash -c 'r=$1; mount -t proc proc $r/proc; mount --rbind /dev $r/dev; exec chroot $r /bin/bash /in.sh' x $R
