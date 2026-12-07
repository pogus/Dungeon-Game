#!/bin/bash
# rc.sh <label> <command...>: send a DevCloneRemote command to the clone and print the ack (timeout 180 s)
R=/c/Users/pontu/Desktop/GameDev_repo/Dungeon-Game/Library/VaultKeyMp/remote
label=$1; shift
printf '%s' "$label" > $R/label.txt
id=$(date +%s%N | cut -c1-13)
printf '%s' "$*" > $R/cmd_$id.tmp && mv $R/cmd_$id.tmp $R/cmd_$id.txt
for i in $(seq 1 360); do [ -f $R/ack_$id.txt ] && { cat $R/ack_$id.txt; echo; exit 0; }; sleep 0.5; done
echo "TIMEOUT $id"
