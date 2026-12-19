# Atelier Éclats du Seuil — kit des villageois (V3.24) : planches de contrôle.
#   python3 -I planche_villageois.py <rendus> <sortie>
#   rendus : les images de finir_villageois.py et leur liste (planches.json) ; sortie : villageois_<nom>.jpg (une rangée par modèle,
#   le nom de la vue en marge) et villageois_kit.jpg (les dix modèles au repos de trois quarts, puis dans l'attente). Aucun secret, aucun réseau.
import json, os, sys
from PIL import Image, ImageDraw


def row(tiles, height):
    images = [(label, Image.open(path).convert("RGB")) for label, path in tiles]
    images = [(label, im.resize((round(im.width * height / im.height), height))) for label, im in images]
    sheet = Image.new("RGB", (sum(im.width for _, im in images), height), (60, 62, 66))
    x = 0
    for label, im in images:
        sheet.paste(im, (x, 0))
        ImageDraw.Draw(sheet).text((x + 5, 5), label, fill=(255, 255, 140))
        x += im.width
    return sheet


if __name__ == "__main__":
    shots, out = sys.argv[1], sys.argv[2]
    with open(os.path.join(shots, "planches.json"), encoding="utf-8") as f:
        boards = json.load(f)
    os.makedirs(out, exist_ok=True)
    for name, tiles in boards.items():
        sheet = row(tiles, 420)
        ImageDraw.Draw(sheet).text((5, 405), name, fill=(255, 255, 255))
        sheet.save(os.path.join(out, "villageois_" + name + ".jpg"), quality=84)
        print(name, sheet.size)
    if len(boards) > 1:
        rest = row([(name, dict(t)["repos 3/4"]) for name, t in boards.items()], 360)
        idle = row([(name + " (attente)", dict(t)["attente"]) for name, t in boards.items()], 360)
        kit = Image.new("RGB", (max(rest.width, idle.width), rest.height + idle.height), (60, 62, 66))
        kit.paste(rest, (0, 0))
        kit.paste(idle, (0, rest.height))
        kit.save(os.path.join(out, "villageois_kit.jpg"), quality=84)
        print("kit", kit.size)
