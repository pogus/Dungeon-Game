#!/bin/bash
# clone opens the Painted Sky south door (world z=114, room yaw 180) from inside and crosses it out and back in 0.4 m teleport steps while filming
M=Shirel.EchoRealms.PaintedSky.PaintedSkyMp; R=/c/Users/pontu/Desktop/GameDev_repo/Dungeon-Game/Library/VaultKeyMp/remote
bash rc.sh "move 0 -1199.6 111.6" c12; sleep 2
bash rc.sh "call $M.Report" c12_door_before >/dev/null; grep -E "interactor|ConnectedDoor_2" $R/clone_c12_door_before.txt
bash rc.sh "interact"; sleep 3; bash rc.sh "call $M.Report" c12_door_open >/dev/null; grep ConnectedDoor_2 $R/clone_c12_door_open.txt
bash rc.sh "call $M.Film" door:40
z=109.0; bash rc.sh "move 0 -1199.6 $z" >/dev/null; sleep 2
for i in $(seq 1 30); do z=$(py -c "print(round($z+0.4,2))"); bash rc.sh "move 0 -1199.6 $z" >/dev/null; sleep 0.2; done
sleep 2
for i in $(seq 1 30); do z=$(py -c "print(round($z-0.4,2))"); bash rc.sh "move 0 -1199.6 $z" >/dev/null; sleep 0.2; done
until [ -f $R/film_clone_door/done.txt ]; do sleep 1; done; cat $R/film_clone_door/done.txt; echo
bash rc.sh "call $M.Report" c13_door_after >/dev/null; grep -E "camera|ConnectedDoor_2" $R/clone_c13_door_after.txt
