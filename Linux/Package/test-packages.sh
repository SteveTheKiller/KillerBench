#!/bin/bash
# Check the killerbench packages without installing anything and without opening the window.
#   Linux/Package/test-packages.sh <folder build-packages.sh wrote to> <version>
set -euo pipefail
folder=$(realpath "$1") version=$2
package=$folder/killerbench_${version}_amd64.deb
rpmfile=$folder/killerbench-${version}-1.x86_64.rpm
tarball=$folder/killerbench-${version}-linux-x86_64.tar.gz
appimage=$folder/killerbench-${version}-x86_64.AppImage
for f in "$package" "$rpmfile" "$tarball" "$appimage"; do [ -f "$f" ] || { echo "FAIL: $f was not built" >&2; exit 1; }; done
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
fail() { echo "FAIL: $1" >&2; exit 1; }
helper=/usr/libexec/killerbench/killerbench-helper

# One line for each file: its permissions, its owner and its name.
safe() {
    if awk '$2 != "root/root" && $2 != "0/0"' "$1" | grep -q .; then fail "$2: a file does not belong to root"; fi
    if awk '$1 !~ /^l/ && (substr($1, 6, 1) == "w" || substr($1, 9, 1) == "w")' "$1" | grep -q .; then fail "$2: another account can change a file"; fi
    # A program that anyone could start as root without a password would be a hole, whatever it checks by itself.
    if awk '$1 ~ /[sS]/' "$1" | grep -q .; then fail "$2: a file is setuid or setgid"; fi
    if grep -qE '\.(dbg|pdb|dll|xml)$' "$1"; then fail "$2: it carries debug files"; fi
    # The first repair makes that folder. The window takes it as a sign that there may be records which only root can read.
    if grep -q 'var/lib/killerbench' "$1"; then fail "$2: it brings the folder of the records along"; fi
}
# A copy that a normal account can change must never bring a program that works as root, nor a permission for one.
loose() { if grep -qE 'killerbench-helper|\.policy|polkit' "$1"; then fail "$2: it carries what works as root"; fi; }
# A new account with no display, so nothing can open.
mkdir -p "$work/home" "$work/elsewhere"
alone() { env -i HOME="$work/home" PATH=/usr/bin:/bin LANG=C.UTF-8 timeout 60 "$@"; }
runs() {
    [ "$(cd "$work/elsewhere" && alone "$1/KillerBench" --version)" = "$version" ] || fail "$2: the window does not answer with its version"
    [ "$(cd "$work/elsewhere" && alone "$1/killerbench-cli" version)" = "$version" ] || fail "$2: the command line does not answer with its version"
    [ -z "$(ls -A "$work/home")" ] || fail "$2: asking for the version left files in the home folder"
}

# ---- .deb ----
dpkg-deb --contents "$package" | awk '{ print $1, $2, $6 }' > "$work/deb-files"
safe "$work/deb-files" "the .deb"
[ "$(dpkg-deb --field "$package" Version)" = "$version" ] || fail "the package version is not $version"
scripts=$(dpkg-deb --ctrl-tarfile "$package" | tar -t | grep -E '/(pre|post)(inst|rm)$' || true)
[ -z "$scripts" ] || fail "the package runs scripts as root: $scripts"
depends=$(dpkg-deb --field "$package" Depends)
# Ubuntu 22.04 has glibc 2.35 and ICU 70, and Debian 12 has glibc 2.36 and ICU 72. The checks work there. Repairs start with Ubuntu 24.04 and Debian 13.
needs=$(sed -n 's/.*libc6 (>= \([0-9.]*\)).*/\1/p' <<< "$depends")
[ -n "$needs" ] && dpkg --compare-versions "$needs" le 2.35 || fail "the programs need glibc ${needs:-of an unknown version}, and Ubuntu 22.04 has 2.35"
for part in pkexec polkitd policykit-1 systemd libicu70 libicu72 libicu76 libicu78 libssl3 libfontconfig1 libx11-6 libwayland-client0; do grep -q "\b$part\b" <<< "$depends" || fail "the package does not ask for $part"; done

root=$work/root
dpkg-deb --extract "$package" "$root"
app=$root/opt/KillerBench
[ "$(readlink "$root/usr/bin/killerbench")" = /opt/KillerBench/KillerBench ] || fail "killerbench is not on the PATH"
[ "$(readlink "$root/usr/bin/killerbench-cli")" = /opt/KillerBench/killerbench-cli ] || fail "killerbench-cli is not on the PATH"
runs "$app" "the .deb"
[ "$(alone "$app/killerbench-cli" checks | grep -c '\.')" -ge 46 ] || fail "the command line does not list its checks"
for library in libSkiaSharp.so libHarfBuzzSharp.so; do [ -s "$app/$library" ] || fail "$library is missing"; done

entry=$root/usr/share/applications/KillerBench.desktop
! command -v desktop-file-validate > /dev/null || desktop-file-validate "$entry" || fail "the menu entry is not valid"
[ -x "$root$(sed -n 's/^Exec=//p' "$entry")" ] || fail "the menu entry starts a program that is not in the package"
# Panels and menus take the picture of their own size, and one that is missing is shrunk from the next larger one.
for size in 16 22 24 32 48 64 128 256; do
    icon=$root/usr/share/icons/hicolor/${size}x$size/apps/$(sed -n 's/^Icon=//p' "$entry").png
    # A PNG says its width and height behind sixteen bytes.
    [ -f "$icon" ] && [ "$(od -An -tx1 -N24 "$icon" | tr -d ' \n')" = "89504e470d0a1a0a0000000d49484452$(printf '%08x%08x' "$size" "$size")" ] || fail "the menu entry's icon is missing or is not $size pixels wide"
done

# Here the helper is neither root nor in its place, so it has to refuse everything, and never with the numbers of the password box.
[ -x "$root$helper" ] || fail "the helper is not where it has to be"
code=0; answer=$(echo '{}' | "$root$helper" repair) || code=$?
[ "$code" = 0 ] && grep -q '"Kind":"Refused"' <<< "$answer" || fail "the helper does not refuse outside of its place: $code $answer"
# Two permissions for this one program, both with the password of an administrator every time.
policy=$root/usr/share/polkit-1/actions/net.thekiller.killerbench.policy
[ -f "$policy" ] || fail "the permission file is missing"
[ "$(grep -c "exec.path\">$helper<" "$policy")" = 2 ] || fail "the permissions are not for the installed helper"
for word in look repair; do grep -q "exec.argv1\">$word<" "$policy" || fail "there is no permission to $word"; done
[ "$(grep -cE '<allow_(any|inactive|active)>' "$policy")" = 6 ] && [ "$(grep -cE '<allow_(any|inactive|active)>auth_admin</allow_' "$policy")" = 6 ] || fail "a permission does not ask for the password every time"

doc=$root/usr/share/doc/killerbench
notices() {
    [ -s "$1/copyright" ] || fail "$2: the license is missing"
    for part in skiasharp harfbuzzsharp ilcompiler; do ls "$1" | grep -qi "$part.*notices" || fail "$2: the third-party notices for $part are missing"; done
    for font in KillerSans-OFL Lacquer-OFL Punktype-LICENSE; do [ -s "$1/$font.txt" ] || fail "$2: $font.txt is missing"; done
    grep -q "Copyright.*Avalonia" "$1/avalonia-LICENSE.txt" && grep -q "WITHOUT WARRANTY" "$1/avalonia-LICENSE.txt" || fail "$2: Avalonia's license is incomplete"
}
notices "$doc" "the .deb"
echo "PASS: the .deb is complete, belongs to root, runs no scripts, and its helper works only as root from its own place."

# ---- .rpm ----
# It holds the same files. A Debian or Ubuntu builder has no RPM database, so queries use an empty one of their own.
mkdir "$work/rpmdb"
rpm() { command rpm --dbpath "$work/rpmdb" "$@"; }
[ "$(rpm -qp --qf '%{VERSION}' "$rpmfile")" = "$version" ] || fail "the RPM version is not $version"
[ -z "$(rpm -qp --scripts "$rpmfile")" ] || fail "the RPM runs scripts: $(rpm -qp --scripts "$rpmfile")"
rpm -qp --qf '[%{FILEMODES:perms} %{FILEUSERNAME}/%{FILEGROUPNAME} %{FILENAMES}\n]' "$rpmfile" > "$work/rpm-files"
safe "$work/rpm-files" "the RPM"
(cd "$root" && find opt usr ! -type d | sed 's:^:/:' | sort) > "$work/deb-list"
# These folders belong to the package, so they go with it.
own='/opt/KillerBench|/usr/libexec/killerbench|/usr/share/doc/killerbench'
[ "$(awk '{ print $3 }' "$work/rpm-files" | grep -cxE "$own")" = 3 ] || fail "the RPM leaves folders behind when it is removed"
awk '{ print $3 }' "$work/rpm-files" | grep -vxE "$own" | sort > "$work/rpm-list"
diff "$work/deb-list" "$work/rpm-list" > "$work/list-diff" || fail "the RPM and the .deb hold different files: $(cat "$work/list-diff")"
rpm -qp --requires "$rpmfile" > "$work/rpm-requires"
rneeds=$(grep -oP 'GLIBC_\K[0-9.]+' "$work/rpm-requires" | sort -V | tail -1)
dpkg --compare-versions "${rneeds:-9}" le 2.35 || fail "the RPM needs glibc ${rneeds:-of an unknown version}"
grep -q 'libicuuc.so.70' "$work/rpm-requires" && grep -q 'libicuuc.so.78' "$work/rpm-requires" || fail "the RPM does not accept ICU 70 to 78"
for part in /usr/bin/pkexec polkit systemd; do grep -qx "$part" "$work/rpm-requires" || fail "the RPM does not ask for $part"; done
if grep -qi 'skiasharp\|harfbuzzsharp' "$work/rpm-requires"; then fail "the RPM asks for a library it carries itself"; fi
if rpm -qp --provides "$rpmfile" | grep -qi 'skiasharp\|harfbuzzsharp'; then fail "the RPM offers its own libraries to other programs"; fi
mkdir "$work/rpmroot"
(cd "$work/rpmroot" && rpm2cpio "$rpmfile" | cpio -idm --quiet)
while read -r f; do
    [ -L "$root$f" ] && [ "$(readlink "$root$f")" = "$(readlink "$work/rpmroot$f")" ] || cmp -s "$root$f" "$work/rpmroot$f" || fail "$f differs between the RPM and the .deb"
done < "$work/deb-list"
echo "PASS: the RPM holds the .deb's files, belongs to root, runs no scripts, and its requirements are portable."

# ---- .tar.gz ----
# One KillerBench folder that runs from wherever it is unpacked. Its repairs that need the password lead to the packages.
tar -tvzf "$tarball" | awk '{ print $1, $2, $6 }' > "$work/tar-files"
safe "$work/tar-files" "the tarball"
loose "$work/tar-files" "the tarball"
if awk '{ print $3 }' "$work/tar-files" | grep -v '^KillerBench/' | grep -q .; then fail "the tarball has files outside its KillerBench folder"; fi
mkdir "$work/untar"
tar -xzf "$tarball" -C "$work/untar"
unpacked=$work/untar/KillerBench
for f in $(cd "$app" && ls); do cmp -s "$app/$f" "$unpacked/$f" || fail "$f differs between the tarball and the .deb"; done
cmp -s "$icon" "$unpacked/killerbench.png" || fail "the tarball has no icon"
[ ! -e "$unpacked/KillerBench.desktop" ] || fail "the tarball has a menu entry that points at /opt"
runs "$unpacked" "the tarball"
notices "$unpacked/doc" "the tarball"
echo "PASS: the tarball is one KillerBench folder with the window and the command line, and nothing in it works as root."

# ---- AppImage ----
[ -x "$appimage" ] || fail "the AppImage is not executable"
[ "$(od -An -tx1 -N4 "$appimage" | tr -d ' ')" = 7f454c46 ] || fail "the AppImage does not start with its starter"
(cd "$work" && "$appimage" --appimage-extract > /dev/null) || fail "the AppImage did not unpack"
squash=$work/squashfs-root
find "$squash" -printf '%M root/root %P\n' > "$work/appimage-files"
safe "$work/appimage-files" "the AppImage"
loose "$work/appimage-files" "the AppImage"
for f in $(cd "$app" && ls); do cmp -s "$app/$f" "$squash/usr/lib/killerbench/$f" || fail "$f differs between the AppImage and the .deb"; done
aentry=$squash/KillerBench.desktop
grep -qx 'Exec=KillerBench' "$aentry" || fail "the AppImage menu entry starts a fixed path"
grep -qx "X-AppImage-Version=$version" "$aentry" || fail "the AppImage version is not in its menu entry"
cmp -s "$icon" "$squash/killerbench.png" && [ -L "$squash/.DirIcon" ] || fail "the AppImage has no icon"
notices "$squash/usr/share/doc/killerbench" "the AppImage"
[ -s "$squash/usr/share/doc/killerbench/appimage-runtime-LICENSE.txt" ] || fail "the license of the AppImage's starter is missing"
[ "$(alone "$squash/AppRun" --version)" = "$version" ] || fail "the AppImage does not answer with its version"
# The command line is in the same file, behind "cli" or behind a link to it that is called killerbench-cli.
[ "$(alone "$squash/AppRun" cli checks)" = "$(alone "$app/killerbench-cli" checks)" ] || fail "the AppImage's command line does not answer to cli"
[ "$(alone env ARGV0=./killerbench-cli "$squash/AppRun" checks)" = "$(alone "$app/killerbench-cli" checks)" ] || fail "the AppImage's command line does not answer to its name"
echo "PASS: the AppImage holds the window and the command line, its menu entry, icon and licenses, and nothing in it works as root."
