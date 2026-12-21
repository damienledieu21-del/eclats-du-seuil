"""Kit du lac (V3.15.2) : commande des modèles à Tripo d'après les fiches de modeles.json.

Usage :  python tripo_lac.py <dossier de travail> [nom ...]
La clé est lue dans le fichier nommé par TRIPO_KEY_FILE (par défaut ~/.secrets/tripo_api_key) ; elle n'est jamais écrite ni affichée.
Chaque modèle : une tâche text_to_model (texture et PBR), suivie jusqu'à la fin, puis le .glb est rangé dans <dossier>/<nom>/<nom>.glb.
Une description (fiche et style) fait 1 024 caractères au plus (au-delà, Tripo refuse la tâche, sans dépense).
Le solde est relevé avant et après chaque commande et noté dans <dossier>/depenses.json (budget du kit : 200 crédits).
V3.24.9 (garde-fous de tripo_sur.py) : un nom déjà généré (tâche réussie et .glb reçu) n'est jamais recommandé ; une tâche notée sans résultat est
reprise par son identifiant ; une tâche réussie dont le .glb manque (ou est vide, ou tronqué) est retéléchargée par son identifiant, sans nouvelle
dépense ; une nouvelle tâche (payante) ne part que sans tâche notée, après un échec, ou avec REFAIRE=1 ; les fichiers sont reçus dans un temporaire
vérifié (taille, Content-Length, en-tête glTF) puis remplacés d'un coup ; le journal est écrit d'un coup aussi.
"""
import json
import os
import sys
import time
import urllib.request

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))   # sous « python -I », le dossier du script n'est pas dans sys.path
import tripo_sur  # noqa: E402

API = "https://api.tripo3d.ai/v2/openapi"
HERE = os.path.dirname(os.path.abspath(__file__))


def key():
    with open(os.path.expanduser(os.environ.get("TRIPO_KEY_FILE", "~/.secrets/tripo_api_key"))) as f:
        return f.read().strip()


def call(path, body=None):
    request = urllib.request.Request(API + path, data=None if body is None else json.dumps(body).encode(),
                                     headers={"Authorization": "Bearer " + key(), "Content-Type": "application/json", "User-Agent": "curl/8.5.0"})
    with urllib.request.urlopen(request, timeout=120) as answer:
        return json.load(answer)["data"]


def balance():
    return call("/user/balance")["balance"]


def main():
    out = sys.argv[1]
    os.makedirs(out, exist_ok=True)   # revue Codex de la PR #352 : avant toute commande payante (le journal des dépenses y est écrit)
    wanted = sys.argv[2:]
    with open(os.path.join(HERE, "modeles.json"), encoding="utf-8") as f:
        sheets = json.load(f)
    log_path = os.path.join(out, "depenses.json")
    log = []
    if os.path.exists(log_path):
        with open(log_path, encoding="utf-8") as f:
            log = json.load(f)
    refaire = bool(os.environ.get("REFAIRE"))
    envelope = lambda path, body=None: {"data": call(path, body)}   # tripo_sur lit la réponse entière de Tripo
    for sheet in sheets["modeles"]:
        if wanted and sheet["nom"] not in wanted:
            continue
        name = sheet["nom"]
        folder = os.path.join(out, name)
        glb = os.path.join(folder, name + ".glb")
        os.makedirs(folder, exist_ok=True)
        last = next((e for e in reversed(log) if e["nom"] == name), None)
        if last is not None and "etat" not in last:   # journal d'avant V3.24.9 : réussi si le fichier est là, sinon à reprendre par son identifiant
            last["etat"] = "success" if tripo_sur.received(glb) else None

        def create(name=name, sheet=sheet):
            before = balance()
            task = call("/task", {"type": "text_to_model", "prompt": sheet["description"] + " " + sheets["style"],
                                  "texture": True, "pbr": True, "face_limit": sheet["faces"]})["task_id"]
            time.sleep(3)
            entry = {"nom": name, "tache": task, "etat": None, "credits": None, "solde_avant": before, "solde_apres": balance()}
            log.append(entry)
            tripo_sur.ecrire_json(log_path, log)   # l'identifiant d'abord
            return entry

        tripo_sur.etape_modele(envelope, last, glb, os.path.join(folder, name + "_apercu.webp"), create,
                               lambda done: tripo_sur.ecrire_json(log_path, log), refaire=refaire, nom=name)


if __name__ == "__main__":
    main()
