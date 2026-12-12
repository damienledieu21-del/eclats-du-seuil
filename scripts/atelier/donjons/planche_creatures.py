# Atelier Éclats du Seuil — créatures et chefs des donjons (V3.18.1) : planche de contrôle d'un modèle fini.
#   python3 -I planche_creatures.py <rendus> <sortie> <nom> [<nom>…]
#   rendus : les planches de poses par prise de finir_creatures.py (<nom>_<prise>.png, six poses) ; sortie : creature_<nom>.jpg, les
#   prises l'une sous l'autre (attente, marche, attaque, mort), le nom de la prise en marge. Aucun secret, aucun réseau.
import os, sys
from PIL import Image, ImageDraw

TAKES = ("Idle", "Walk", "Attack", "Death")
LABELS = {"Idle": "attente", "Walk": "marche", "Attack": "attaque", "Death": "mort"}

if __name__ == "__main__":
    shots, out = sys.argv[1], sys.argv[2]
    for name in sys.argv[3:]:
        rows = [(t, Image.open(os.path.join(shots, name + "_" + t + ".png")).convert("RGB")) for t in TAKES if os.path.exists(os.path.join(shots, name + "_" + t + ".png"))]
        width = 1500
        rows = [(t, im.resize((width, round(im.height * width / im.width)))) for t, im in rows]
        sheet = Image.new("RGB", (width, sum(im.height for _, im in rows)), (60, 62, 66))
        y = 0
        for t, im in rows:
            sheet.paste(im, (0, y))
            ImageDraw.Draw(sheet).text((6, y + 6), name + " — " + LABELS[t], fill=(255, 255, 140))
            y += im.height
        sheet.save(os.path.join(out, "creature_" + name + ".jpg"), quality=82)
        print(name, sheet.size)
