"""Create labelled review contact sheets from captured Unity frames; no game assets are modified."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

root = Path(__file__).resolve().parents[1]
out = root / "final_v5"
out.mkdir(exist_ok=True)
font = ImageFont.truetype("C:/Windows/Fonts/segoeui.ttf", 16)
frames = Path("C:/Users/pontu/AppData/Local/Temp/v7_finale_review_20261112_0756")


def sheet(items, name):
    canvas = Image.new("RGB", (1280, ((len(items) + 3) // 4) * 205), "#171d22")
    draw = ImageDraw.Draw(canvas)
    for index, (path, label) in enumerate(items):
        x, y = (index % 4) * 320, (index // 4) * 205
        with Image.open(path) as image:
            image.thumbnail((320, 180))
            canvas.paste(image, (x, y + 25))
        draw.text((x + 6, y + 3), label, font=font, fill="white")
    canvas.save(out / name, quality=95)


sheet([(frames / f"frame_{second * 24:05d}.jpg", f"Finale {second:02d}s")
       for second in (0, 4, 8, 12, 16, 20, 24, 28, 32, 36, 40, 44, 46, 48, 52, 55)],
      "V7_finale_contact.jpg")

report = root / "reports" / "V7"
sheet([(report / path, label) for path, label in (
    ("owner_camera_under.jpg", "Actual swimming camera: submerged"),
    ("owner_camera_above.jpg", "Actual swimming camera: raised"),
    ("underwater_down_after.jpg", "Ground-facing underwater fog"),
    ("foot_softfoam.jpg", "Waterfall / fitted bank / soft foam"),
    ("cave_flow_after.jpg", "Downstream cave continuation"),
    ("temple_front_0.jpg", "Dormant original entry"),
    ("temple_front_36.jpg", "Portal / recessed side closure"),
    ("temple_inside_flat.jpg", "Inside: flat solid mask"),
)], "V7_water_temple_contact.jpg")
print("Wrote both labelled V7 contact sheets")
