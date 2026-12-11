# Atelier Éclats du Seuil — kit de l'abbaye en ruine (V3.15.1) : génération des modèles bruts chez Tripo (text_to_model).
# python -I kit_abbaye_tripo.py <dossier de sortie> <code|tous> [code…]
# La clé n'est jamais dans ce script ni dans le dépôt : elle est lue dans le fichier nommé par TRIPO_KEY_FILE (défaut ~/.secrets/tripo_api_key).
#        kit_abbaye_tripo.py <dossier de sortie> compte      (crédits réellement comptés par Tripo pour chaque tâche du dossier, et leur somme)
# Chaque modèle brut va dans <sortie>/<code>/ (modèle .glb, note de la tâche sans adresse signée) ; le solde est relevé avant et après, mais
# le compte est partagé avec les autres ateliers : seul « consumed_credit » de la tâche dit ce qu'elle a coûté (20 crédits par modèle).
import json, os, sys, time, urllib.request

API = "https://api.tripo3d.ai/v2/openapi"
HERE = os.path.dirname(os.path.abspath(__file__))


def key():
    with open(os.path.expanduser(os.environ.get("TRIPO_KEY_FILE", "~/.secrets/tripo_api_key"))) as f:
        return f.read().strip()


def call(path, body=None):
    req = urllib.request.Request(API + path, data=json.dumps(body).encode() if body is not None else None,
                                 headers={"Authorization": "Bearer " + key(), "Content-Type": "application/json", "User-Agent": "curl/8.5.0"})
    with urllib.request.urlopen(req, timeout=120) as r:
        return json.loads(r.read())


def balance():
    return call("/user/balance")["data"]["balance"]


def generate(out, sheet, style):
    folder = os.path.join(out, sheet["code"])
    os.makedirs(folder, exist_ok=True)
    before = balance()
    body = {"type": "text_to_model", "prompt": sheet["prompt"] + " " + style,
            "negative_prompt": "ground plane, terrain, grass, floor, people, character, multiple objects, low quality, blurry",
            "texture": True, "pbr": True, "face_limit": int(os.environ.get("FACE_LIMIT", "20000"))}
    if os.environ.get("MODEL_VERSION"):
        body["model_version"] = os.environ["MODEL_VERSION"]
    task = call("/task", body)["data"]["task_id"]
    print(sheet["code"], sheet["nom"], "tâche", task, flush=True)
    while True:
        time.sleep(8)
        data = call("/task/" + task)["data"]
        if data["status"] in ("success", "failed", "cancelled", "unknown", "banned", "expired"):
            break
    after = balance()
    old = os.path.join(folder, "tache.json")
    previous = []
    if os.path.exists(old):
        was = json.load(open(old))
        previous = was.get("anciennes", []) + [was["tache"]]
    note = {"anciennes": previous, "code": sheet["code"], "nom": sheet["nom"], "tache": task, "etat": data["status"], "solde_avant": before, "solde_apres": after,
            "credits": data.get("consumed_credit"), "corps": {k: v for k, v in body.items()}}
    if data["status"] == "success":
        result = data.get("output") or {}
        url = result.get("pbr_model") or result.get("model") or (data.get("result", {}).get("pbr_model") or {}).get("url")
        with urllib.request.urlopen(urllib.request.Request(url, headers={"User-Agent": "curl/8.5.0"}), timeout=300) as r, \
                open(os.path.join(folder, sheet["nom"] + ".glb"), "wb") as f:
            f.write(r.read())
    with open(os.path.join(folder, "tache.json"), "w") as f:
        json.dump(note, f, ensure_ascii=False, indent=1)
    print(sheet["code"], data["status"], "crédits de la tâche :", data.get("consumed_credit"), "solde (compte partagé) :", after, flush=True)
    return data["status"] == "success"


if __name__ == "__main__":
    out, wanted = sys.argv[1], sys.argv[2:]
    if wanted == ["compte"]:
        total = 0
        for code in sorted(os.listdir(out)):
            path = os.path.join(out, code, "tache.json")
            if not os.path.exists(path):
                continue
            note = json.load(open(path))
            for task in note.get("anciennes", []) + [note["tache"]]:
                spent = call("/task/" + task)["data"].get("consumed_credit") or 0
                total += spent
                print(code, note["nom"], task, spent)
        print("total :", total, "crédits ; solde (compte partagé) :", balance())
        sys.exit(0)
    sheets = json.load(open(os.path.join(HERE, "kit_abbaye_fiches.json")))
    ok = True
    for sheet in sheets["modeles"]:
        if "prompt" in sheet and ("tous" in wanted or sheet["code"] in wanted):   # sans description : pièce taillée dans une autre (kit_abbaye.py)
            ok = generate(out, sheet, sheets["style"]) and ok
    sys.exit(0 if ok else 1)
