# Atelier Éclats du Seuil — Cadre des Vallons (V3.24.10) : modèle brut généré chez Tripo (text_to_model), d'après cascade/tripo_cascade.py.
#   python -I tripo_cadre.py <dossier des bruts> K01        génère (ou reprend) le modèle
#   python -I tripo_cadre.py <dossier des bruts> compte     crédits comptés par Tripo pour chaque tâche du dossier, et leur somme
# La clé n'est ni dans ce script ni dans le dépôt : elle est lue dans le fichier nommé par TRIPO_KEY_FILE (défaut ~/.secrets/tripo_api_key),
# jamais écrite ni affichée. Le brut va dans <bruts>/<code>/ : le modèle .glb et « tache.json » (sans adresse signée). L'identifiant de la
# tâche est écrit dès sa création, avant l'attente : une génération interrompue est reprise par son identifiant (aucune seconde dépense).
# PLAFOND STRICT (décision de Damien du 21 décembre 2026, 21 h 16) : 45 crédits, reprises comprises. Une nouvelle tâche (COUT crédits, texture
# courante) est refusée AVANT tout appel payant si les tâches déjà faites plus elle le dépasseraient ; une tâche dont la dépense n'est pas
# connue compte pour COUT. Les tâches déjà faites sont celles de tache.json ET celles de depenses.json (versionné, à côté de ce script),
# comptées une fois par identifiant : un dossier de bruts neuf ne remet pas le compteur à zéro. Une fiche qui a déjà une tâche réussie dans
# l'un ou l'autre n'est relancée qu'avec REFAIRE=1. Téléchargements et notes : garde-fous de tripo_sur.py.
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


def ledger():
    """Les tâches de depenses.json (versionné) ; aucune si le fichier n'existe pas ; un fichier illisible arrête tout (jamais compté pour rien)."""
    path = os.path.join(HERE, "depenses.json")
    if not os.path.exists(path):
        return []
    with open(path, encoding="utf-8") as f:
        return json.load(f)["taches"]


def known(note, book):
    """Toutes les tâches déjà faites, une fois par identifiant : celles de depenses.json, puis celles de la note locale (anciennes comprises).
    Connue des deux côtés, une tâche garde la plus grande dépense relevée (None : inconnue des deux) et reste réussie si l'un des deux le dit."""
    tasks = {}
    for t in book + ((note.get("anciennes", []) + [note]) if note else []):
        old = tasks.get(t["tache"], {})
        credits = [c for c in (old.get("credits"), t.get("credits")) if c is not None]
        tasks[t["tache"]] = {"credits": max(credits) if credits else None, "etat": "success" if "success" in (old.get("etat"), t.get("etat")) else t.get("etat")}
    return tasks


def spent(tasks):
    """Crédits engagés par ces tâches (known) ; une dépense inconnue compte pour COUT."""
    return sum(COUT if t["credits"] is None else t["credits"] for t in tasks.values())


def generate(out, sheet, style):
    folder = os.path.join(out, sheet["code"])
    os.makedirs(folder, exist_ok=True)
    path = os.path.join(folder, "tache.json")
    note = None
    if os.path.exists(path):
        with open(path, encoding="utf-8") as f:
            note = json.load(f)

    def create():   # appelée seulement quand une nouvelle tâche (payante) est permise : sans tâche notée, après un échec ou avec REFAIRE=1
        book = ledger()   # le plafond vaut pour toutes les tâches du dossier cadre/
        done = [i for i, t in known(note, [t for t in book if t["code"] == sheet["code"]]).items() if t["etat"] == "success"]
        if done and not os.environ.get("REFAIRE"):
            raise SystemExit("%s : déjà généré (tâche %s, depenses.json) : rien n'est commandé ; une nouvelle tâche (dépense) demande REFAIRE=1." % (sheet["code"], ", ".join(done)))
        engaged = spent(known(note, book))
        if engaged + COUT > PLAFOND:
            raise SystemExit("%s : plafond de %d crédits (%d déjà engagés, %d de plus demandés) : rien n'est commandé." % (sheet["code"], PLAFOND, engaged, COUT))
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
