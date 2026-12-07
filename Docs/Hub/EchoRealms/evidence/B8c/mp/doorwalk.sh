#!/bin/bash
# clone crosses the Guardian north door (world z=94) into the Guardian and back in 0.4 m teleport steps while filming
M=Shirel.EchoRealms.Guardian.GuardianMp; R=../../../../../../Library/VaultKeyMp/remote
bash rc.sh "call $M.GoSeal" c11 >/dev/null; sleep 1; bash rc.sh "move 0 -1199.6 96.2"; sleep 2
bash rc.sh "call $M.Report" c12_door_before; grep -E "interactor|guardianDoor" $R/clone_c12_door_before.txt
grep -q "ConnectedDoor_2 pos=(0,-1200,94) open=False" $R/clone_c12_door_before.txt && bash rc.sh "interact"; sleep 2; bash rc.sh "call $M.Report" c12_door_open; grep ConnectedDoor_2 $R/clone_c12_door_open.txt
bash rc.sh "call $M.Film" door:55
z=99.5; bash rc.sh "move 0 -1199.6 $z"; sleep 1
for i in $(seq 1 32); do z=$(py -c "print(round($z-0.4,2))"); bash rc.sh "move 0 -1199.6 $z" >/dev/null; sleep 0.15; done
sleep 2
for i in $(seq 1 32); do z=$(py -c "print(round($z+0.4,2))"); bash rc.sh "move 0 -1199.6 $z" >/dev/null; sleep 0.15; done
until [ -f $R/film_clone_door/done.txt ]; do sleep 1; done; cat $R/film_clone_door/done.txt
bash rc.sh "call $M.Report" c13_door_after; grep -E "camera|guardianDoor" $R/clone_c13_door_after.txt
