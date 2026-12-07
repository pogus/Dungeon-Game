#!/bin/bash
# clone crosses the Stag north door (world z=24) out of the Stag in 0.4 m teleport steps while filming
M=Shirel.EchoRealms.Stag.EchoStagMp; R=../../../../../../Library/VaultKeyMp/remote
bash rc.sh "move 0 -1199.6 26.2"; sleep 1.2
bash rc.sh "call $M.Report" c12_door_before; grep -E "interactor|stagDoor" $R/clone_c12_door_before.txt
grep -q "ConnectedDoor_1 pos=(0,-1200,24) open=False" $R/clone_c12_door_before.txt && bash rc.sh "interact"; sleep 2; bash rc.sh "call $M.Report" c12_door_open; grep ConnectedDoor_1 $R/clone_c12_door_open.txt
bash rc.sh "call $M.Film" door:55
z=28.5; bash rc.sh "move 0 -1199.6 28.5"; sleep 1
for i in $(seq 1 32); do z=$(py -c "print(round($z-0.4,2))"); bash rc.sh "move 0 -1199.6 $z" >/dev/null; sleep 0.15; done
sleep 2
for i in $(seq 1 32); do z=$(py -c "print(round($z+0.4,2))"); bash rc.sh "move 0 -1199.6 $z" >/dev/null; sleep 0.15; done
until [ -f $R/film_clone_door/done.txt ]; do sleep 1; done; cat $R/film_clone_door/done.txt
bash rc.sh "call $M.Report" c13_door_after; grep -E "camera|stagDoor" $R/clone_c13_door_after.txt
