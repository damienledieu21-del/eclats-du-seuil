# Atelier Éclats du Seuil — Cadre des Vallons (V3.24.10) : modèle brut généré chez Tripo (text_to_model), d'après cascade/tripo_cascade.py.
#   python -I tripo_cadre.py <dossier des bruts> K01        génère (ou reprend) le modèle
#   python -I tripo_cadre.py <dossier des bruts> compte     crédits comptés par Tripo pour chaque tâche du dossier, et leur somme
# La clé n'est ni dans ce script ni dans le dépôt : elle est lue dans le fichier nommé par TRIPO_KEY_FILE (défaut ~/.secrets/tripo_api_key),
# jamais écrite ni affichée. Le brut va dans <bruts>/<code>/ : le modèle .glb et « tache.json » (sans adresse signée). L'identifiant de la
# tâche est écrit dès sa création, avant l'attente : une génération interrompue est reprise par son identifiant (aucune seconde dépense).
# PLAFOND STRICT (décision de Damien du 21 décembre 2026, 21 h 16) : 45 crédits, reprises comprises. Une nouvelle tâche (COUT crédits, texture
# courante) est refusée AVANT tout appel payant si les tâches déjà notées plus elle le dépasseraient ; une tâche notée dont la dépense n'est
# pas connue compte pour COUT. Une tâche réussie n'est relancée qu'avec REFAIRE=1. Téléchargements et notes : garde-fous de tripo_sur.py.
import json, os, sys, urllib.request

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))   # sous « python -I », le dossier du script n'est pas dans sys.path
import tripo_sur  # noqa: E402

API = "https://api.tripo3d.ai/v2/openapi"
HERE = os.path.dirname(os.path.abspath(__file__))
PLAFOND = 45   # crédits, reprises comprises
COUT = 20      # crédits d'un modèle texturé (qualité de texture courante)
NEGATIVE = "text, letters, numbers, logo, watermark, wall, room, easel, glass reflection, people, animal, multiple objects, low quality, blurry"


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


def spent(note):
    """Crédits engagés par la note d'une fiche, anciennes tâches comprises ; une dépense inconnue compte pour COUT."""
    if not note:
        return 0
    return sum(COUT if t.get("credits") is None else t["credits"] for t in note.get("anciennes", []) + [note])


def generate(out, sheet, style):
    folder = os.path.join(out, sheet["code"])
    os.makedirs(folder, exist_ok=True)
    path = os.path.join(folder, "tache.json")
    note = None
    if os.path.exists(path):
        with open(path, encoding="utf-8") as f:
            note = json.load(f)

    def create():   # appelée seulement quand une nouvelle tâche (payante) est permise : sans tâche notée, après un échec ou avec REFAIRE=1
        if spent(note) + COUT > PLAFOND:
            raise SystemExit("%s : plafond de %d crédits (%d déjà engagés, %d de plus demandés) : rien n'est commandé." % (sheet["code"], PLAFOND, spent(note), COUT))
        prompt = sheet["description"] + " " + style
        if len(prompt) > 1024:
            raise SystemExit(sheet["code"] + " : description trop longue (" + str(len(prompt)) + " caractères)")
        body = {"type": "text_to_model", "prompt": prompt, "negative_prompt": NEGATIVE, "texture": True, "pbr": True, "face_limit": 20000}
        previous = (note.get("anciennes", []) + [{k: note[k] for k in ("tache", "etat", "credits")}]) if note else []
        task = call("/task", body)["data"]["task_id"]
        fresh = {"anciennes": previous, "code": sheet["code"], "nom": sheet["nom"], "tache": task, "etat": None, "credits": None, "corps": body}
        write(folder, fresh)   # l'identifiant d'abord
        return fresh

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
            with open(path, encoding="utf-8") as f:
                note = json.load(f)
            for t in note.get("anciennes", []) + [note]:
                credits = call("/task/" + t["tache"])["data"].get("consumed_credit") or 0
                total += credits
                print(code, note["nom"], t["tache"], credits)
        print("total :", total, "crédits ; solde (compte partagé) :", call("/user/balance")["data"]["balance"])
        sys.exit(0)
    with open(os.path.join(HERE, "modeles.json"), encoding="utf-8") as f:
        sheets = json.load(f)
    ok = True
    for sheet in sheets["modeles"]:
        if sheet["code"] in wanted:
            ok = generate(out, sheet, sheets["style"]) and ok
    sys.exit(0 if ok else 1)
