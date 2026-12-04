"""B5b-1e: encode a StudioWalkthroughRecorder frame folder to mp4 and check frame-to-frame luma.

usage: py walk_media.py <frames_dir> <out_stem> [fps]
Writes <out_stem>.mp4, <out_stem>_luma.csv (frame, mean_luma, jump_from_previous) and prints a one-line summary.
Luma is measured on the ENCODED mp4 (decoded to 160x90 gray), so what is checked is what is shipped as evidence.
Rule: max jump < 20/255 (user's no-flash rule).
"""
import csv
import shutil
import subprocess
import sys
from pathlib import Path

frames = Path(sys.argv[1])
stem = Path(sys.argv[2])
fps = sys.argv[3] if len(sys.argv) > 3 else "30"
ff = shutil.which("ffmpeg") or sys.exit("ffmpeg missing")
pngs = sorted(frames.glob("f*.png"))
if not pngs:
    sys.exit("no frames in " + str(frames))
mp4 = stem.with_suffix(".mp4")
subprocess.run([ff, "-hide_banner", "-loglevel", "error", "-y", "-framerate", fps, "-i", str(frames / "f%05d.png"),
                "-vf", "scale=1280:-2:flags=lanczos,format=yuv420p", "-c:v", "libx264", "-preset", "medium", "-crf", "20",
                "-movflags", "+faststart", "-r", fps, str(mp4)], check=True)
raw = subprocess.run([ff, "-hide_banner", "-loglevel", "error", "-i", str(mp4), "-vf", "scale=160:90,format=gray",
                      "-f", "rawvideo", "-"], check=True, capture_output=True).stdout
size = 160 * 90
n = len(raw) // size
rows, prev, worst, worst_at = [], None, 0.0, 0
for i in range(n):
    block = raw[i * size:(i + 1) * size]
    mean = sum(block) / size
    jump = 0.0 if prev is None else abs(mean - prev)
    if jump > worst:
        worst, worst_at = jump, i
    rows.append((i, round(mean, 2), round(jump, 2)))
    prev = mean
with open(str(stem) + "_luma.csv", "w", newline="") as f:
    w = csv.writer(f)
    w.writerow(["frame", "mean_luma", "jump_from_previous"])
    w.writerows(rows)
probe = subprocess.run([shutil.which("ffprobe") or "ffprobe", "-v", "error",
                        "-select_streams", "v:0", "-show_entries", "stream=r_frame_rate,nb_frames,width,height", "-of", "csv=p=0", str(mp4)],
                       capture_output=True, text=True).stdout.strip()
print(f"{mp4.name}: png {len(pngs)}, decoded {n} frames, stream {probe}, duration {n / float(fps):.1f} s, "
      f"max luma jump {worst:.2f}/255 at frame {worst_at} -> {'PASS' if worst < 20 else 'FAIL'}")
