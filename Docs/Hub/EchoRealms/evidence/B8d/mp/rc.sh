#!/bin/bash
# rc.sh "<clone command>" [label]  -> sends a DevCloneRemote command to the clone and prints its ack (60 s max)
R=/c/Users/pontu/Desktop/GameDev_repo/Dungeon-Game/Library/VaultKeyMp/remote
mkdir -p $R
[ -n "$2" ] && printf '%s' "$2" > $R/label.txt
id=$(date +%s%N | cut -c1-15)
printf '%s' "$1" > $R/cmd_$id.tmp && mv $R/cmd_$id.tmp $R/cmd_$id.txt
for i in $(seq 1 240); do [ -f $R/ack_$id.txt ] && { cat $R/ack_$id.txt; echo; exit 0; }; sleep 0.5; done
echo "TIMEOUT $1"; exit 1
