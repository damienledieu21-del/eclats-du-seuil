# Atelier Éclats du Seuil — créatures et chefs des donjons (V3.18, V3.18.1) : modèle, squelette et animations chez Tripo.
#   python -I tripo_creatures.py <bruts> generer <code>              modèle texturé (text_to_model), 20 crédits
#   python -I tripo_creatures.py <bruts> verifier <code>             contrôle gratuit : le modèle peut-il recevoir un squelette, et lequel
#   python -I tripo_creatures.py <bruts> riguer <code>               squelette (animate_rig, « rig » de la fiche), 25 crédits
#   python -I tripo_creatures.py <bruts> animer <code> [prise…]      une animation par prise de la fiche (animate_retarget), 10 crédits chacune
#   python -I tripo_creatures.py <bruts> compte                      crédits comptés par Tripo pour chaque tâche du dossier, et leur somme
# V3.18.1 : un squelette à quatre ou six pattes (« quadruped », « hexapod ») demande RIG_VERSION=v2.5-20260210 : sans elle, Tripo prend
# sa version 1.0 (bipèdes seulement) et la tâche échoue, sans rien coûter. Une étape refaite (REFAIRE=1) garde l'ancienne dans les notes.
# La clé n'est ni dans ce script ni dans le dépôt : elle est lue dans le fichier nommé par TRIPO_KEY_FILE (défaut ~/.secrets/tripo_api_key).
# Chaque étape est une DÉPENSE (accord de Damien d'abord). Le plafond BUDGET (crédits, obligatoire) borne la somme des tâches notées dans
# <bruts>/*/taches.json plus l'étape demandée ; le solde est relu avant chaque commande. L'identifiant d'une tâche est écrit dès sa création :
# une étape interrompue est reprise par son identifiant, sans seconde dépense. Une étape réussie n'est refaite qu'avec REFAIRE=1.
import json, os, sys, time, urllib.error, urllib.request

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))   # sous « python -I », le dossier du script n'est pas dans sys.path
from tripo_sur import received, fetch, decide, ecrire_json, DOWNLOAD_ERRORS  # noqa: E402

API = "https://api.tripo3d.ai/v2/openapi"
HERE = os.path.dirname(os.path.abspath(__file__))
PRICES = {"modele": 20, "rig": 25, "animation": 10}   # prix constatés (kits de novembre et de décembre 2026) ; « verification » : gratuit
DONE = ("success", "failed", "cancelled", "unknown", "banned", "expired")


def key():
    with open(os.path.expanduser(os.environ.get("TRIPO_KEY_FILE", "~/.secrets/tripo_api_key"))) as f:
        return f.read().strip()


def call(path, body=None):
    req = urllib.request.Request(API + path, data=json.dumps(body).encode() if body is not None else None,
                                 headers={"Authorization": "Bearer " + key(), "Content-Type": "application/json", "User-Agent": "curl/8.5.0"})
    with urllib.request.urlopen(req, timeout=120) as r:
        return json.loads(r.read())


def notes_of(out):
    found = {}
    for code in sorted(os.listdir(out)) if os.path.isdir(out) else []:
        path = os.path.join(out, code, "taches.json")
        if os.path.exists(path):
            found[code] = json.load(open(path))
    return found


def counted(out):
    """Crédits déjà engagés d'après les notes : le compte de Tripo s'il est connu, sinon le prix prévu de l'étape."""
    total = 0
    for note in notes_of(out).values():
        for step in note["etapes"]:
            total += step["credits"] if step.get("credits") is not None else PRICES.get(step["genre"], 0)
    return total


def guard(out, genre):
    budget = os.environ.get("BUDGET")
    if not budget:
        raise SystemExit("BUDGET=<crédits> est obligatoire : aucune commande sans plafond.")
    price, already = PRICES[genre], counted(out)
    if already + price > int(budget):
        raise SystemExit("Plafond dépassé : %d crédits déjà comptés, %d demandés, plafond %s." % (already, price, budget))
    balance = call("/user/balance")["data"]["balance"]
    if balance < price:
        raise SystemExit("Solde insuffisant : %s crédits, %d demandés." % (balance, price))


def save(out, code, note):
    folder = os.path.join(out, code)
    os.makedirs(folder, exist_ok=True)
    ecrire_json(os.path.join(folder, "taches.json"), note)   # temporaire puis remplacement d'un coup


def wait(task):
    while True:
        data = call("/task/" + task)["data"]
        if data["status"] in DONE:
            return data
        time.sleep(8)


def step(out, sheet, genre, name, body, target, paid=True):
    """Lance (ou reprend) l'étape « name » de la fiche et range son fichier dans « target » ; rend la tâche de Tripo."""
    code = sheet["code"]
    note = notes_of(out).get(code) or {"code": code, "nom": sheet["nom"], "etapes": []}
    last = next((s for s in reversed(note["etapes"]) if s["nom"] == name), None)
    path = os.path.join(out, code, target) if target else None
    action = decide(last, path is None or received(path), bool(os.environ.get("REFAIRE")))   # V3.24.9 : règles de tripo_sur.py
    if action == "fait":
        print(code, name, "déjà fait, tâche", last["tache"], flush=True)
        return last
    if action == "reprendre":
        print(code, name, "reprise de la tâche", last["tache"], flush=True)
    elif action == "retelecharger":
        print(code, name, "fichier absent : sortie reprise de la tâche réussie", last["tache"], "(aucune nouvelle dépense)", flush=True)
    else:
        if paid:
            guard(out, genre)
        task = call("/task", body)["data"]["task_id"]
        last = {"nom": name, "genre": genre, "tache": task, "etat": None, "credits": None, "corps": body}
        note["etapes"].append(last)
        save(out, code, note)   # l'identifiant d'abord
        print(code, name, "tâche", task, flush=True)
    data = wait(last["tache"])
    if action == "retelecharger" and data["status"] != "success":   # la note « success » reste intacte : pas de tâche payante sans REFAIRE=1
        raise SystemExit("%s %s : sortie de la tâche %s indisponible (statut %s) ; une nouvelle tâche (dépense) demande REFAIRE=1."
                         % (code, name, last["tache"], data["status"]))
    last["etat"], last["credits"] = data["status"], data.get("consumed_credit")
    output = data.get("output") or {}
    if genre == "verification":
        last["reponse"] = {k: output.get(k) for k in ("riggable", "rig_type")}
    if data["status"] == "success" and path:
        url = output.get("pbr_model") or output.get("model") or output.get("base_model")
        if isinstance(url, dict):
            url = url.get("url")
        try:
            fetch(url, path)
        except DOWNLOAD_ERRORS as e:   # sortie expirée chez Tripo (7 jours), absente ou coupée
            if action != "retelecharger":
                raise   # la note sur disque n'a pas encore de résultat : la prochaine commande reprend cette tâche, sans nouvelle dépense
            raise SystemExit("%s %s : sortie de la tâche %s introuvable (%s) ; une nouvelle tâche (dépense) demande REFAIRE=1."
                             % (code, name, last["tache"], type(e).__name__))
    if data["status"] == "success" and path and output.get("rendered_image") and genre == "modele":
        try:   # l'aperçu est accessoire : son échec ne fait jamais perdre le modèle déjà reçu
            fetch(output["rendered_image"], os.path.join(out, code, sheet["nom"] + "_apercu.webp"))
        except DOWNLOAD_ERRORS as e:
            print(code, name, "aperçu non reçu (%s) ; le modèle est là." % type(e).__name__, flush=True)
    save(out, code, note)
    print(code, name, data["status"], "crédits de la tâche :", data.get("consumed_credit"), last.get("reponse", ""), flush=True)
    return last


def task_of(out, code, name):
    note = notes_of(out).get(code) or {"etapes": []}
    done = next((s for s in reversed(note["etapes"]) if s["nom"] == name and s["etat"] == "success"), None)
    if not done:
        raise SystemExit(code + " : l'étape « " + name + " » n'est pas faite.")
    return done["tache"]


if __name__ == "__main__":
    out, verb, wanted = sys.argv[1], sys.argv[2], sys.argv[3:]
    if verb == "compte":
        total = 0
        for code, note in notes_of(out).items():
            for s in note["etapes"]:
                spent = call("/task/" + s["tache"])["data"].get("consumed_credit") or 0
                total += spent
                print(code, note["nom"], s["nom"], s["tache"], s["etat"], spent)
        print("total :", total, "crédits ; solde (compte partagé) :", call("/user/balance")["data"]["balance"])
        sys.exit(0)
    sheets = json.load(open(os.path.join(HERE, "modeles.json"), encoding="utf-8"))
    sheet = next((s for s in sheets["modeles"] if s["code"] == wanted[0]), None) if wanted else None
    if sheet is None:
        raise SystemExit("Code inconnu ou absent.")
    name = sheet["nom"]
    if verb == "generer":
        prompt = sheet["description"] + " " + sheets["style"]
        if len(prompt) > 1024:
            raise SystemExit(sheet["code"] + " : description trop longue (" + str(len(prompt)) + " caractères)")
        step(out, sheet, "modele", "modele", {"type": "text_to_model", "prompt": prompt, "negative_prompt": sheets["negatif"], "texture": True,
                                              "pbr": True, "face_limit": sheet.get("faces", 20000)}, name + ".glb")
    elif verb == "verifier":
        step(out, sheet, "verification", "verification", {"type": "animate_prerigcheck", "original_model_task_id": task_of(out, sheet["code"], "modele")},
             None, paid=False)
    elif verb == "riguer":
        if not sheet.get("rig"):
            raise SystemExit(sheet["code"] + " : pas de squelette prévu pour cette fiche (modèle statique, animé par le code).")
        body = {"type": "animate_rig", "original_model_task_id": task_of(out, sheet["code"], "modele"), "out_format": "glb", "rig_type": sheet["rig"]}
        if os.environ.get("RIG_VERSION"):
            body["model_version"] = os.environ["RIG_VERSION"]
        step(out, sheet, "rig", "rig", body, name + "_rig.glb")
    elif verb == "animer":
        takes = [t for t in sheet["prises"] if not wanted[1:] or t["nom"] in wanted[1:]]
        for take in takes:
            step(out, sheet, "animation", "animation_" + take["nom"],
                 {"type": "animate_retarget", "original_model_task_id": task_of(out, sheet["code"], "rig"), "out_format": "glb",
                  "animation": take["preset"], "bake_animation": True}, name + "_" + take["nom"] + ".glb")
    else:
        raise SystemExit("Verbe inconnu : " + verb)
