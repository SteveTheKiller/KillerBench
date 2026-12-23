#!/bin/bash
# Breaks packages on purpose, in the ways a cut-off update does, repairs them with the installed KillerBench, and asks dpkg
# itself whether they are whole again. For systems with apt. lab.sh says where it may run.
# shellcheck source=lab.sh
. "$(dirname "$0")/lab.sh" || exit 2
command -v apt-get > /dev/null || refuse "this system has no apt"
debs=$(mktemp -d); chmod 755 "$debs"
# Another test may have left these, and then nothing here would fail.
sudo rm -f /run/kb-ready /run/kb-fast

unfinished() {
    echo "== A package that is half installed"
    package kb-half 1.0; package kb-half 2.0 "" "test -e /run/kb-ready"
    sudo dpkg --install "$debs/kb-half_1.0.deb" > /dev/null; echo "my own setting" | sudo tee /etc/kb-half.conf > /dev/null
    sudo dpkg --unpack "$debs/kb-half_2.0.deb" > /dev/null
    is "it is half installed" iU "$(state kb-half)"
    finds packages.unfinished packages.finish-installs
    run $cli repair packages.finish-installs
    has "every package is shown before" kb-half "$out"
    stays "a setup script that fails" "error processing package kb-half" packages.finish-installs
    sudo touch /run/kb-ready
    fixes "a half-installed package" packages.finish-installs
    is "dpkg says so" ii "$(state kb-half)"
    is "the person's own setting stays" "my own setting" "$(cat /etc/kb-half.conf)"
}

killed() {
    echo "== dpkg that was ended in the middle"
    package kb-slow 1.0 "" "test -e /run/kb-fast || sleep 60"
    sudo dpkg --install "$debs/kb-slow_1.0.deb" > /dev/null 2>&1 &
    sleep 5; sudo pkill -9 -x dpkg; sudo pkill -f kb-slow.postinst; wait
    is "it is half installed" iF "$(state kb-slow)"
    finds packages.unfinished packages.finish-installs
    sudo touch /run/kb-fast
    fixes "what dpkg left" packages.finish-installs
    is "dpkg says so" ii "$(state kb-slow)"
    sudo rm /run/kb-fast
    [ "$place" = machine ] || return

    echo "== A window that is closed while packages are set up"
    package kb-slow 2.0 "" "test -e /run/kb-fast || sleep 20"
    sudo dpkg --unpack "$debs/kb-slow_2.0.deb" > /dev/null
    $cli repair packages.finish-installs --execute > /dev/null 2>&1 &
    sleep 8
    has "sleep and shutdown wait for it" "A repair is running" "$(systemd-inhibit --list --no-pager)"
    run $cli repair packages.finish-installs
    has "another one waits too" "working on packages right now" "$out"
    pkill -9 -x killerbench-cli; wait
    for _ in $(seq 40); do [ "$(state kb-slow)" = ii ] && break; sleep 1; done
    is "the repair goes on without its window" ii "$(state kb-slow)"
    sleep 5
    is "nothing stays open" 0 "$(opened)"
    if grep -q "A repair is running" <<< "$(systemd-inhibit --list --no-pager)"; then fail "the computer may sleep again"; else pass "the computer may sleep again"; fi
}

dependencies() {
    echo "== A package that needs another one"
    sudo apt-get purge -y -q hello > /dev/null 2>&1
    package kb-needs 1.0 $'Depends: hello\n'
    sudo dpkg --install "$debs/kb-needs_1.0.deb" > /dev/null 2>&1
    finds packages.dependencies packages.fix-dependencies
    fixes "a missing package" packages.fix-dependencies
    is "both are installed" "ii ii" "$(state hello) $(state kb-needs)"
    echo "== A package that apt could only remove"
    package kb-lost 1.0 $'Depends: kb-nowhere\n'
    sudo dpkg --install "$debs/kb-lost_1.0.deb" > /dev/null 2>&1
    local before; before=$(dpkg-query --show | sha256sum)
    refuses "removing something" kb-lost packages.fix-dependencies
    is "every package is as it was" "$before" "$(dpkg-query --show | sha256sum)"
    sudo dpkg --purge kb-lost > /dev/null
}

lists() {
    echo "== Old package lists"
    local stamps; stamps=$(compgen -G '/var/lib/apt/periodic/update*stamp')
    # shellcheck disable=SC2086
    sudo touch -d '40 days ago' /var/lib/apt/lists/partial $stamps
    finds packages.lists packages.refresh-lists
    fixes "old lists" packages.refresh-lists
    echo "deb [trusted=yes] http://127.0.0.1:9/ ./" | sudo tee /etc/apt/sources.list.d/kb-dead.list > /dev/null
    # shellcheck disable=SC2086
    sudo touch -d '40 days ago' /var/lib/apt/lists/partial $stamps
    refuses "a source that is gone" 127.0.0.1 packages.refresh-lists
    sudo rm /etc/apt/sources.list.d/kb-dead.list; sudo apt-get update -q > /dev/null 2>&1
}

downloads() {
    echo "== Downloaded packages"
    sudo apt-get install -y -q --download-only --reinstall hello > /dev/null 2>&1
    compgen -G '/var/cache/apt/archives/*.deb' > /dev/null || { skip "this system keeps no downloads"; return; }
    fixes "kept downloads" packages.clear-downloads
    is "nothing is kept" 0 "$(find /var/cache/apt/archives -maxdepth 1 -name '*.deb' | wc -l)"
    is "the package itself stays" ii "$(state hello)"
}

damaged() {
    echo "== A package with a damaged file"
    install hello
    echo x | sudo tee -a /usr/bin/hello > /dev/null
    finds packages.damaged packages.reinstall
    run $who $cli repair packages.reinstall
    has "it can be picked" hello "$out"
    fixes "a damaged file" packages.reinstall --option package=hello
    # The container images leave out manuals and translations on purpose.
    is "dpkg finds nothing" "" "$(sudo dpkg --verify hello | grep -v ' /usr/share/')"
    sudo rm /usr/bin/hello
    fixes "a missing file" packages.reinstall --option package=hello
    [ -x /usr/bin/hello ] && pass "the file is back" || fail "the file is back"
    echo "== A package whose files were cut off"
    # What dpkg's list says after the power went while it wrote the files. Hitting that moment for real would be luck.
    sudo sed -i '/^Package: hello$/,/^$/ s/^Status: .*/Status: install reinstreq half-installed/' /var/lib/dpkg/status
    is "it is cut off" iHR "$(state hello)"
    run $cli check packages.unfinished
    has "the check names the command that helps" "--reinstall hello" "$out"
    fixes "a package that was cut off" packages.reinstall --option package=hello
    is "dpkg says so" ii "$(state hello)"
    echo x | sudo tee -a /usr/lib/kb-half/program > /dev/null
    refuses "a version that no source has" "don't have kb-half" packages.reinstall --option package=kb-half
}

echo "== $name, $(. /etc/os-release; echo "$PRETTY_NAME"), $place"
allow YES YES
sudo systemctl stop apt-daily.timer apt-daily-upgrade.timer unattended-upgrades.service 2> /dev/null
sudo apt-get update -q > /dev/null 2>&1
unfinished; killed; dependencies; lists; downloads; damaged
sudo dpkg --purge kb-half kb-slow kb-needs > /dev/null 2>&1; rm -r "$debs"
finish
