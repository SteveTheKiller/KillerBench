#!/bin/bash
# Build KillerBench's Linux programs natively and pack them four ways:
#   killerbench_<version>_amd64.deb      for Debian and Ubuntu, installs in /opt/KillerBench
#   killerbench-<version>-1.x86_64.rpm   for Fedora and openSUSE Leap 16, installs in /opt/KillerBench
#   killerbench-<version>-linux-x86_64.tar.gz   a KillerBench folder that runs where it is unpacked
#   killerbench-<version>-x86_64.AppImage       the same folder as one file that runs where it is saved
#   Linux/Package/build-packages.sh <output folder>
# Run it on 64-bit Linux with the .NET 10 SDK, clang, binutils, python3, dpkg-deb, rpmbuild, curl and mksquashfs. The packages ask
# for the newest glibc version the programs use. Building on a newer system can raise that; Linux/OlderGlibc.c keeps it
# at what Ubuntu 22.04 and Debian 12 have, and test-packages.sh refuses a package that needs more.
# The one program that runs as root installs in /usr/libexec/killerbench, belongs to root and can't be changed by anyone else.
# It refuses to work from any other place, so only the .deb and the .rpm carry it and its permissions. The other two say how to
# install a package where a repair needs it.
# No package runs scripts on install or removal; dpkg's and rpm's own triggers pick up the menu entry and icon. The records of
# repairs in /var/lib/killerbench are made by the first repair and outlive the package.
set -euo pipefail
output=$(realpath -m "${1:?Give the folder for the packages.}")
source=$(realpath "$(dirname "$0")/../..")
dotnet=$(command -v dotnet || echo "$HOME/.dotnet/dotnet")
version=$(grep -oP '(?<=<Version>)\d+\.\d+\.\d+(?=</Version>)' "$source/KillerBench.csproj")
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
umask 022

# The window and the helper refuse each other when their versions differ, so a package never holds two. Both say the engine's.
for part in Cli Helper Engine; do
    grep -q "<Version>$version</Version>" "$source/$part.Linux/KillerBench.$part.Linux.csproj" || { echo "$part.Linux isn't version $version." >&2; exit 1; }
done
publish() {
    "$dotnet" publish "$source/$1" -c Release -r linux-x64 "$2" -o "$work/$3" > "$work/publish.log" 2>&1 \
        || { grep -E 'error|rror\(s\)' "$work/publish.log" >&2 || tail -20 "$work/publish.log" >&2; exit 1; }
}
python3 "$source/Linux/translate.py" > "$work/translate.log" || { cat "$work/translate.log" >&2; exit 1; }
publish Linux/KillerBench.Linux.csproj -p:KbNative=true window
publish Cli.Linux/KillerBench.Cli.Linux.csproj -p:PublishAot=true cli
publish Helper.Linux/KillerBench.Helper.Linux.csproj -p:PublishAot=true helper

root=$work/package
app=$root/opt/KillerBench
doc=$root/usr/share/doc/killerbench
mkdir -p "$app" "$doc" "$root/usr/bin" "$root/DEBIAN"
install -m 755 "$work/window/KillerBench" "$work/cli/killerbench-cli" "$app/"
install -m 644 "$work"/window/*.so "$app/"
ln -s /opt/KillerBench/KillerBench "$root/usr/bin/killerbench"
ln -s /opt/KillerBench/killerbench-cli "$root/usr/bin/killerbench-cli"
install -D -m 755 "$work/helper/killerbench-helper" "$root/usr/libexec/killerbench/killerbench-helper"
install -D -m 644 "$source/Helper.Linux/net.thekiller.killerbench.policy" "$root/usr/share/polkit-1/actions/net.thekiller.killerbench.policy"
# The window tells the desktop it is "KillerBench", and the menu entry is found by that name.
install -D -m 644 "$source/Linux/Package/KillerBench.desktop" "$root/usr/share/applications/KillerBench.desktop"
# The app's icon has a picture for each of these sizes but 22, which only Linux panels use. They are PNGs in there already.
icons=$root/usr/share/icons/hicolor
for size in 16 22 24 32 48 64 128 256; do mkdir -p "$icons/${size}x$size/apps"; done
python3 - "$source/Assets/AppIcon.ico" "$icons" 16 24 32 48 64 128 256 <<'EOF'
import struct, sys
ico = open(sys.argv[1], "rb").read()
entries = [struct.unpack_from("<BBBBHHII", ico, 6 + 16 * i) for i in range(struct.unpack_from("<H", ico, 4)[0])]
pictures = {entry[0] or 256: ico[entry[7]:entry[7] + entry[6]] for entry in entries}
for size in sys.argv[3:]:
    open(f"{sys.argv[2]}/{size}x{size}/apps/killerbench.png", "wb").write(pictures[int(size)])
EOF
cp "$source/Linux/Package/killerbench-22.png" "$icons/22x22/apps/killerbench.png"
chmod 644 "$icons"/*/apps/killerbench.png
# The biggest one goes beside the programs in the tarball and the AppImage. Linux/MenuEntry.cs takes the same one.
icon=$icons/256x256/apps/killerbench.png

install -m 644 "$source/LICENSE.txt" "$doc/copyright"
install -m 644 "$source"/Fonts/*OFL.txt "$source"/Fonts/*LICENSE.txt "$doc/"
packages=${NUGET_PACKAGES:-$HOME/.nuget/packages}
for part in skiasharp.nativeassets.linux harfbuzzsharp.nativeassets.linux runtime.linux-x64.microsoft.dotnet.ilcompiler; do
    # A library is listed as "name/version"; the compiler, fetched beside them, as "name": "version".
    used=$(grep -oiP "\"$part(/\K[^\"]+(?=\": *\{)|\": *\"\K[^\"]+)" "$source/Linux/obj/project.assets.json" | head -1 || true)
    # The notices must be the ones of the version that was built, never another cached one.
    [ -n "$used" ] && [ -d "$packages/$part/$used" ] || { echo "The $part version that was built was not found." >&2; exit 1; }
    for notice in "$packages/$part/$used"/LICENSE* "$packages/$part/$used"/THIRD-PARTY-NOTICES*; do
        [ ! -f "$notice" ] || install -m 644 "$notice" "$doc/$part-$(basename "$notice")"
    done
done
# Avalonia's packages name the MIT license without carrying its text, so it is written out with their copyright line.
avalonia_used=$(grep -oiP '"avalonia/\K[^"]+(?=": *\{)' "$source/Linux/obj/project.assets.json" | head -1 || true)
avalonia=$(sed -n 's:.*<copyright>\(.*\)</copyright>.*:\1:p' "$packages/avalonia/$avalonia_used/avalonia.nuspec" 2>/dev/null || true)
[ -n "$avalonia" ] || { echo "Avalonia's copyright line was not found." >&2; exit 1; }
{ printf 'Avalonia\nThe MIT License (MIT)\n%s\n\n' "$avalonia"; sed -n '/^Permission is hereby granted/,$p' "$doc/skiasharp.nativeassets.linux-LICENSE.txt"; } > "$doc/avalonia-LICENSE.txt"

summary="Finds out what is wrong with this computer and repairs it"
# Both packages carry this text. A line with one dot stands for an empty line.
about='KillerBench checks packages, services, disks, startup, the network, devices
and system health, and shows what to do about each problem. It never calls
something healthy that it could not read.
.
Checking changes nothing. A repair shows what it would do first, asks for your
password, runs once and is then checked.
.
The killerbench-cli command does the same in a terminal.'

glibc=$(objdump -T "$app"/KillerBench "$app"/killerbench-cli "$app"/*.so "$root/usr/libexec/killerbench/killerbench-helper" | grep -oP 'GLIBC_\K[0-9.]+' | sort -V | tail -1)
# ICU, OpenSSL and the X11 and Wayland libraries are opened by name while it runs, so nothing in the files lists them.
cat > "$root/DEBIAN/control" <<EOF
Package: killerbench
Version: $version
Architecture: amd64
Maintainer: Steve the Killer <steve@thekiller.net>
Section: admin
Priority: optional
Homepage: https://killerbench.net
Installed-Size: $(du -sk "$root/opt" "$root/usr" | awk '{ total += $1 } END { print total }')
Depends: libc6 (>= $glibc), systemd, polkitd | policykit-1, pkexec | policykit-1, libgcc-s1, libstdc++6, ca-certificates, libfontconfig1, libicu78 | libicu77 | libicu76 | libicu74 | libicu72 | libicu70, libssl3t64 | libssl3, libx11-6, libice6, libsm6, libxcursor1, libxext6, libxfixes3, libxi6, libxrandr2, libxkbcommon0, libwayland-client0, libwayland-cursor0
Recommends: fonts-liberation, xdg-utils
Description: $summary
$(sed 's/^/ /' <<< "$about")
EOF
(cd "$root" && find opt usr -type f -print0 | sort -z | xargs -0 md5sum) > "$root/DEBIAN/md5sums"
mkdir -p "$output"
package=killerbench_${version}_amd64.deb
dpkg-deb --root-owner-group -Zxz --build "$root" "$work/$package" > /dev/null
cp --no-preserve=all "$work/$package" "$output/$package"
echo "$output/$package"

# The RPM carries the same files. Its libraries are named by soname and pkexec by its path, which Fedora and openSUSE Leap 16
# both provide, and rpmbuild adds the glibc and libstdc++ versions it reads from the files themselves.
rpmtop=$work/rpm
mkdir -p "$rpmtop/SPECS" "$rpmtop/RPMS"
icu=$(for n in 78 77 76 75 74 73 72 71 70; do printf 'libicuuc.so.%s()(64bit) or ' "$n"; done)
cat > "$rpmtop/SPECS/killerbench.spec" <<EOF
Name: killerbench
Version: $version
Release: 1
Summary: $summary
License: GPLv3
URL: https://killerbench.net
ExclusiveArch: x86_64
AutoReqProv: yes
%global __provides_exclude_from ^/opt/KillerBench/.*\$
%global __requires_exclude ^lib(SkiaSharp|HarfBuzzSharp)\\\\.so.*\$
%global debug_package %{nil}
%global __strip /bin/true
%global __brp_strip /bin/true
%global __os_install_post %{nil}
Requires: systemd, polkit, /usr/bin/pkexec
Requires: ca-certificates
Requires: (${icu% or })
Requires: libssl.so.3()(64bit), libfontconfig.so.1()(64bit), libX11.so.6()(64bit), libICE.so.6()(64bit), libSM.so.6()(64bit)
Requires: libXcursor.so.1()(64bit), libXext.so.6()(64bit), libXfixes.so.3()(64bit), libXi.so.6()(64bit), libXrandr.so.2()(64bit)
Requires: libxkbcommon.so.0()(64bit), libwayland-client.so.0()(64bit), libwayland-cursor.so.0()(64bit)
Recommends: liberation-fonts, xdg-utils

%description
$(sed 's/^\.$//' <<< "$about")

%install
cp -a "$root/opt" "$root/usr" %{buildroot}/

%files
%defattr(-,root,root,-)
/opt/KillerBench
/usr/bin/killerbench
/usr/bin/killerbench-cli
/usr/libexec/killerbench
/usr/share/applications/KillerBench.desktop
/usr/share/icons/hicolor/*/apps/killerbench.png
/usr/share/polkit-1/actions/net.thekiller.killerbench.policy
%doc /usr/share/doc/killerbench
EOF
rpmbuild --quiet -bb --define "_topdir $rpmtop" --define "_build_id_links none" --define "_buildhost localhost" "$rpmtop/SPECS/killerbench.spec" > "$work/rpm.log" 2>&1 \
    || { cat "$work/rpm.log" >&2; exit 1; }
rpm=killerbench-${version}-1.x86_64.rpm
cp --no-preserve=all "$rpmtop/RPMS/x86_64/$rpm" "$output/$rpm"
echo "$output/$rpm"

# The tarball is one KillerBench folder: the window, the command line, their libraries, the icon and the notices.
# It needs no installing; ./KillerBench starts it where it was unpacked. It has no menu entry, whose Exec would need a full
# path: the window writes one itself (Linux/MenuEntry.cs).
tree=$work/tar/KillerBench
mkdir -p "$tree"
cp -a "$app/." "$tree/"
cp -a "$icon" "$tree/"
cp -a "$doc" "$tree/doc"
tarball=killerbench-${version}-linux-x86_64.tar.gz
tar --owner=0 --group=0 --numeric-owner --sort=name -C "$work/tar" -czf "$work/$tarball" KillerBench
cp --no-preserve=all "$work/$tarball" "$output/$tarball"
echo "$output/$tarball"

# The AppImage is one file that runs where it is saved: the AppImage starter, then a compressed AppDir holding the same
# programs, libraries, menu entry, icon and notices as the tarball. The starter is downloaded on every build and refused
# unless it is the one third_party/AppImage/VENDORING.md names.
command -v mksquashfs > /dev/null || { echo "mksquashfs is missing. Install the squashfs-tools package." >&2; exit 1; }
starter=$work/runtime-x86_64
curl -fsSL -o "$starter" https://github.com/AppImage/type2-runtime/releases/download/20251108/runtime-x86_64
echo "2fca8b443c92510f1483a883f60061ad09b46b978b2631c807cd873a47ec260d  $starter" | sha256sum -c --quiet - \
    || { echo "The AppImage starter is not the one third_party/AppImage/VENDORING.md names." >&2; exit 1; }
appdir=$work/AppDir
mkdir -p "$appdir/usr/lib/killerbench" "$appdir/usr/share"
cp -a "$app/." "$appdir/usr/lib/killerbench/"
cp -a "$root/usr/share/applications" "$root/usr/share/icons" "$root/usr/share/doc" "$appdir/usr/share/"
install -m 644 "$source/third_party/AppImage/LICENSE.txt" "$appdir/usr/share/doc/killerbench/appimage-runtime-LICENSE.txt"
# An AppImage has no fixed path, so its menu entry names the program, and the desktop's AppImage tools put the path in.
sed -e 's|^Exec=/opt/KillerBench/KillerBench|Exec=KillerBench|' -e '/^\[Desktop Entry\]$/a X-AppImage-Version='"$version" \
    "$root/usr/share/applications/KillerBench.desktop" > "$appdir/KillerBench.desktop"
cp -a "$appdir/KillerBench.desktop" "$appdir/usr/share/applications/KillerBench.desktop"
cp -a "$icon" "$appdir/killerbench.png"
ln -s killerbench.png "$appdir/.DirIcon"
install -m 755 "$source/Linux/Package/AppRun" "$appdir/AppRun"
mksquashfs "$appdir" "$work/files" -root-owned -noappend -comp zstd -Xcompression-level 19 -b 1M -no-progress -quiet
appimage=killerbench-${version}-x86_64.AppImage
cat "$starter" "$work/files" > "$work/$appimage"
cp --no-preserve=all "$work/$appimage" "$output/$appimage"
chmod 755 "$output/$appimage"
echo "$output/$appimage"
