#!/bin/bash
# Build KillerBench's Linux programs natively and pack them:
#   killerbench_<version>_amd64.deb   for Debian and Ubuntu
#   Linux/Package/build-packages.sh <output folder>
# Run it on 64-bit Linux with the .NET 10 SDK, clang, binutils and dpkg-deb.
# The command line installs in /opt/KillerBench. The one program that runs as root installs in /usr/libexec/killerbench,
# belongs to root and can't be changed by anyone else. It refuses to work from any other place.
# The package runs no scripts on install or removal. The records of repairs in /var/lib/killerbench outlive it.
set -euo pipefail
output=$(realpath -m "${1:?Give the folder for the package.}")
source=$(realpath "$(dirname "$0")/../..")
dotnet=$(command -v dotnet || echo "$HOME/.dotnet/dotnet")
version=$(grep -oP '(?<=<Version>)\d+\.\d+\.\d+(?=</Version>)' "$source/Cli.Linux/KillerBench.Cli.Linux.csproj")
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
umask 022

for part in Cli Helper; do
    # The window and the helper refuse each other when their versions differ, so a package never holds two.
    grep -q "<Version>$version</Version>" "$source/$part.Linux/KillerBench.$part.Linux.csproj" || { echo "$part.Linux isn't version $version." >&2; exit 1; }
    "$dotnet" publish "$source/$part.Linux/KillerBench.$part.Linux.csproj" -c Release -r linux-x64 -p:PublishAot=true -o "$work/$part" > "$work/publish.log" 2>&1 \
        || { grep -E 'error|rror\(s\)' "$work/publish.log" >&2 || tail -20 "$work/publish.log" >&2; exit 1; }
done

root=$work/package
doc=$root/usr/share/doc/killerbench
mkdir -p "$root/opt/KillerBench" "$doc" "$root/usr/bin" "$root/DEBIAN"
install -m 755 "$work/Cli/killerbench-cli" "$root/opt/KillerBench/killerbench-cli"
ln -s /opt/KillerBench/killerbench-cli "$root/usr/bin/killerbench-cli"
install -D -m 755 "$work/Helper/killerbench-helper" "$root/usr/libexec/killerbench/killerbench-helper"
install -D -m 644 "$source/Helper.Linux/net.thekiller.killerbench.policy" "$root/usr/share/polkit-1/actions/net.thekiller.killerbench.policy"
install -m 644 "$source/LICENSE.txt" "$doc/copyright"
compiler=${NUGET_PACKAGES:-$HOME/.nuget/packages}/runtime.linux-x64.microsoft.dotnet.ilcompiler
compiler=$compiler/$(ls "$compiler" | sort -V | tail -1)
for notice in "$compiler"/LICENSE* "$compiler"/THIRD-PARTY-NOTICES*; do
    [ ! -f "$notice" ] || install -m 644 "$notice" "$doc/dotnet-$(basename "$notice")"
done

glibc=$(objdump -T "$root/opt/KillerBench/killerbench-cli" "$root/usr/libexec/killerbench/killerbench-helper" | grep -oP 'GLIBC_\K[0-9.]+' | sort -V | tail -1)
cat > "$root/DEBIAN/control" <<EOF
Package: killerbench
Version: $version
Architecture: amd64
Maintainer: Steve the Killer <steve@thekiller.net>
Section: admin
Priority: optional
Homepage: https://killerbench.net
Installed-Size: $(du -sk "$root/opt" "$root/usr" | awk '{ total += $1 } END { print total }')
Depends: libc6 (>= $glibc), systemd, polkitd | policykit-1, pkexec | policykit-1
Description: Finds out what is wrong with this computer
 KillerBench checks packages, services, disks, startup, the network, devices
 and system health, and shows what to do about each problem. It never calls
 something healthy that it couldn't read.
 .
 Checking changes nothing. A repair shows what it would do first, asks for your
 password, runs once and is then checked.
EOF
(cd "$root" && find opt usr -type f -print0 | sort -z | xargs -0 md5sum) > "$root/DEBIAN/md5sums"
mkdir -p "$output"
package=killerbench_${version}_amd64.deb
dpkg-deb --root-owner-group -Zxz --build "$root" "$work/$package" > /dev/null
cp --no-preserve=all "$work/$package" "$output/$package"
echo "$output/$package"
