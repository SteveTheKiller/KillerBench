#!/bin/bash
# Proves that lab.sh refuses a computer without /etc/killer-test-machine, even when everything else it asks for is right.
# It changes nothing and runs anywhere: lab.sh gets false answers from the functions below, and no repair test is started.
set -uo pipefail
lab=$(dirname "$0")/lab.sh
wrong=0
# What lab.sh would do on a computer called $1, a $2, whose marker file belongs to $3 ("" is no file). Then how it ends.
answer() {
    bash -c '
        computer=$2 kind=$3 owner=$4
        hostname() { echo "$computer"; }
        systemd-detect-virt() { echo "$kind"; }
        stat() { case "${!#}" in *killer-test-machine) [ -n "$owner" ] && echo "$owner" ;; *) echo root ;; esac; }
        cat() { echo "$computer"; }
        id() { echo 1000; }
        sudo() { :; }
        export KILLERBENCH_DISPOSABLE=yes-this-machine-is-disposable
        lab=$1
        set -- --disposable-machine "$computer"
        . "$lab"
        echo "GOES ON as a $place"' answer "$lab" "$1" "$2" "$3" 2>&1
}
expect() {
    local what=$1 wanted=$2 got; shift 2
    got=$(answer "$@")
    if [[ $got == *"$wanted"* ]]; then echo "PASS: $what"; else echo "FAIL: $what ($got)"; wrong=1; fi
}
expect "a virtual machine without the file" "isn't a machine kept for tests" anything kvm ""
expect "a file that isn't root's" "isn't a machine kept for tests" anything kvm somebody
expect "a real computer with the file" "isn't a virtual machine" anything none root
expect "a container's name on a real computer" "isn't a container of the lab" kb-fedora44 none root
expect "a virtual machine with the file" "GOES ON as a machine" anything kvm root
expect "a container of the lab" "GOES ON as a container" kb-fedora44 podman ""
exit $wrong
