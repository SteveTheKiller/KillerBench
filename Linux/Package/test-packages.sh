#!/bin/bash
# Check the killerbench package without installing anything.
#   Linux/Package/test-packages.sh <folder build-packages.sh wrote to> <version>
set -euo pipefail
version=$2
package=$(realpath "$1")/killerbench_${version}_amd64.deb
[ -f "$package" ] || { echo "FAIL: $package was not built" >&2; exit 1; }
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
fail() { echo "FAIL: $1" >&2; exit 1; }

dpkg-deb --contents "$package" > "$work/contents"
if awk '$2 != "root/root"' "$work/contents" | grep -q .; then fail "a packaged file does not belong to root"; fi
if awk '$1 !~ /^l/ && (substr($1, 6, 1) == "w" || substr($1, 9, 1) == "w")' "$work/contents" | grep -q .; then fail "another account can change a packaged file"; fi
# A program that anyone could start as root without a password would be a hole, whatever it checks by itself.
if awk '$1 ~ /[sS]/' "$work/contents" | grep -q .; then fail "a packaged file is setuid or setgid"; fi
if grep -qE '\.(dbg|pdb|xml)$' "$work/contents"; then fail "the package carries debug files"; fi
[ "$(dpkg-deb --field "$package" Version)" = "$version" ] || fail "the package version is not $version"
scripts=$(dpkg-deb --ctrl-tarfile "$package" | tar -t | grep -E '/(pre|post)(inst|rm)$' || true)
[ -z "$scripts" ] || fail "the package runs scripts as root: $scripts"
depends=$(dpkg-deb --field "$package" Depends)
# Ubuntu 24.04 has glibc 2.39 and is the oldest system with repairs.
needs=$(sed -n 's/.*libc6 (>= \([0-9.]*\)).*/\1/p' <<< "$depends")
[ -n "$needs" ] && dpkg --compare-versions "$needs" le 2.39 || fail "the programs need glibc ${needs:-of an unknown version}, and Ubuntu 24.04 has 2.39"
for part in pkexec polkitd systemd; do grep -q "\b$part\b" <<< "$depends" || fail "the package does not ask for $part"; done

root=$work/root
dpkg-deb --extract "$package" "$root"
helper=/usr/libexec/killerbench/killerbench-helper
[ -x "$root$helper" ] || fail "the helper is not where it has to be"
[ "$(readlink "$root/usr/bin/killerbench-cli")" = /opt/KillerBench/killerbench-cli ] || fail "killerbench-cli is not on the PATH"
[ "$("$root/opt/KillerBench/killerbench-cli" version)" = "$version" ] || fail "the command line does not answer with its version"
# Here it is neither root nor in its place, so it has to refuse everything, and never with the numbers of the password box.
code=0; answer=$(echo '{}' | "$root$helper" repair) || code=$?
[ "$code" = 0 ] && grep -q '"Kind":"Refused"' <<< "$answer" || fail "the helper does not refuse outside of its place: $code $answer"
[ -s "$root/usr/share/doc/killerbench/copyright" ] || fail "the license is missing"
ls "$root/usr/share/doc/killerbench" | grep -qi 'dotnet-third-party-notices' || fail "the notices of .NET are missing"

# Two permissions for this one program, both with the password of an administrator every time.
policy=$root/usr/share/polkit-1/actions/net.thekiller.killerbench.policy
[ -f "$policy" ] || fail "the permission file is missing"
[ "$(grep -c "exec.path\">$helper<" "$policy")" = 2 ] || fail "the permissions are not for the installed helper"
for word in look repair; do grep -q "exec.argv1\">$word<" "$policy" || fail "there is no permission to $word"; done
[ "$(grep -cE '<allow_(any|inactive|active)>' "$policy")" = 6 ] && [ "$(grep -cE '<allow_(any|inactive|active)>auth_admin</allow_' "$policy")" = 6 ] || fail "a permission does not ask for the password every time"
echo "PASS: the .deb is complete, belongs to root, runs no scripts, and its helper works only as root from its own place."
