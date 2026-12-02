import csv
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont


ROOT = Path(__file__).resolve().parent
WIDTH, HEIGHT = 480, 270
PAD = 16
TITLE = 58
LABEL = 32


def font(size):
    try:
        return ImageFont.truetype("segoeui.ttf", size)
    except OSError:
        return ImageFont.load_default(size)


def table(name):
    with (ROOT / name).open(encoding="utf-8-sig", newline="") as stream:
        return list(csv.DictReader(stream))


def sheet(name, title, caption, rows, sampling=Image.Resampling.LANCZOS):
    width = WIDTH * 2 + PAD * 3
    height = TITLE + len(rows) * (HEIGHT + LABEL + PAD) + PAD
    panel = Image.new("RGB", (width, height), "#1b2027")
    draw = ImageDraw.Draw(panel)
    draw.text((PAD, 9), title, font=font(23), fill="#ffffff")
    draw.text((PAD, 36), caption, font=font(14), fill="#bec9d5")
    for row, art in enumerate(rows):
        y = TITLE + row * (HEIGHT + LABEL + PAD)
        for column, (file, label) in enumerate(art):
            x = PAD + column * (WIDTH + PAD)
            source = Image.open(ROOT / file).convert("RGB")
            panel.paste(source.resize((WIDTH, HEIGHT), sampling), (x, y))
            draw.text((x, y + HEIGHT + 6), label, font=font(16), fill="#e1e9ed")
    panel.save(ROOT / name, optimize=True)


def worst(mask):
    rows = table(mask + ".csv")
    worst_row = max(rows, key=lambda row: int(row["shell_pixels"]) + int(row["void_pixels"]))
    return int(worst_row["shell_pixels"]), int(worst_row["void_pixels"])


def onset(response):
    return next(
        (f'{float(row["elapsed_seconds"]):.3f} s' for row in table(response + "_frames.csv")
         if int(row["changed_pixels"]) >= 36),
        "No visible response",
    )


if __name__ == "__main__":
    good, bad = worst("mask_reference"), worst("mask_roof_peek")
    sheet("01_mask_contact.png", "Roof and backdrop ID sweep", "White is allowed geometry. Magenta is physical shell. Blue is uncovered background.", [[
        ("mask_reference.png", f"Reference worst view | {good[0]} shell, {good[1]} uncovered pixels"),
        ("mask_roof_peek.png", f"Inner roof disabled | {bad[0]} shell, {bad[1]} uncovered pixels"),
    ]], Image.Resampling.NEAREST)
    isolated = table("light_reference_pixels.csv")[0]
    leaking = table("light_spill_pixels.csv")[0]
    sheet("02_lighting_contact.png", "Two loaded rooms under a local lighting change",
          f'Room B changed in {isolated["b_spill"]} pixels under the local change and {leaking["b_spill"]} with the leaking light enabled.', [
        [("light_reference_a_baseline.png", "Room A | initial cool look"),
         ("light_reference_a_changed.png", "Room A | changed room light and profile")],
        [("light_reference_b_changed.png", "Room B | A changed, isolated"),
         ("light_spill_b_changed.png", "Room B | globally leaking light enabled")],
    ])
    sheet("03_response_contact.png", "Visible interaction response",
          "Fixed camera. First change needs at least 36 pixels over 10/255 RGB change. Deadline 0.4 seconds.", [
        [("response_reference_before.png", "Gate | before the interaction"),
         ("response_reference_first_change.png", f"Gate | first visible change after {onset('response_reference')}")],
        [("response_late_before.png", "Delayed indicator | before the interaction"),
         ("response_late_first_change.png", f"Delayed indicator | first visible change after {onset('response_late')}")],
    ])
