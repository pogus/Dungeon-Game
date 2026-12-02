"""Label the three Unity PNGs and encode the recorded PLAYER_master walk."""

import csv
from pathlib import Path
import shutil
import subprocess

from PIL import Image, ImageDraw, ImageFont

EVIDENCE = Path(__file__).resolve().parent
REPO = EVIDENCE.parents[4]
FONTS = Path("C:/Windows/Fonts")


def font(size, bold=False):
    return ImageFont.truetype(str(FONTS / ("segoeuib.ttf" if bold else "segoeui.ttf")), size)


def label(stem, title, caption, markers=()):
    with Image.open(EVIDENCE / f"{stem}.png") as original:
        image = original.convert("RGB")
    canvas = Image.new("RGB", (image.width, image.height + 142), "#17232a")
    canvas.paste(image, (0, 89))
    art = ImageDraw.Draw(canvas)
    art.text((32, 13), "SHIREL  /  ECHO REALMS B2  /  BAKE FIXTURE", fill="#9fd3cb", font=font(18, True))
    art.text((30, 35), title, fill="#fff3db", font=font(32, True))
    art.text((32, image.height + 101), caption, fill="#e1e9e9", font=font(23))
    for text, point, offset in markers:
        x, y = round(point[0] * image.width), round(point[1] * image.height) + 89
        tx, ty = x + offset[0], y + offset[1]
        box = art.textbbox((tx, ty), text, font=font(21, True))
        art.line((x, y, tx, ty + 11), fill="#e7fff8", width=2)
        art.ellipse((x - 5, y - 5, x + 5, y + 5), fill="#9fd3cb", outline="#17232a", width=2)
        art.rounded_rectangle((box[0] - 8, box[1] - 5, box[2] + 8, box[3] + 5),
                              radius=4, fill="#17232a")
        art.text((tx, ty), text, font=font(21, True), fill="#fff3db")
    canvas.save(EVIDENCE / f"{stem}_labelled.png")


def encode_walk():
    with (EVIDENCE / "walk_setup.csv").open(newline="", encoding="utf-8") as source:
        setup = next(csv.DictReader(source))
    pattern = REPO / setup["temporary_frames"] / "%05d.png"
    command = shutil.which("ffmpeg")
    if command is None:
        raise RuntimeError("FFmpeg is missing from PATH")
    subprocess.run(
        [command, "-hide_banner", "-loglevel", "error", "-y", "-framerate", setup["capture_fps"],
         "-i", str(pattern), "-vf", "scale=out_color_matrix=bt709",
         "-c:v", "libx264", "-preset", "fast", "-crf", "18", "-pix_fmt", "yuv420p",
         "-colorspace", "bt709", "-color_range", "tv", "-movflags", "+faststart",
         str(EVIDENCE / "player_walk.mp4")],
        check=True,
    )
    measure_video(command)


def measure_video(command):
    measurement = subprocess.run(
        [command, "-hide_banner", "-loglevel", "error", "-i", str(EVIDENCE / "player_walk.mp4"),
         "-vf", "signalstats,metadata=print:key=lavfi.signalstats.YAVG:file=-", "-f", "null", "-"],
        text=True, capture_output=True, check=True,
    )
    values = [float(line.split("=", 1)[1]) for line in measurement.stdout.splitlines()
              if line.startswith("lavfi.signalstats.YAVG=")]
    with (EVIDENCE / "walk_video_luma.csv").open("w", newline="", encoding="utf-8") as file:
        rows = csv.writer(file)
        rows.writerow(["decoded_frame", "mean_luma_255", "abs_mean_luma_delta"])
        previous = None
        for i, value in enumerate(values):
            luma = (value - 16) * 255 / 219
            delta = 0 if previous is None else abs(luma - previous)
            rows.writerow([i, f"{luma:.4f}", f"{delta:.4f}"])
            previous = luma


if __name__ == "__main__":
    label("01_overview", "80 m × 80 m terrain and continuous route",
          "Ochre route connects both level end collars. Blue water crosses the middle. Fitted cave on the east approach.",
          [("West collar", (.355, .367), (-139, -45)), ("Ford", (.522, .493), (9, -80)),
           ("Cave", (.605, .572), (57, -43)), ("East collar", (.692, .675), (72, 39))])
    label("02_stream", "Stream banks and shallow ford",
          "Water surface fits the solid bed. The route crosses the stream at the open bank near the foreground.")
    label("03_cave", "Fitted cave interior",
          "View along the route toward the east collar. The floor continues between solid walls and beneath the fitted roof.")
    encode_walk()
