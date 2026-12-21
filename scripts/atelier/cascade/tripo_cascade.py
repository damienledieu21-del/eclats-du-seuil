# Atelier Éclats du Seuil — cascade de glace sculptée (V3.23.17) : modèle brut généré chez Tripo (text_to_model), d'après tripo_vallee.py.
#   python -I tripo_cascade.py <dossier des bruts> G01        génère (ou reprend) le modèle
#   python -I tripo_cascade.py <dossier des bruts> compte     crédits comptés par Tripo pour chaque tâche du dossier, et leur somme
# La clé n'est ni dans ce script ni dans le dépôt : elle est lue dans le fichier nommé par TRIPO_KEY_FILE (défaut ~/.secrets/tripo_api_key),
# jamais écrite ni affichée. Le brut va dans <bruts>/<code>/ : le modèle .glb et « tache.json » (sans adresse signée). L'identifiant de la
# tâche est écrit dès sa création, avant l'attente : une génération interrompue est reprise par son identifiant (aucune seconde dépense).
# Une tâche réussie n'est relancée qu'avec REFAIRE=1, et jamais plus de ESSAIS tâches (2 par défaut : la décision de Damien du
# 18 décembre 2026 vaut pour un seul modèle, une ou deux tentatives au plus). Le compte est partagé avec d'autres ateliers : seul le champ
# « consumed_credit » de chaque tâche dit ce qu'elle a coûté, pas la baisse du solde. Qualité : texture détaillée (texture_quality).
import json, os, sys, time, urllib.request

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))   # sous « python -I », le dossier du script n'est pas dans sys.path
import tripo_sur  # noqa: E402

API = "https://api.tripo3d.ai/v2/openapi"
HERE = os.path.dirname(os.path.abspath(__file__))
NEGATIVE = "ground plane, terrain, grass, liquid water, river, pool, people, character, animal, building, multiple objects, low quality, blurry"


def key():
    with open(os.path.expanduser(os.environ.get("TRIPO_KEY_FILE", "~/.secrets/tripo_api_key"))) as f:
        return f.read().strip()


def call(path, body=None):
    req = urllib.request.Request(API + path, data=json.dumps(body).encode() if body is not None else None,
                                 headers={"Authorization": "Bearer " + key(), "Content-Type": "application/json", "User-Agent": "curl/8.5.0"})
    with urllib.request.urlopen(req, timeout=120) as r:
        return json.loads(r.read())


def write(folder, note):
    tripo_sur.ecrire_json(os.path.join(folder, "tache.json"), note)   # temporaire puis remplacement d'un coup


def generate(out, sheet, style):
    folder = os.path.join(out, sheet["code"])
    os.makedirs(folder, exist_ok=True)
    path = os.path.join(folder, "tache.json")
    note = None
    if os.path.exists(path):
        with open(path, encoding="utf-8") as f:
            note = json.load(f)

    def create():   # appelée seulement quand une nouvelle tâche (payante) est permise : sans tâche notée, après un échec ou avec REFAIRE=1
        previous = (note.get("anciennes", []) + [note["tache"]]) if note else []
        if len(previous) >= int(os.environ.get("ESSAIS", "2")):
            raise SystemExit(sheet["code"] + " : plus de tentative permise (" + str(len(previous)) + " déjà faites)")
        prompt = sheet["description"] + " " + style
        if len(prompt) > 1024:
            raise SystemExit(sheet["code"] + " : description trop longue (" + str(len(prompt)) + " caractères)")
        body = {"type": "text_to_model", "prompt": prompt, "negative_prompt": NEGATIVE, "texture": True, "pbr": True,
                "texture_quality": os.environ.get("TEXTURE_QUALITY", "detailed"), "face_limit": int(os.environ.get("FACE_LIMIT", "40000"))}
        if os.environ.get("MODEL_VERSION"):
            body["model_version"] = os.environ["MODEL_VERSION"]
        task = call("/task", body)["data"]["task_id"]
        fresh = {"anciennes": previous, "code": sheet["code"], "nom": sheet["nom"], "tache": task, "etat": None, "credits": None, "corps": body}
        write(folder, fresh)   # l'identifiant d'abord
        return fresh

    # V3.24.9 : une tâche réussie dont le .glb manque (ou est vide, ou tronqué) est retéléchargée par son identifiant, sans nouvelle dépense ;
    # le téléchargement passe par un temporaire remplacé d'un coup (voir tripo_sur.py).
    _, ok = tripo_sur.etape_modele(call, note, os.path.join(folder, sheet["nom"] + ".glb"), os.path.join(folder, "apercu_tripo.webp"), create,
                                   lambda done: write(folder, done), refaire=bool(os.environ.get("REFAIRE")), nom=sheet["code"])
    return ok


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
        print("total :", total, "crédits ; solde (compte partagé) :", call("/user/balance")["data"]["balance"])
        sys.exit(0)
    sheets = json.load(open(os.path.join(HERE, "modeles.json")))
    ok = True
    for sheet in sheets["modeles"]:
        if sheet["code"] in wanted:
            ok = generate(out, sheet, sheets["style"]) and ok
    sys.exit(0 if ok else 1)
