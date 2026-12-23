#!/bin/bash
# What every repair test shares. It is read by the tests and not started by itself. First it refuses every computer that
# isn't thrown away or rolled back afterward, and only then it defines how a test speaks.
# For a virtual machine of the lab, after the snapshot was taken:
#   echo NAME | sudo tee /etc/killerbench-disposable
#   KILLERBENCH_DISPOSABLE=yes-this-machine-is-disposable Checks/Linux/TEST.sh --disposable-machine NAME
# Run it from a normal account that may use sudo without a password. KillerBench has to be installed.
set -uo pipefail
name=$(hostname)
refuse() { echo "REFUSED: $1. Nothing was changed." >&2; exit 2; }
[ $# = 2 ] && [ "$1" = --disposable-machine ] && [ "$2" = "$name" ] || refuse "name this computer with --disposable-machine"
[ "${KILLERBENCH_DISPOSABLE:-}" = yes-this-machine-is-disposable ] || refuse "KILLERBENCH_DISPOSABLE isn't set"
case ${name,,} in
    sn03 | sn04) place=machine; [ "$(systemd-detect-virt)" = kvm ] || refuse "this isn't a virtual machine of the lab" ;;
    kb-ubuntu2404 | kb-fedora44 | kb-leap16) place=container; [ "$(systemd-detect-virt --container)" = podman ] || refuse "this isn't a container of the lab" ;;
    *) refuse "$name isn't one of the test machines" ;;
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
finish() {
    sudo rm -f $rules
    [ $failures = 0 ] && echo "ALL PASS on $name, $skipped skipped" || { echo "$failures FAILED on $name, $skipped skipped"; exit 1; }
}
