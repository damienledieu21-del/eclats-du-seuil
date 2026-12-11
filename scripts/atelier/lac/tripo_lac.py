"""Kit du lac (V3.15.2) : commande des modèles à Tripo d'après les fiches de modeles.json.

Usage :  python tripo_lac.py <dossier de travail> [nom ...]
La clé est lue dans le fichier nommé par TRIPO_KEY_FILE (par défaut ~/.secrets/tripo_api_key) ; elle n'est jamais écrite ni affichée.
Chaque modèle : une tâche text_to_model (texture et PBR), suivie jusqu'à la fin, puis le .glb est rangé dans <dossier>/<nom>/<nom>.glb.
Une description (fiche et style) fait 1 024 caractères au plus (au-delà, Tripo refuse la tâche, sans dépense).
Le solde est relevé avant et après chaque commande et noté dans <dossier>/depenses.json (budget du kit : 200 crédits).
"""
import json
import os
import sys
import time
import urllib.request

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
    opener = urllib.request.build_opener()
    opener.addheaders = [("User-Agent", "curl/8.5.0")]
    urllib.request.install_opener(opener)   # téléchargements : même client simple que les appels
    out = sys.argv[1]
    os.makedirs(out, exist_ok=True)   # revue Codex de la PR #352 : avant toute commande payante (le journal des dépenses y est écrit)
    wanted = sys.argv[2:]
    with open(os.path.join(HERE, "modeles.json"), encoding="utf-8") as f:
        sheets = json.load(f)
    log_path = os.path.join(out, "depenses.json")
    log = json.load(open(log_path)) if os.path.exists(log_path) else []
    tasks = []
    for sheet in sheets["modeles"]:
        if wanted and sheet["nom"] not in wanted:
            continue
        before = balance()
        task = call("/task", {"type": "text_to_model", "prompt": sheet["description"] + " " + sheets["style"],
                              "texture": True, "pbr": True, "face_limit": sheet["faces"]})["task_id"]
        time.sleep(3)
        after = balance()
        log.append({"nom": sheet["nom"], "tache": task, "solde_avant": before, "solde_apres": after})
        with open(log_path, "w") as f:
            json.dump(log, f, indent=1)
        print(sheet["nom"], task, "solde", before, "->", after, flush=True)
        tasks.append((sheet["nom"], task))
    for name, task in tasks:
        while True:
            state = call("/task/" + task)
            if state["status"] in ("success", "failed", "cancelled", "banned", "expired", "unknown"):
                break
            time.sleep(8)
        print(name, state["status"], flush=True)
        if state["status"] != "success":
            continue
        result = state.get("output", {})
        url = result.get("pbr_model") or result.get("model") or result.get("base_model")
        folder = os.path.join(out, name)
        os.makedirs(folder, exist_ok=True)
        urllib.request.urlretrieve(url, os.path.join(folder, name + ".glb"))
        if result.get("rendered_image"):
            urllib.request.urlretrieve(result["rendered_image"], os.path.join(folder, name + "_apercu.webp"))


if __name__ == "__main__":
    main()
