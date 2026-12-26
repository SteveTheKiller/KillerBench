#!/bin/bash
# Tests the repairs on the systems that have no lab machine of their own: Ubuntu 24.04, Fedora 44 and openSUSE Leap 16, each in a
# container that is thrown away afterward. It starts on a lab machine, under the same lock, and takes the programs from the
# package that is installed there. The last words of each line below name the tests. lab.sh says where it may run.
# shellcheck source=lab.sh
. "$(dirname "$0")/lab.sh" || exit 2
[ "$place" = machine ] || refuse "a container starts no containers"
folder=$(realpath "$(dirname "$0")")
command -v podman > /dev/null || sudo DEBIAN_FRONTEND=noninteractive apt-get install -y -q podman > /dev/null 2>&1
command -v podman > /dev/null || { fail "podman can't be installed"; finish; }

container() {
    local host=$1 image=$2 packages=$3 work file; shift 3
    echo "== $host, made from $image"
    work=$(mktemp -d)
    printf 'FROM %s\nRUN %s\nRUN useradd --create-home kb && echo "kb ALL=(ALL) NOPASSWD: ALL" > /etc/sudoers.d/kb && chmod 440 /etc/sudoers.d/kb\nCMD ["/usr/lib/systemd/systemd"]\n' "$image" "$packages" > "$work/Containerfile"
    if ! sudo podman build --quiet --tag "$host" "$work" > "$work/build.log" 2>&1; then
        tail -5 "$work/build.log"; fail "$host can't be made"; rm -r "$work"; return
    fi
    rm -r "$work"
    # Podman would mount its own /etc/resolv.conf, and nothing could replace that. systemd-resolved doesn't start without NET_RAW.
    sudo podman run --detach --systemd=always --dns=none --cap-add=NET_RAW --name "$host" --hostname "$host" "$host" > /dev/null
    grep '^nameserver' /etc/resolv.conf | sudo podman exec --interactive "$host" sh -c 'rm -f /etc/resolv.conf && cat > /etc/resolv.conf'
    is "$host: its DNS settings are a file of its own" 0 $?
    sudo podman exec "$host" timeout 60 systemctl is-system-running --wait
    sudo podman exec "$host" mkdir -p "$(dirname $helper)" /home/kb/checks
    sudo podman cp /opt/KillerBench/killerbench-cli "$host:/usr/bin/killerbench-cli"
    sudo podman cp $helper "$host:$helper"
    for file in lab.sh "$@"; do sudo podman cp "$folder/$file" "$host:/home/kb/checks/$file"; done
    sudo podman exec "$host" sh -c "chown root:root /usr/bin/killerbench-cli $helper && chmod 755 /usr/bin/killerbench-cli $helper && echo $host > /etc/killerbench-disposable"
    for file in "$@"; do
        sudo podman exec --user kb --env HOME=/home/kb --env KILLERBENCH_DISPOSABLE="$KILLERBENCH_DISPOSABLE" --workdir /home/kb "$host" bash "checks/$file" --disposable-machine "$host"
        is "$host: every repair in $file works" 0 $?
    done
    sudo podman rm --force "$host" > /dev/null; sudo podman rmi --force "$host" > /dev/null
}

container kb-ubuntu2404 docker.io/library/ubuntu:24.04 "apt-get update && DEBIAN_FRONTEND=noninteractive apt-get install -y systemd systemd-sysv dbus sudo python3 cups cups-client procps iproute2" test-package-repairs.sh test-everyday.sh
container kb-fedora44 registry.fedoraproject.org/fedora:44 "dnf install -y systemd dbus sudo python3 cups util-linux procps-ng findutils hostname gawk iproute" test-rpm-repairs.sh test-everyday.sh
container kb-leap16 registry.opensuse.org/opensuse/leap:16.1 "zypper --non-interactive install systemd dbus-1 sudo python3 cups cups-client util-linux procps findutils hostname gawk iproute2" test-rpm-repairs.sh test-everyday.sh
finish
