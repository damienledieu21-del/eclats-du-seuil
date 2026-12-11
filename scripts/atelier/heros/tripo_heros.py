"""Kit du héros (V3.15.3) : commande des modèles à Tripo d'après les fiches de modeles.json.

Usage :  python tripo_heros.py <dossier de travail> <nom> [nom ...]      (les noms sont obligatoires : rien n'est commandé par défaut)
La clé est lue dans le fichier nommé par TRIPO_KEY_FILE (par défaut ~/.secrets/tripo_api_key) ; elle n'est jamais écrite ni affichée.
Chaque modèle : une tâche text_to_model (texture et PBR), suivie jusqu'à la fin, puis le .glb est rangé dans <dossier>/<nom>/<nom>.glb.
Une description (fiche et style) fait 1 024 caractères au plus (au-delà, Tripo refuse la tâche, sans dépense).
Le dossier de travail est créé avant toute commande ; l'identifiant de chaque tâche est noté dans <dossier>/depenses.json dès sa création,
puis sa dépense réelle (champ « consumed_credit » de la tâche : le compte est partagé avec d'autres ateliers, le solde ne dit rien).
Budget du kit : 180 crédits (BUDGET : 100, puis 80 pour la reprise) ; une commande qui le dépasserait (20 crédits prévus par tâche) est refusée avant tout appel payant.
"""
import json
import os
import sys
import time
import urllib.request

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
    opener = urllib.request.build_opener()
    opener.addheaders = [("User-Agent", "curl/8.5.0")]
    urllib.request.install_opener(opener)   # téléchargements : même client simple que les appels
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
    log = json.load(open(log_path)) if os.path.exists(log_path) else []
    total = sum(spent(e) for e in log)
    if total + PLANNED * len(chosen) > BUDGET:
        sys.exit("Budget dépassé : %d crédits déjà comptés, %d demandés, plafond %d." % (total, PLANNED * len(chosen), BUDGET))

    def write():
        with open(log_path, "w") as f:
            json.dump(log, f, indent=1)

    entries = []
    for sheet in chosen:
        task = call("/task", {"type": "text_to_model", "prompt": sheet["description"] + " " + sheets["style"],
                              "texture": True, "pbr": True, "face_limit": sheet["faces"]})["task_id"]
        entry = {"nom": sheet["nom"], "tache": task, "etat": "lancee", "credits": None}
        log.append(entry)
        write()   # l'identifiant est noté tout de suite
        print(sheet["nom"], task, flush=True)
        entries.append(entry)
    for entry in entries:
        name = entry["nom"]
        while True:
            state = call("/task/" + entry["tache"])
            if state["status"] in ("success", "failed", "cancelled", "banned", "expired", "unknown"):
                break
            time.sleep(8)
        entry["etat"] = state["status"]
        entry["credits"] = state.get("consumed_credit")
        write()
        print(name, state["status"], "crédits", entry["credits"], flush=True)
        if state["status"] != "success":
            continue
        result = state.get("output", {})
        url = result.get("pbr_model") or result.get("model") or result.get("base_model")
        folder = os.path.join(out, name)
        os.makedirs(folder, exist_ok=True)
        urllib.request.urlretrieve(url, os.path.join(folder, name + ".glb"))
        if result.get("rendered_image"):
            urllib.request.urlretrieve(result["rendered_image"], os.path.join(folder, name + "_apercu.webp"))
    print("total compté :", sum(spent(e) for e in log), "crédits sur", BUDGET, flush=True)


if __name__ == "__main__":
    main()
