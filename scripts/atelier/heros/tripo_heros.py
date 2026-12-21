"""Kit du héros (V3.15.3) : commande des modèles à Tripo d'après les fiches de modeles.json.

Usage :  python tripo_heros.py <dossier de travail> <nom> [nom ...]      (les noms sont obligatoires : rien n'est commandé par défaut)
La clé est lue dans le fichier nommé par TRIPO_KEY_FILE (par défaut ~/.secrets/tripo_api_key) ; elle n'est jamais écrite ni affichée.
Chaque modèle : une tâche text_to_model (texture et PBR), suivie jusqu'à la fin, puis le .glb est rangé dans <dossier>/<nom>/<nom>.glb.
Une description (fiche et style) fait 1 024 caractères au plus (au-delà, Tripo refuse la tâche, sans dépense).
Le dossier de travail est créé avant toute commande ; l'identifiant de chaque tâche est noté dans <dossier>/depenses.json dès sa création,
puis sa dépense réelle (champ « consumed_credit » de la tâche : le compte est partagé avec d'autres ateliers, le solde ne dit rien).
V3.24.9 (garde-fous de tripo_sur.py) : un nom déjà généré (tâche réussie et .glb reçu) n'est jamais recommandé ; une tâche notée sans résultat est
reprise par son identifiant ; une tâche réussie dont le .glb manque (ou est vide, ou tronqué) est retéléchargée par son identifiant, sans nouvelle
dépense ; une nouvelle tâche (payante) ne part que sans tâche notée, après un échec, ou avec REFAIRE=1 ; les fichiers sont reçus dans un temporaire
vérifié (taille, Content-Length, en-tête glTF) puis remplacés d'un coup ; le journal est écrit d'un coup aussi. Les modèles sont traités l'un après l'autre.
Budget du kit : 180 crédits (BUDGET : 100, puis 80 pour la reprise) ; une commande qui le dépasserait (20 crédits prévus par tâche) est refusée avant tout appel payant.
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
BUDGET = 180   # 100 crédits (10 décembre 2026), puis 80 de plus pour la reprise du 11 décembre (cape refaite, épée, écu, pavois)
PLANNED = 20   # crédits d'une génération text_to_model texturée


def key():
    with open(os.path.expanduser(os.environ.get("TRIPO_KEY_FILE", "~/.secrets/tripo_api_key"))) as f:
        return f.read().strip()


def call(path, body=None):
    request = urllib.request.Request(API + path, data=None if body is None else json.dumps(body).encode(),
                                     headers={"Authorization": "Bearer " + key(), "Content-Type": "application/json", "User-Agent": "curl/8.5.0"})
    with urllib.request.urlopen(request, timeout=120) as answer:
        return json.load(answer)["data"]


def spent(entry):
    """Crédits d'une ligne du journal : la dépense réelle si elle est connue, sinon la dépense prévue."""
    return entry["credits"] if entry.get("credits") is not None else PLANNED


def main():
    out, wanted = sys.argv[1], sys.argv[2:]
    if not wanted:
        sys.exit("Aucun nom donné : rien n'est commandé.")
    os.makedirs(out, exist_ok=True)   # avant toute commande payante (le journal des dépenses y est écrit)
    with open(os.path.join(HERE, "modeles.json"), encoding="utf-8") as f:
        sheets = json.load(f)
    chosen = [s for s in sheets["modeles"] if s["nom"] in wanted]
    if len(chosen) != len(set(wanted)):
        sys.exit("Nom inconnu dans : " + ", ".join(wanted))
    log_path = os.path.join(out, "depenses.json")
    log = []
    if os.path.exists(log_path):
        with open(log_path, encoding="utf-8") as f:
            log = json.load(f)
    refaire = bool(os.environ.get("REFAIRE"))

    def latest(name):
        return next((e for e in reversed(log) if e["nom"] == name), None)

    def glb_of(name):
        return os.path.join(out, name, name + ".glb")

    # Le budget ne compte que les tâches qui partiraient vraiment : une reprise ou un retéléchargement ne dépense rien.
    new_tasks = [s for s in chosen if tripo_sur.decide(tripo_sur.etat_note(latest(s["nom"])), tripo_sur.received(glb_of(s["nom"])), refaire) == "nouvelle"]
    total = sum(spent(e) for e in log)
    if total + PLANNED * len(new_tasks) > BUDGET:
        sys.exit("Budget dépassé : %d crédits déjà comptés, %d demandés, plafond %d." % (total, PLANNED * len(new_tasks), BUDGET))
    envelope = lambda path, body=None: {"data": call(path, body)}   # tripo_sur lit la réponse entière de Tripo

    for sheet in chosen:
        name = sheet["nom"]
        os.makedirs(os.path.join(out, name), exist_ok=True)

        def create(sheet=sheet, name=name):
            task = call("/task", {"type": "text_to_model", "prompt": sheet["description"] + " " + sheets["style"],
                                  "texture": True, "pbr": True, "face_limit": sheet["faces"]})["task_id"]
            entry = {"nom": name, "tache": task, "etat": "lancee", "credits": None}
            log.append(entry)
            tripo_sur.ecrire_json(log_path, log)   # l'identifiant est noté tout de suite
            return entry

        tripo_sur.etape_modele(envelope, latest(name), glb_of(name), os.path.join(out, name, name + "_apercu.webp"), create,
                               lambda done: tripo_sur.ecrire_json(log_path, log), refaire=refaire, nom=name)
    print("total compté :", sum(spent(e) for e in log), "crédits sur", BUDGET, flush=True)


if __name__ == "__main__":
    main()
