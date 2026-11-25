#!/bin/sh
# Jednorazovy skript panelu ke specifikaci faze 5 (doc/plan-ekf-faze5-naklony.md, 25. 11. 2026).
# Prototyp, ne meridlo: krok A0-3 ho prevadi do ARBot.Analyze svislice. Cte jen zaznamy
# a vlastni .npz z extract.py; data (.npz) v repozitari nejsou.
S=<adresar-vystupu>
A="$S/analyze-rozchod2/ARBot.Analyze.exe"
cd /c/work/projekty/ARBot3
for r in records/test/20260918-154028.rec records/test/20260923-143515.rec records/test/20260923-144934.rec records/test/20260923-145648.rec records/test/20260925-142428.rec records/test/20260927-172546.rec records/test/20260929-150844.rec records/test/20260929-151634.rec records/test/20261001-144638.rec records/Robotour2026/Kolo3b.rec records/Robotour2026/Kolo4.rec records/test/20260925-144658.rec; do
  b=$(basename $r .rec)
  "$A" heading $r --nogt --bin=60 > $S/faze5/a0/heading-$b.txt 2>&1
  echo "done $b"
done
