# Compare a legacy placement sweep with B1/placement_legacy_after.csv on every column except generate_ms.
import csv, sys
a, b, out = sys.argv[1], sys.argv[2], sys.argv[3]
def rows(p):
    with open(p, newline="") as fh:
        r = list(csv.DictReader(fh))
    return [{k: v for k, v in x.items() if k != "generate_ms"} for x in r]
A, B = rows(a), rows(b)
same = sum(1 for x, y in zip(A, B) if x == y)
line = f"B8c2 legacy sweep EchoPlacementSweep.Run(\"b8c2_legacy\",0,false) vs B1/placement_legacy_after.csv (all columns except generate_ms): rows {len(B)}, identical {same}, different {len(B) - same}"
open(out, "w", newline="\n").write(line + "\n")
print(line)
