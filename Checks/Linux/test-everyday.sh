#!/bin/bash
# Causes each everyday problem on purpose, repairs it with the installed KillerBench, and looks at the system itself whether
# it is gone. lab.sh says where it may run. In a container only what needs no kernel, network or hardware of its own is tried.
# shellcheck source=lab.sh
. "$(dirname "$0")/lab.sh" || exit 2

service() {
    echo "== A failed service"
    printf '[Service]\nExecStart=/bin/sh -c "test -e /run/kb-ready && exec sleep 3600; exit 7"\n' | sudo tee /etc/systemd/system/kb-test.service > /dev/null
    printf '[Service]\nType=oneshot\nExecStart=/usr/bin/test -e /run/kb-ready\n' | sudo tee /etc/systemd/system/kb-once.service > /dev/null
    sudo rm -f /run/kb-ready; sudo systemctl daemon-reload; sudo systemctl start kb-test.service; sudo systemctl start kb-once.service 2> /dev/null; sleep 1
    finds services.failed services.restart
    stays "a service whose cause is still there" "failed again" services.restart --option service=kb-test.service
    # While a service has failed there is a list, and the message bus isn't on it.
    run $who $cli repair services.restart --option service=dbus.service --execute
    is "the message bus can't be picked" 3 $code
    sudo touch /run/kb-ready
    fixes "a service" services.restart --option service=kb-test.service
    is "it really runs" active "$(systemctl is-active kb-test.service)"
    fixes "a service that runs once" services.restart --option service=kb-once.service
    is "it ended without an error" success "$(systemctl show --property=Result --value kb-once.service)"
}

printing() {
    echo "== A paused printer and a stuck job"
    command -v lpstat > /dev/null || install cups cups-client || install cups || { skip "CUPS can't be installed"; return; }
    command -v python3 > /dev/null || install python3
    sudo systemctl start cups.service; sleep 2
    python3 -c '
import socket
s = socket.create_server(("127.0.0.1", 9100))
while True:
    c, _ = s.accept()
    while c.recv(65536): pass
    c.close()' & local listener=$!
    sudo lpadmin -p KBTest -E -v socket://127.0.0.1:9100 -m raw 2> /dev/null
    sudo cupsdisable -r "Out of paper" KBTest
    echo one | lp -d KBTest > /dev/null; echo two | lp -d KBTest > /dev/null
    finds devices.printing devices.printer-resume
    fixes "a stuck job" devices.print-job-cancel --option "job=$(lpstat -o | awk 'NR == 1 { print $1 }')"
    is "the other job is still there" 1 "$(lpstat -o | wc -l)"
    fixes "a paused printer" devices.printer-resume --option printer=KBTest
    sleep 5
    is "the waiting job is printed" 0 "$(lpstat -o | wc -l)"
    undo devices.printer-resume --option printer=KBTest
    kill $listener
}

signin() {
    echo "== A sign-in file of root"
    who=person
    rm -rf ~/.Xauthority; echo x | sudo tee ~/.Xauthority > /dev/null
    finds system.sign-in-files system.sign-in-files-aside
    local back; back=$($cli repair system.sign-in-files-aside --option file=.Xauthority | sed -n 's/.*Take it back with: //p')
    fixes "a sign-in file" system.sign-in-files-aside --option file=.Xauthority
    [ -e ~/.Xauthority ] && fail "the name is free" || pass "the name is free"
    bash -c "$back"
    is "it can be put back" root "$(stat -c %U ~/.Xauthority)"
    run sudo $cli repair system.sign-in-files-aside --option file=.Xauthority --execute
    is "root is sent away" 2 $code
    rm -f ~/.Xauthority
    who=root
}

log() {
    echo "== A large log"
    sudo mkdir -p /etc/systemd/journald.conf.d
    printf '[Journal]\nStorage=persistent\nRateLimitIntervalSec=0\nSystemMaxUse=2G\n' | sudo tee /etc/systemd/journald.conf.d/kb.conf > /dev/null
    sudo systemctl restart systemd-journald.service
    head -c 450M /dev/urandom | base64 -w 4000 | systemd-cat -t kb-test
    sudo journalctl --sync
    local folder; folder=/var/log/journal/$(cat /etc/machine-id)
    du -sm "$folder"
    fixes "a large log" system.log-shrink --option size=200M
    local left; left=$(sudo find "$folder" -name '*@*' -printf '%s\n' | awk '{ sum += $1 } END { print int(sum / 1048576) }')
    if [ "$left" -le 200 ]; then pass "the finished parts take $left MB"; else fail "the finished parts still take $left MB"; fi
    is "the log still works" kb-after "$(echo kb-after | systemd-cat -t kb; sleep 1; sudo journalctl -t kb -n 1 -o cat)"
}

leftovers() {
    echo "== Crash files, trash and previews"
    sudo mkdir -p /var/crash/202612230900 /var/lib/systemd/coredump
    sudo sh -c 'echo x > /var/crash/_usr_bin_kb.1000.crash; echo x > /var/crash/202612230900/vmcore; echo x > /var/lib/systemd/coredump/core.kb.1000.zst'
    fixes "crash reports" storage.crash-files --option from=apport
    fixes "memory of crashed programs" storage.crash-files --option from=systemd
    is "what the kernel left stays" x "$(sudo cat /var/crash/202612230900/vmcore)"
    who=person
    local trash=~/.local/share/Trash
    mkdir -p $trash/files/deep/er $trash/info ~/.cache/thumbnails/normal ~/kb-outside
    echo keep > ~/kb-outside/keep; ln -sfn ~/kb-outside $trash/files/link; echo x > $trash/files/deep/er/a; echo x > "$trash/info/deep.trashinfo"; echo x > ~/.cache/thumbnails/normal/1.png
    fixes "the trash" storage.leftovers --option what=trash
    is "nothing is left in the trash" 0 "$(find $trash -mindepth 2 | wc -l)"
    is "what a link in it leads to stays" keep "$(cat ~/kb-outside/keep)"
    fixes "the previews" storage.leftovers --option what=previews
    rm -r ~/kb-outside
    who=root
}

names() {
    echo "== The DNS cache and the link to its settings"
    if ! command -v resolvectl > /dev/null; then
        # Debian's network settings name the DNS server only to resolvconf, and a fresh service isn't on the message bus yet.
        local known; known=$(awk '/^nameserver/ { print $2; exit }' /etc/resolv.conf)
        install systemd-resolved || { skip "systemd-resolved can't be installed"; return; }
        sudo mkdir -p /etc/systemd/resolved.conf.d; printf '[Resolve]\nDNS=%s\n' "$known" | sudo tee /etc/systemd/resolved.conf.d/kb-test.conf > /dev/null
    fi
    if [ "$place" = container ]; then
        # Its service file has systemd change to its user, and that takes a right no container has. Started as root it changes by itself.
        sudo mkdir -p /etc/systemd/system/systemd-resolved.service.d
        printf '[Service]\nUser=\nRuntimeDirectory=\nCapabilityBoundingSet=CAP_SETUID CAP_SETGID CAP_CHOWN CAP_FOWNER\nExecStartPre=+/usr/bin/install -d -o systemd-resolve -g systemd-resolve /run/systemd/resolve\n' | sudo tee /etc/systemd/system/systemd-resolved.service.d/kb-test.conf > /dev/null
        sudo systemctl daemon-reload; sudo systemctl reset-failed systemd-resolved.service 2> /dev/null
        # Programs ask it only when the link is there, as on a real system. The link hides the DNS server, so that goes into its settings.
        local server; server=$(awk '/^nameserver/ { print $2; exit }' /etc/resolv.conf)
        sudo mkdir -p /etc/systemd/resolved.conf.d; printf '[Resolve]\nDNS=%s\n' "$server" | sudo tee /etc/systemd/resolved.conf.d/kb-test.conf > /dev/null
        sudo ln -sfn ../run/systemd/resolve/stub-resolv.conf /etc/resolv.conf
    fi
    # Ubuntu doesn't let it remember that a name wasn't found.
    sudo mkdir -p /etc/systemd/resolved.conf.d; printf '[Resolve]\nCache=yes\n' | sudo tee /etc/systemd/resolved.conf.d/zz-kb-test.conf > /dev/null
    sudo systemctl restart systemd-resolved.service; sleep 2
    local iface; iface=$(ip route show default | awk '{ print $5; exit }')
    # A DNS server that says "no such name" as long as /run/kb-nx is there, and lets everyone remember that for ten minutes.
    # systemd-resolved remembers nothing that comes from 127.0.0.1, so it answers on the address in the network.
    local address; address=$(ip -4 -o address show "$iface" | awk '{ sub("/.*", "", $4); print $4; exit }')
    cat > /tmp/kb-dns.py << 'PY'
import os, socket, struct, sys
s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM); s.bind((sys.argv[1], 5300))
while True:
    q, a = s.recvfrom(1500)
    end = 12
    while q[end]: end += q[end] + 1
    question = q[12:end + 5]; kind = struct.unpack("!H", q[end + 1:end + 3])[0]
    soa = b"\0" + struct.pack("!HHIH", 6, 1, 600, 22) + b"\0\0" + struct.pack("!IIIII", 1, 600, 600, 600, 600)
    if os.path.exists("/run/kb-nx"): r = struct.pack("!HHHHH", 0x8183, 1, 0, 1, 0) + question + soa
    elif kind == 1: r = struct.pack("!HHHHH", 0x8180, 1, 1, 0, 0) + question + b"\xc0\x0c" + struct.pack("!HHIH", 1, 1, 60, 4) + bytes([192, 0, 2, 1])
    else: r = struct.pack("!HHHHH", 0x8180, 1, 0, 1, 0) + question + soa
    s.sendto(q[:2] + r, a)
PY
    python3 /tmp/kb-dns.py "$address" & local server=$!; sleep 1
    sudo touch /run/kb-nx
    sudo resolvectl dns "$iface" "$address:5300"; sudo resolvectl domain "$iface" '~.'; sudo resolvectl dnssec "$iface" no; sudo resolvectl dnsovertls "$iface" no
    sudo resolvectl flush-caches; getent ahosts example.com > /dev/null
    sudo rm /run/kb-nx
    if getent ahosts example.com > /dev/null; then skip "this system didn't remember the wrong answer"
    else
        finds network.names network.dns-cache
        fixes "a wrong answer in the cache" network.dns-cache
        getent ahosts example.com > /dev/null && pass "the name is found" || fail "the name is found"
    fi

    local link=../run/systemd/resolve/stub-resolv.conf
    sudo ln -sfn /nowhere /etc/resolv.conf
    finds network.names network.dns-link
    local back; back=$($cli repair network.dns-link | sed -n 's/.*Take it back with: //p')
    fixes "a link to nothing" network.dns-link
    is "it leads to the service" $link "$(readlink /etc/resolv.conf)"
    bash -c "$back"
    is "it can be put back" /nowhere "$(readlink /etc/resolv.conf)"
    sudo rm /etc/resolv.conf
    fixes "a missing link" network.dns-link
    is "it is there again" $link "$(readlink /etc/resolv.conf)"
    kill $server; sudo resolvectl revert "$iface"; rm /tmp/kb-dns.py
}

radio() {
    echo "== Wi-Fi that a setting switched off"
    # Debian keeps it where only root looks.
    sudo sh -c 'command -v rfkill' > /dev/null || install rfkill
    sudo modprobe mac80211_hwsim radios=1 2> /dev/null && sudo sh -c 'command -v rfkill' > /dev/null || { skip "there is no pretend Wi-Fi radio"; return; }
    sleep 2; sudo rfkill block wifi
    finds network.radio network.radio-on
    fixes "Wi-Fi" network.radio-on --option what=wifi
    is "the kernel says so" 0 "$(grep -l wlan /sys/class/rfkill/*/type | sed 's/type$/soft/' | xargs cat | sort -u)"
    sudo modprobe -r mac80211_hwsim
}

sound() {
    echo "== A sound service that doesn't answer"
    ls /usr/lib/systemd/user/pipewire-pulse.service /usr/lib/systemd/user/pulseaudio.service > /dev/null 2>&1 || compgen -G "/usr/lib/systemd/user/p*.service" > /dev/null
    [ -e /usr/lib/systemd/user/pipewire.service ] || [ -e /usr/lib/systemd/user/pulseaudio.service ] || { skip "no sound service is installed"; return; }
    systemctl --user show-environment > /dev/null 2>&1 || { skip "this account has no session of its own"; return; }
    sudo modprobe snd-dummy 2> /dev/null || { skip "there is no pretend sound card"; return; }
    sleep 1; sudo chmod a+rw /dev/snd/*
    who=person
    systemctl --user stop pipewire.socket pipewire-pulse.socket pulseaudio.socket wireplumber.service pipewire-pulse.service pipewire.service pulseaudio.service 2> /dev/null
    finds devices.sound devices.sound-restart
    fixes "the sound service" devices.sound-restart
    who=root
}

snaps() {
    echo "== An old Snap version"
    command -v snap > /dev/null || install snapd || { skip "Snap can't be installed"; return; }
    sudo snap wait system seed.loaded
    sudo snap install hello-world --revision=27 > /dev/null 2>&1; sudo snap refresh hello-world > /dev/null 2>&1
    local old; old=$(snap list --all hello-world 2> /dev/null | awk '/disabled/ { print $1 "_" $3; exit }')
    [ -n "$old" ] || { skip "no old version of a snap could be made"; return; }
    finds packages.snap packages.snap-old
    fixes "an old version" packages.snap-old --option "version=$old"
    is "only the present one is left" 1 "$(snap list --all hello-world | tail -n +2 | wc -l)"
}

flatpaks() {
    echo "== A damaged Flatpak app"
    command -v flatpak > /dev/null || install flatpak || { skip "Flatpak can't be installed"; return; }
    local work arch; work=$(mktemp -d) arch=$(flatpak --default-arch)
    mkdir -p "$work/app/files"; head -c 300000 /dev/urandom > "$work/app/files/data"
    printf '[Runtime]\nname=org.killerbench.Test\nruntime=org.killerbench.Test/%s/1\nsdk=org.killerbench.Test/%s/1\n' "$arch" "$arch" > "$work/app/metadata"
    flatpak build-export --files=files "$work/repo" "$work/app" 1 > /dev/null 2>&1 || { skip "no test app could be made: $(flatpak build-export --files=files "$work/repo" "$work/app" 1 2>&1 | tail -1)"; return; }
    chmod -R a+rX "$work"
    local scope id store as
    for scope in user system; do
        [ $scope = user ] && as="" id=packages.flatpak-repair-own store=~/.local/share/flatpak who=person || as=sudo id=packages.flatpak-repair store=/var/lib/flatpak who=root
        $as flatpak remote-add --$scope --no-gpg-verify kb "$work/repo" && $as flatpak install --$scope --noninteractive kb org.killerbench.Test//1 > /dev/null 2>&1
        run $cli check packages.flatpak
        is "$scope: a complete app is fine" 0 $code
        $as rm -f "$(find $store/repo/objects -name '*.file' -size +100k | head -1)"
        finds packages.flatpak $id
        fixes "$scope: a damaged app" $id
        cmp -s "$work/app/files/data" "$(find $store/repo/objects -name '*.file' -size +100k | head -1)" && pass "$scope: the file is back" || fail "$scope: the file is back"
        # The source is gone, so the damaged part can't be downloaded again.
        $as rm -f "$(find $store/repo/objects -name '*.file' -size +100k | head -1)"; mv "$work/repo" "$work/away"
        run $who $cli repair $id --execute
        is "$scope: without its source it isn't called repaired" 3 $code
        mv "$work/away" "$work/repo"
        run $cli check packages.flatpak
        has "$scope: the app still counts as damaged" org.killerbench.Test "$out"
        run $who $cli review
        run $who $cli review "$(grep -oE '[0-9A-F]{64}' <<< "$out" | head -1)"
        # shellcheck disable=SC2046
        run $who $cli $(grep -oE 'review [0-9A-F]{64} --close [0-9A-F]{64}' <<< "$out")
        fixes "$scope: with its source" $id
        $as flatpak uninstall --$scope --noninteractive org.killerbench.Test > /dev/null 2>&1; $as flatpak remote-delete --$scope kb
    done
    who=root; rm -rf "$work"
}

trim() {
    echo "== The weekly SSD job"
    local disk; disk=$(for queue in /sys/block/[svn]*/queue; do [ "$(cat "$queue/discard_max_bytes")" != 0 ] && echo "$queue"; done | head -1)
    [ -n "$disk" ] || { skip "no disk here takes TRIM"; return; }
    echo 0 | sudo tee "$disk/rotational" > /dev/null
    sudo systemctl disable --now fstrim.timer 2> /dev/null
    finds storage.trim storage.trim-weekly
    fixes "the weekly job" storage.trim-weekly
    is "it is on for good" "enabled active" "$(systemctl is-enabled fstrim.timer) $(systemctl is-active fstrim.timer)"
    sudo systemctl disable --now fstrim.timer 2> /dev/null
    undo storage.trim-weekly
}

# It cuts the connection that this test came in through, so it runs as a job of the system after everyone has left.
reconnect() {
    echo "== A network that was disconnected"
    local iface; iface=$(ip route show default | awk '{ print $5; exit }')
    nmcli -t -f DEVICE,STATE device 2> /dev/null | grep -q "^$iface:connected" || { skip "NetworkManager doesn't run this network"; return; }
    cat > /tmp/kb-reconnect.sh << EOF
#!/bin/bash
for _ in \$(seq 120); do loginctl list-sessions --no-legend | awk '{ print \$1 }' | xargs -r loginctl show-session --property=Remote --value | grep -q yes || break; sleep 2; done
for what in $iface NetworkManager; do
    nmcli device disconnect $iface; sleep 3
    echo "== \$what: \$(ip route show default | wc -l) ways out before the repair"
    $cli check network.connection
    $cli repair network.reconnect --option what=\$what --execute; echo "exit \$?"
    echo "\$(ip route show default | wc -l) ways out after it"
done
nmcli device connect $iface
EOF
    sudo install -m 755 /tmp/kb-reconnect.sh /usr/local/sbin/kb-reconnect; rm /tmp/kb-reconnect.sh
    sudo systemd-run --quiet --unit=kb-reconnect --property=StandardOutput=file:/var/tmp/kb-reconnect.txt --property=StandardError=inherit /usr/local/sbin/kb-reconnect
    echo "NEXT: leave this computer now, come back after five minutes, and read /var/tmp/kb-reconnect.txt. Both repairs have to say Repaired and exit 0."
}

echo "== $name, $(. /etc/os-release; echo "$PRETTY_NAME"), $place"
allow YES YES
parts="service printing signin log leftovers"
# Installing systemd-resolved can leave a computer without a name server, so whatever needs the internet comes before it.
if [ "$place" = machine ]; then parts="$parts radio sound snaps flatpaks trim names reconnect"; else parts="$parts flatpaks names"; fi
# KILLERBENCH_PARTS="names" repeats that part alone.
for part in ${KILLERBENCH_PARTS:-$parts}; do $part; done
finish
