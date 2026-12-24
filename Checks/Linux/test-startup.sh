#!/bin/bash
# Breaks what the computer starts with, repairs it with the installed KillerBench, and restarts after every try, because only
# that proves these repairs. For the two machines of the lab. It restarts by itself and remembers where it was, so start it
# again with the same words after every restart, until its last line says ALL PASS or FAILED. lab.sh says where it may run.
# shellcheck source=lab.sh
. "$(dirname "$0")/lab.sh" || exit 2
[ "$place" = machine ] || refuse "a container has no kernel of its own"
notes=/var/tmp/kb-startup; mkdir -p $notes; debs=$notes
step=$(cat $notes/step 2> /dev/null || echo 1) failures=$(cat $notes/failures 2> /dev/null || echo 0)
menu=/boot/grub/grub.cfg
kernels() { local file; for file in /boot/vmlinuz-[0-9]*; do echo "${file#/boot/vmlinuz-}"; done | sort -V; }
quiet() { "$@" > /dev/null 2>&1; }
apt() { quiet sudo DEBIAN_FRONTEND=noninteractive apt-get "$@"; }
remember() { echo $((step + 1)) > $notes/step; echo $failures > $notes/failures; echo "$1" > $notes/expected; sync $notes/step $notes/failures $notes/expected; }
# Restarts, once with the kernel that is named, or with the one that the menu starts by itself.
restart() {
    if [ -n "${1:-}" ]; then
        local top entry
        top=$(sudo awk -F"'" '/^submenu / { for (i = 1; i <= NF; i++) if ($i ~ /^gnulinux-advanced-/) { print $i; exit } }' $menu)
        entry=$(sudo awk -F"'" -v kernel="$1" '/menuentry / { for (i = 1; i <= NF; i++) if (index($i, "gnulinux-" kernel "-advanced-") == 1) { print $i; exit } }' $menu)
        sudo grub-reboot "$top>$entry"
    fi
    remember "${1:-$(kernels | tail -1)}"
    echo "RESTARTING after step $step"; sudo systemctl reboot; exit 0
}
menucheck() { run sudo $cli check boot.menu; has "boot.menu leads to the repair" "repair boot.write-menu" "$out"; }

echo "== $name, step $step, running $(uname -r)"
allow YES YES
if [ -e $notes/expected ]; then is "the computer started with the right kernel" "$(cat $notes/expected)" "$(uname -r)"; rm $notes/expected; fi
[ -e $notes/kernels ] && { read -r old running newest; } < $notes/kernels

case $step in
1)
    echo "== Three kernels, and /boot on a disk of its own"
    sudo systemctl disable --now apt-daily.timer apt-daily-upgrade.timer unattended-upgrades.service 2> /dev/null
    apt update
    more() {
        local found; for found in $(apt-cache search --names-only '^linux-image-[0-9].*-(amd64|generic)$' | awk '{ print $1 }' | grep -vE 'cloud|rt-|unsigned|dbg' | sort -V); do
            [ "$(kernels | wc -l)" -ge 3 ] && return
            [ "$(state "$found")" = ii ] || apt install -y "$found"
        done
    }
    more
    if [ "$(kernels | wc -l)" -lt 3 ] && grep -q trixie /etc/os-release; then
        echo "deb http://deb.debian.org/debian trixie-backports main" | sudo tee /etc/apt/sources.list.d/kb-backports.list > /dev/null
        apt update; more
    fi
    [ "$(kernels | wc -l)" -ge 3 ] || { fail "a third kernel can't be installed"; finish; }
    kernels | tail -3 | xargs > $notes/kernels
    # One machine has a swap disk that can become /boot. The other one gets a small disk in a file, only while step 2 runs.
    # Debian keeps these tools out of a normal account's path.
    swap=$(sudo swapon --show=NAME,TYPE --noheadings | awk '$2 == "partition" { print $1; exit }')
    if [ -n "$swap" ]; then
        sudo swapoff "$swap"; sudo sed -i -E '/\sswap\s/d' /etc/fstab; echo RESUME=none | sudo tee /etc/initramfs-tools/conf.d/resume > /dev/null
        # Without the part that ext4 keeps for root. apt runs as root, so for it the disk would never be full.
        sudo mkfs.ext4 -q -F -m 0 "$swap"; sudo umount /boot/efi; sudo mount "$swap" /mnt; sudo cp -a /boot/. /mnt/; sudo umount /mnt
        sudo mv /boot /boot.before; sudo mkdir /boot
        echo "UUID=$(sudo blkid -s UUID -o value "$swap") /boot ext4 defaults 0 2" | sudo tee -a /etc/fstab > /dev/null
        sudo systemctl daemon-reload; sudo mount /boot; sudo mkdir -p /boot/efi; sudo mount /boot/efi
        quiet sudo update-initramfs -u -k all; quiet sudo grub-install; quiet sudo update-grub
        is "/boot is on its own disk" "$swap" "$(findmnt -n -o SOURCE /boot)"
    fi
    read -r old running newest < $notes/kernels
    restart "$running"
    ;;
2)
    echo "== /boot is full and the newest kernel is half installed: $old, $running, $newest"
    image=
    if ! mountpoint -q /boot; then
        image=/var/tmp/kb-boot.img; truncate -s $(($(sudo du -sxm /boot | cut -f1) + 300))M $image; sudo mkfs.ext4 -q -F -m 0 $image
        sudo mount -o loop $image /mnt; sudo cp -ax /boot/. /mnt/; sudo umount /mnt; sudo mount -o loop $image /boot
    fi
    size() { stat -c %s "$1"; }
    largest=$(stat -c %s /boot/initrd.img-* | sort -n | tail -1)
    goes=$(($(size "/boot/initrd.img-$old") + $(size "/boot/vmlinuz-$old")))
    sudo rm "/boot/initrd.img-$newest"
    # Enough for the kernel itself, too little for its startup file, and enough for both when the old one is gone.
    leave=$((largest * 12 / 10 - goes)) least=$(($(size "/boot/vmlinuz-$newest") + 5000000)); [ $leave -gt $least ] || leave=$least
    sudo fallocate -l $(($(df --output=avail -B1 /boot | tail -1) - leave)) /boot/filler
    apt install -y --reinstall "linux-image-$newest"
    is "the newest kernel is half installed" iF "$(state "linux-image-$newest")"
    echo "== What apt says about it"
    run sudo apt-get -s autoremove --purge
    run sudo apt-get -s remove "linux-image-$old"
    finds storage.boot boot.remove-kernel
    run $cli repair packages.finish-installs
    has "finishing it has to wait" "Remove an old kernel first" "$out"
    run $cli repair boot.remove-kernel --option "kernel=$old"
    has "it says that only one kernel is left that can start" "only $running can start" "$out"
    refuses "the running kernel" "$running" boot.remove-kernel --option "kernel=$running"
    refuses "the newest kernel" "$newest" boot.remove-kernel --option "kernel=$newest"
    fixes "an old kernel" boot.remove-kernel --option "kernel=$old"
    is "nothing of it is left" 0 "$(find /boot -maxdepth 1 -name "*-$old" | wc -l)"
    finds packages.unfinished packages.finish-installs
    fixes "the half-installed kernel" packages.finish-installs
    if run $cli check boot.startup-files && [ $code != 0 ]; then fixes "its startup file" boot.write-startup-file --option "kernel=$newest"; fi
    run sudo $cli check boot.menu; is "the menu starts every kernel" 0 $code
    sudo rm /boot/filler
    if [ -n "$image" ]; then
        sudo umount /boot; sudo mount -o loop $image /mnt
        sudo rm -f /boot/*-"$old"; sudo cp -a "/mnt/vmlinuz-$newest" "/mnt/initrd.img-$newest" /boot/; sudo umount /mnt; rm $image
        quiet sudo update-grub
    fi
    restart
    ;;
3)
    echo "== A kernel without its startup file"
    sudo rm "/boot/initrd.img-$running"
    finds boot.startup-files boot.write-startup-file
    refuses "a file that is there" "$newest" boot.write-startup-file --option "kernel=$newest"
    fixes "a missing startup file" boot.write-startup-file --option "kernel=$running"
    is "everyone may read it, as before" "$(stat -c %a "/boot/initrd.img-$newest")" "$(stat -c %a "/boot/initrd.img-$running")"
    sudo truncate -s 5000 "/boot/initrd.img-$running"
    fixes "a startup file that was cut off" boot.write-startup-file --option "kernel=$running"
    restart "$running"
    ;;
4)
    echo "== A menu that was written while the startup file was missing"
    sudo rm "/boot/initrd.img-$newest"; quiet sudo update-grub
    stays "the file alone" "boot menu doesn't use it yet" boot.write-startup-file --option "kernel=$newest"
    menucheck
    fixes "the menu" boot.write-menu
    restart
    ;;
5)
    echo "== A kernel that isn't on the menu"
    sudo mv "/boot/vmlinuz-$running" /boot/kb-away; quiet sudo update-grub; sudo mv /boot/kb-away "/boot/vmlinuz-$running"
    menucheck
    sudo mv "/boot/initrd.img-$running" /boot/kb-away
    refuses "a new menu before the startup file" "no complete startup file" boot.write-menu
    sudo mv /boot/kb-away "/boot/initrd.img-$running"
    sum() { sudo sha256sum $menu; }
    # Another system that GRUB wouldn't find again.
    sudo sed -i "/^### BEGIN .*30_os-prober ###/a menuentry 'Windows Boot Manager (on /dev/nvme9n1p1)' --class windows --class os \$menuentry_id_option 'osprober-efi-7A1B-2C3D' {\n\tchainloader /EFI/Microsoft/Boot/bootmgfw.efi\n}" $menu
    before=$(sum)
    refuses "another system would be lost" "Windows Boot Manager" boot.write-menu
    is "the menu stays as it was" "$before" "$(sum)"
    sudo sed -i '/osprober-efi-7A1B-2C3D/,/^}/d' $menu
    sudo cp /etc/default/grub $notes/grub; echo 'GRUB_TIMEOUT=$(' | sudo tee -a /etc/default/grub > /dev/null; before=$(sum)
    refuses "a mistake in GRUB's settings" "/etc/default/grub: Syntax error" boot.write-menu
    is "the menu stays as it was" "$before" "$(sum)"
    sudo cp $notes/grub /etc/default/grub
    fixes "the menu" boot.write-menu
    is "the old menu is kept" "${before%% *}" "$(sudo sha256sum $menu.killerbench | cut -d' ' -f1)"
    restart "$running"
    ;;
6)
    echo "== The power goes while a package is set up"
    package kb-power 1.0 "" "test -e /run/kb-fast || sleep 60"
    quiet sudo dpkg --install "$debs/kb-power_1.0.deb" &
    sleep 5; remember "$(kernels | tail -1)"
    echo "CUTTING THE POWER after step $step"; echo b | sudo tee /proc/sysrq-trigger > /dev/null
    ;;
7)
    echo "== After the power cut"
    is "the package is half installed" iF "$(state kb-power)"
    finds packages.unfinished packages.finish-installs
    sudo touch /run/kb-fast
    fixes "what the power cut left" packages.finish-installs
    is "dpkg says so" ii "$(state kb-power)"
    restart
    ;;
*)
    echo "== At the end"
    for check in boot.startup-files storage.boot packages.unfinished packages.dependencies; do run $cli check $check; is "$check is fine" 0 $code; done
    run sudo $cli check boot.menu; is "boot.menu is fine" 0 $code
    finish
    ;;
esac
