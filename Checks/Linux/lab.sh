#!/bin/bash
# What every repair test shares. It is read by the tests and not started by itself. First it refuses every computer that
# isn't thrown away or rolled back afterward, and only then it defines how a test speaks.
# A virtual machine of the lab has the file /etc/killer-test-machine, which a person made there as root. lab-refuses.sh proves
# that nothing goes on without it. After the snapshot was taken:
#   echo NAME | sudo tee /etc/killerbench-disposable
#   KILLERBENCH_DISPOSABLE=yes-this-machine-is-disposable Checks/Linux/TEST.sh --disposable-machine NAME
# Run it from a normal account that may use sudo without a password. KillerBench has to be installed.
set -uo pipefail
name=$(hostname)
refuse() { echo "REFUSED: $1. Nothing was changed." >&2; exit 2; }
[ $# = 2 ] && [ "$1" = --disposable-machine ] && [ "$2" = "$name" ] || refuse "name this computer with --disposable-machine"
[ "${KILLERBENCH_DISPOSABLE:-}" = yes-this-machine-is-disposable ] || refuse "KILLERBENCH_DISPOSABLE isn't set"
case ${name,,} in
    kb-ubuntu2404 | kb-fedora44 | kb-leap16) place=container; [ "$(systemd-detect-virt --container)" = podman ] || refuse "this isn't a container of the lab" ;;
    *) place=machine; [ "$(stat -c %U /etc/killer-test-machine 2> /dev/null)" = root ] || refuse "$name isn't a machine kept for tests"
        [ "$(systemd-detect-virt)" = kvm ] || refuse "this isn't a virtual machine of the lab" ;;
esac
[ "$(stat -c %U /etc/killerbench-disposable 2> /dev/null)" = root ] && [ "$(cat /etc/killerbench-disposable)" = "$name" ] || refuse "the marker for the snapshot is missing"
[ "$(id -u)" != 0 ] && sudo -n true || refuse "it needs a normal account with sudo"

export LC_ALL=C.UTF-8
export cli=killerbench-cli helper=/usr/libexec/killerbench/killerbench-helper records=/var/lib/killerbench own=$HOME/.local/share/KillerBench/Repairs place
rules=/etc/polkit-1/rules.d/00-killerbench-test.rules
failures=0 skipped=0
pass() { echo "PASS: $1"; }
fail() { echo "FAIL: $1"; failures=$((failures + 1)); }
skip() { echo "SKIPPED: $1"; skipped=$((skipped + 1)); }
is() { if [ "$2" = "$3" ]; then pass "$1"; else fail "$1 (wanted '$2', got '$3')"; fi; }
has() { if grep -qF -- "$2" <<< "$3"; then pass "$1"; else fail "$1 (no '$2' in: $3)"; fi; }
run() { out=$("$@" 2>&1); code=$?; echo "\$ $* [$code]"; sed 's/^/    /' <<< "$out"; }
# Records that nothing has confirmed: those of root, or with "own" those of this account.
open() { if [ "${1:-}" = own ]; then find "$own/records" -name '*.pending.json' 2> /dev/null; else sudo find $records/records -name '*.pending.json' 2> /dev/null; fi | wc -l; }
# What the password box would answer, so this runs without a person: YES or NO for each of the two permissions.
allow() {
    [ -d "$(dirname $rules)" ] || return 0
    printf 'polkit.addRule(function(action, subject) {\n if (action.id == "net.thekiller.killerbench.look") return polkit.Result.%s;\n if (action.id == "net.thekiller.killerbench.repair") return polkit.Result.%s;\n if (action.id == "org.freedesktop.policykit.exec") return polkit.Result.NO;\n});\n' "$1" "$2" | sudo tee $rules > /dev/null
    sleep 3
}
# Who asks for a repair: root by way of the password box, or with sudo in a container, which has no such box. Or the person.
root() { if [ "$place" = container ]; then sudo "$@"; else "$@"; fi; }
person() { "$@"; }
who=root
opened() { echo $(($(open) + $(open own))); }
install() {
    if command -v apt-get > /dev/null; then sudo DEBIAN_FRONTEND=noninteractive apt-get install -y -q "$@"
    elif command -v dnf > /dev/null; then sudo dnf install -y -q "$@"
    else sudo zypper --non-interactive --quiet install "$@"; fi > /dev/null 2>&1
}
finds() { run $cli check "$1"; has "$1 leads to the repair" "repair $2" "$out"; }
fixes() {
    local what=$1; shift
    run $who $cli repair "$@" --execute
    is "$what: the repair ends with 0" 0 $code
    has "$what: it is proven" "Repaired." "$out"
    is "$what: nothing stays open" 0 "$(opened)"
}
# A repair that can't help: it says why, and its record stays until a person closes it.
stays() {
    local what=$1 says=$2 record close; shift 2
    run $who $cli repair "$@" --execute
    is "$what: it isn't called repaired" 3 $code
    has "$what: it says why" "$says" "$out"
    run $who $cli review
    record=$(grep -oE '[0-9A-F]{64}' <<< "$out" | head -1)
    run $who $cli review "$record"
    close=$(grep -oE 'review [0-9A-F]{64} --close [0-9A-F]{64}' <<< "$out")
    # shellcheck disable=SC2086
    run $who $cli $close
    is "$what: a person closes it" 0 "$(opened)"
}
# A repair that isn't even started: it says why, and there is nothing to close.
refuses() {
    local what=$1 says=$2; shift 2
    run $who $cli repair "$@" --execute
    is "$what: nothing is started" 3 $code
    has "$what: it says why" "$says" "$out"
    is "$what: nothing stays open" 0 "$(opened)"
}
undo() { bash -c "$($cli repair "$@" | sed -n 's/.*Take it back with: //p')"; }

# Makes a small package for dpkg in $debs: its name, its version, more lines about it, and what its setup script does.
package() {
    local work; work=$(mktemp -d); chmod 755 "$work"
    mkdir -p "$work/DEBIAN" "$work/etc" "$work/usr/lib/$1"
    echo "setting of $2" > "$work/etc/$1.conf"; echo "/etc/$1.conf" > "$work/DEBIAN/conffiles"
    echo "program of $2" > "$work/usr/lib/$1/program"; (cd "$work" && md5sum "usr/lib/$1/program" > DEBIAN/md5sums)
    printf 'Package: %s\nVersion: %s\nArchitecture: all\nMaintainer: KillerBench <lab@example.invalid>\nDescription: made by a test\n%s' "$1" "$2" "${3:-}" > "$work/DEBIAN/control"
    printf '#!/bin/sh\nset -e\n[ "$1" = configure ] || exit 0\n%s\n' "${4:-true}" > "$work/DEBIAN/postinst"; chmod 755 "$work/DEBIAN/postinst"
    dpkg-deb --root-owner-group --build "$work" "$debs/$1_$2.deb" > /dev/null; rm -r "$work"
}
# ii is completely installed, iU is unpacked, iF failed while it was set up.
state() { dpkg-query --show --showformat='${db:Status-Abbrev}' "$1" 2> /dev/null | tr -d ' '; }
finish() {
    sudo rm -f $rules
    [ $failures = 0 ] && echo "ALL PASS on $name, $skipped skipped" || { echo "$failures FAILED on $name, $skipped skipped"; exit 1; }
}
