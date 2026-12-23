#!/bin/bash
# Breaks packages on purpose on Fedora and openSUSE, repairs them with the installed KillerBench, and asks rpm itself whether
# they are whole again. Where KillerBench only names a command, that command is tried too. lab.sh says where it may run.
# shellcheck source=lab.sh
. "$(dirname "$0")/lab.sh" || exit 2
if command -v zypper > /dev/null; then tool=zypper kept=/var/cache/zypp/packages lists=/var/cache/zypp/raw sources=/etc/zypp/repos.d starting=kbd
elif command -v dnf > /dev/null; then tool=dnf kept=/var/cache/libdnf5 lists=/var/cache/libdnf5 sources=/etc/yum.repos.d starting=systemd-udev
else refuse "this system has neither dnf nor zypper"; fi
arch=$(uname -m) made=/usr/lib/killerbench-test
rpms=$(mktemp -d); chmod 755 "$rpms"

# Makes a small package for rpm in $rpms: its name, its version, its architecture, and more lines about it.
make() {
    printf 'Name: %s\nVersion: %s\nRelease: 1\nSummary: made by a test\nLicense: none\nBuildArch: %s\nAutoReqProv: no\n%s\n%%description\nmade by a test\n%%install\nmkdir -p %%{buildroot}%s\necho program > %%{buildroot}%s/program\n%%files\n%s/program\n' \
        "$1" "$2" "$3" "${4:-}" "$made/$1" "$made/$1" "$made/$1" > "$rpms/$1.spec"
    rpmbuild -bb --define "_topdir $rpms/work" --define "_rpmdir $rpms" --define "_rpmfilename $1-$2.rpm" "$rpms/$1.spec" > "$rpms/build.log" 2>&1 || { tail -5 "$rpms/build.log"; fail "$1 can't be made"; }
}
everything() { rpm -qa | sort | sha256sum; }
old() { sudo find $lists -path '*/repodata/*' -type f -exec touch -d '40 days ago' {} +; }

lists() {
    echo "== Old package lists"
    old
    finds packages.lists packages.refresh-lists
    fixes "old lists" packages.refresh-lists
    printf '[kb-dead]\nname=kb-dead\nbaseurl=http://127.0.0.1:9/\nenabled=1\nautorefresh=1\ngpgcheck=0\n' | sudo tee $sources/kb-dead.repo > /dev/null
    old
    refuses "a source that is gone" kb-dead packages.refresh-lists
    sudo rm $sources/kb-dead.repo
}

downloads() {
    echo "== Downloaded packages"
    if [ $tool = dnf ]; then sudo dnf reinstall -y --downloadonly tree > /dev/null 2>&1; else sudo zypper --non-interactive install --force --download-only tree > /dev/null 2>&1; fi
    if [ "$(sudo find $kept -name '*.rpm' | wc -l)" = 0 ]; then fail "a download is kept"; return; fi
    fixes "kept downloads" packages.clear-downloads
    is "nothing is kept" 0 "$(sudo find $kept -name '*.rpm' | wc -l)"
    rpm -q tree > /dev/null && pass "the package itself stays" || fail "the package itself stays"
}

damaged() {
    echo "== A package with a damaged file"
    local file version; version=$(rpm -q cups)
    file=$(comm -23 <(rpm -ql cups | sort) <(rpm -qd cups | sort) | grep '^/usr/share/cups/' | while read -r path; do [ -f "$path" ] && echo "$path"; done | head -1)
    echo "# my own setting" | sudo tee -a /etc/cups/cupsd.conf > /dev/null
    echo x | sudo tee -a "$file" > /dev/null
    finds packages.damaged packages.reinstall
    run $who $cli repair packages.reinstall
    has "it can be picked" "cups.$arch" "$out"

    # The lists are here and the package isn't, so it has to stop before it changes anything.
    sudo cp /etc/resolv.conf /run/kb-resolv.conf; echo "nameserver 127.0.0.1" | sudo tee /etc/resolv.conf > /dev/null
    refuses "without the internet" "not dispatched" packages.reinstall --option "package=cups.$arch"
    sudo cp /run/kb-resolv.conf /etc/resolv.conf
    has "nothing was changed" "$file" "$(rpm -V --nodeps cups)"

    fixes "a damaged file" packages.reinstall --option "package=cups.$arch"
    is "rpm finds nothing" "" "$(sudo rpm -V --nodeps cups | grep -F "$file")"
    is "it is the same version, once" "$version" "$(rpm -q cups)"
    has "the person's own setting stays" "my own setting" "$(sudo cat /etc/cups/cupsd.conf)"
    sudo rm "$file"
    fixes "a missing file" packages.reinstall --option "package=cups.$arch"
    [ -f "$file" ] && pass "the file is back" || fail "the file is back"

    install $starting
    local program; program=$(rpm -ql $starting | grep '^/usr/bin/' | while read -r path; do [ -f "$path" ] && [ ! -L "$path" ] && echo "$path"; done | head -1)
    sudo mv "$program" "$program.kb"
    refuses "a package that writes startup files" "starts with" packages.reinstall --option "package=$starting.$arch"
    sudo mv "$program.kb" "$program"
    make kb-half 1.0 noarch
    sudo rpm --install "$rpms/kb-half-1.0.rpm"
    echo x | sudo tee -a $made/kb-half/program > /dev/null
    refuses "a version that no source has" "don't have kb-half" packages.reinstall --option package=kb-half.noarch
    sudo rpm --erase kb-half
}

twice() {
    echo "== A package that is there twice, as after a change that was cut off"
    # Hitting that moment for real would be luck, so an older version is only written into the list. It comes from the same
    # vendor, as in a real update. Between two vendors zypper would ask which one should go.
    make tree 0.1 "$arch" "Vendor: $(rpm -q --queryformat '%{VENDOR}' tree)"
    local before; before=$(rpm -q tree)
    sudo rpm --install --justdb --nodeps --force "$rpms/tree-0.1.rpm"
    is "it is there twice" 2 "$(rpm -q tree | wc -l)"
    run $cli check packages.dependencies
    has "the check names it" "tree" "$out"
    if [ $tool = dnf ]; then
        has "it names the command" "sudo dnf reinstall tree-" "$out"
        sudo dnf reinstall -y "$(sed -n 's/.*sudo dnf reinstall \(tree-[^ ]*\).*/\1/p' <<< "$out" | head -1)" > /dev/null 2>&1
    else
        has "it names the command" "sudo zypper verify" "$out"
        refuses "what is there twice" "there twice" packages.fix-dependencies
        sudo zypper --non-interactive verify --no-recommends > /dev/null 2>&1
    fi
    is "the command leaves the newer one" "$before" "$(rpm -q tree)"
    is "its files are whole" "" "$(rpm -V --nodeps tree)"
}

dependencies() {
    echo "== A package that nothing can complete"
    make kb-lost 1.0 noarch "Requires: kb-nowhere"
    sudo rpm --install --nodeps "$rpms/kb-lost-1.0.rpm"
    run $cli check packages.dependencies
    has "the check names it" kb-lost "$out"
    if [ $tool = zypper ]; then
        local before; before=$(everything)
        refuses "removing something" kb-lost packages.fix-dependencies
        is "every package is as it was" "$before" "$(everything)"
    fi
    sudo rpm --erase kb-lost
    [ $tool = zypper ] || return
    echo "== A package that needs another one"
    sudo rpm --erase --nodeps libonig5
    finds packages.dependencies packages.fix-dependencies
    fixes "a missing package" packages.fix-dependencies
    rpm -q libonig5 > /dev/null && pass "it is back" || fail "it is back"
    is "jq works again" 1 "$(jq -n 1)"
}

echo "== $name, $(. /etc/os-release; echo "$PRETTY_NAME"), $place"
allow YES YES
install cups tree jq rpm-build
lists; downloads; damaged; twice; dependencies
rm -r "$rpms"
finish
