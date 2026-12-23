#!/bin/bash
# The permissions, the helper and the clock: breaks the clock on purpose, repairs it with the installed KillerBench, and looks
# whether it is really right. It also cuts a repair off in the middle. lab.sh says where it may run.
# shellcheck source=lab.sh
. "$(dirname "$0")/lab.sh" || exit 2
[ "$place" = machine ] || refuse "a container has no clock of its own"

clock() { timedatectl show --property="$1" --value; }
repaired() { sudo grep -c 'Repaired and verified' $records/journal.jsonl 2> /dev/null; }
# Ubuntu 26.04 comes with chrony, Debian 13 with timesyncd. One started before the test is the one to test.
timeservice=$(systemctl is-active --quiet chrony.service && echo chrony.service || echo systemd-timesyncd.service)
reach() { sudo systemctl set-property --runtime $timeservice IPAddressDeny="$1"; }
off() { sudo timedatectl set-ntp false; sleep 1; }

echo "== $name, $(. /etc/os-release; echo "$PRETTY_NAME"), $timeservice"
echo "== The permissions"
run pkaction --verbose --action-id net.thekiller.killerbench.repair
has "polkit knows the permission and asks for an administrator" "implicit active:   auth_admin" "$out"
allow NO NO
off
run $cli repair network.clock-sync --execute
is "without the permission it ends with 1" 1 $code
has "and says so" "nothing was changed" "$out"
is "and the clock stays off" no "$(clock NTP)"
run $cli check storage.raid --deeper
has "a deeper look without the permission keeps the first answer" "without root" "$out"
allow YES NO
run $cli check storage.raid boot.menu --deeper
if grep -q "without root\|only be read as root" <<< "$out"; then fail "the deeper look answers as root"; else pass "the deeper look answers as root"; fi
run $cli repair network.clock-sync --execute
is "the permission to look isn't one to repair" 1 $code
run bash -c "echo '{}' | pkexec $helper job"
is "nobody can start the job by hand" 127 $code
run bash -c "echo '{\"Version\":\"0.0.0\",\"Task\":\"Records\"}' | pkexec $helper look"
has "a request that isn't KillerBench's is refused" '"Kind":"Refused"' "$out"

echo "== The clock is off, and the kernel still calls it right"
allow YES YES
run $cli repair network.clock-sync
is "the preview ends with 0" 0 $code
is "and changes nothing" no "$(clock NTP)"
run $cli repair network.clock-sync --execute
is "the repair ends with 0" 0 $code
has "it is proven" "Repaired." "$out"
is "the time service is on" yes "$(clock NTP)"
is "nothing stays open" 0 "$(open)"
is "only root can look into the records" "700 root" "$(sudo stat -c '%a %U' $records)"
run $cli check network.clock
is "the check is healthy" 0 $code

echo "== The clock is an hour and a half wrong"
off
before=$(date +%s) up=$(cut -d. -f1 /proc/uptime)
sudo date --set="@$((before + 5400))" > /dev/null
run sudo $cli repair network.clock-sync --execute
is "with sudo it needs no password box" 0 $code
wrong=$(($(date +%s) - before - $(cut -d. -f1 /proc/uptime) + up))
if [ "${wrong#-}" -le 5 ]; then pass "the time is right again ($wrong seconds)"; else fail "the time is $wrong seconds wrong"; fi

echo "== The window disappears in the middle, and someone starts a second repair"
off
reach any
count=$(repaired)
$cli repair network.clock-sync --execute > /tmp/killerbench-first.txt 2>&1 &
for _ in $(seq 20); do [ "$(clock NTP)" = yes ] && break; sleep 0.5; done
run systemctl is-active killerbench-repair.service
is "the repair runs as a job of the system" active "$out"
run $cli repair network.clock-sync --execute
# The first one has switched it on already, so the second one finds nothing or is told to wait. It never repairs.
if [ "$(repaired)" = "$count" ] && ! grep -q "Repaired\." <<< "$out"; then pass "a second repair does nothing"; else fail "a second repair did something"; fi
off
run $cli repair network.clock-sync --execute
has "a second repair is told to wait" "Another repair is running" "$out"
sudo timedatectl set-ntp true
# The brackets keep the pattern from finding the command that looks for it.
sudo pkill -9 -f '[k]illerbench-helper repair'; pkill -9 -f '[k]illerbench-cli repair'
wait 2> /dev/null
is "the window and its helper are gone" 0 "$(pgrep -fc '[k]illerbench-(helper|cli) repair')"
is "the job outlives its window" active "$(systemctl is-active killerbench-repair.service)"
reach ""
sudo systemctl restart $timeservice
for _ in $(seq 140); do systemctl is-active --quiet killerbench-repair.service || break; sleep 1; done
is "it ends by itself and is proven" $((count + 1)) "$(repaired)"
is "nothing stays open" 0 "$(open)"

echo "== No time server answers"
off
reach any
run $cli repair network.clock-sync --execute
is "it isn't called repaired" 3 $code
has "it says why" "no time server answered" "$out"
is "its record stays open" 1 "$(open)"
off
run $cli repair network.clock-sync --execute
is "it isn't done twice" 3 $code
is "the clock is still off" no "$(clock NTP)"
run $cli review
record=$(grep -oE '[0-9A-F]{64}' <<< "$out" | head -1)
run $cli review "$record"
close=$(grep -oE 'review [0-9A-F]{64} --close [0-9A-F]{64}' <<< "$out")
is "looking again leaves it open" 1 "$(open)"
# shellcheck disable=SC2086
run $cli $close
is "a person closes it" 0 $code
is "then none is open" 0 "$(open)"
reach ""
run $cli repair network.clock-sync --execute
is "and the repair works again" 0 $code

echo "== Taking it back"
off
undo=$($cli repair network.clock-sync | sed -n 's/.*Take it back with: //p')
is "the command to take it back is shown" "sudo timedatectl set-ntp false" "$undo"
$cli repair network.clock-sync --execute > /dev/null 2>&1
is "it is repaired once more" yes "$(clock NTP)"
bash -c "$undo"
is "and works" no "$(clock NTP)"
sudo timedatectl set-ntp true

echo "== Removing the package"
sudo dpkg --remove killerbench > /dev/null
[ -e $helper ] && fail "the helper is still there" || pass "the helper is gone"
sudo test -s $records/journal.jsonl && pass "the records stay" || fail "the records are gone"
rm -f /tmp/killerbench-first.txt
finish
