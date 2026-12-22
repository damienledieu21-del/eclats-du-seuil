# Atelier Éclats du Seuil — Cadre des Vallons (V3.24.10) : modèle brut généré chez Tripo (text_to_model), d'après cascade/tripo_cascade.py.
#   python -I tripo_cadre.py <dossier des bruts> K01        génère (ou reprend) le modèle
#   python -I tripo_cadre.py <dossier des bruts> compte     crédits comptés par Tripo pour chaque tâche du journal et du dossier, et leur somme
# La clé n'est ni dans ce script ni dans le dépôt : elle est lue dans le fichier nommé par TRIPO_KEY_FILE (défaut ~/.secrets/tripo_api_key),
# jamais écrite ni affichée. Le brut va dans <bruts>/<code>/ : le modèle .glb et « tache.json » (sans adresse signée). L'identifiant de la
# tâche est écrit dès sa création, avant l'attente : une génération interrompue est reprise par son identifiant (aucune seconde dépense).
# PLAFOND STRICT (décision de Damien du 21 décembre 2026, 21 h 16) : 45 crédits, reprises comprises. Le journal commun à tous les dossiers de
# bruts est depenses.json, versionné à côté de ce script (à committer après chaque dépense : un autre clone ne la voit qu'ensuite).
#   - avant tout appel payant, une RÉSERVATION (sans identifiant) y est inscrite, sous verrou et d'un coup ; journal absent, illisible, verrouillé
#     ou non inscriptible : rien n'est commandé ; l'identifiant la complète dès la réponse de Tripo, puis l'état et les crédits réels à la fin ;
#   - une réservation restée sans identifiant (commande en cours, ou arrêtée entre les deux) compte pour COUT et bloque toute nouvelle commande ;
#     elle n'est retirée d'elle-même que si l'appel a franchement été refusé (clé illisible, réponse HTTP de REFUS) ;
#   - une tâche inscrite sans résultat est reprise depuis n'importe quel dossier, jamais doublée ; une fiche déjà réussie demande REFAIRE=1 ;
#   - une nouvelle tâche (COUT crédits, texture courante) est refusée si, avec toutes les tâches connues (journal et note locale, une fois par
#     identifiant ; dépense inconnue : COUT), elle dépasserait le plafond. Téléchargements et notes : garde-fous de tripo_sur.py.
import contextlib, copy, json, os, sys, time, urllib.error, urllib.request, uuid

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))   # sous « python -I », le dossier du script n'est pas dans sys.path
import tripo_sur  # noqa: E402

API = "https://api.tripo3d.ai/v2/openapi"
HERE = os.path.dirname(os.path.abspath(__file__))
PLAFOND = 45   # crédits, reprises comprises
COUT = 20      # crédits d'un modèle texturé (qualité de texture courante)
REFUS = (400, 401, 403, 404, 422, 429)   # réponses HTTP qui disent qu'aucune tâche n'a été créée ; tout autre échec laisse un doute
ATTENTE_VERROU = 10   # secondes ; le verrou n'est jamais gardé pendant un appel à Tripo
NEGATIVE = "text, letters, numbers, logo, watermark, wall, room, easel, glass reflection, people, animal, multiple objects, low quality, blurry"


class NonEnvoye(Exception):
    """L'appel n'est jamais parti."""


def key():
    try:
        with open(os.path.expanduser(os.environ.get("TRIPO_KEY_FILE", "~/.secrets/tripo_api_key"))) as f:
            return f.read().strip()
    except OSError as e:
        raise NonEnvoye("clé illisible (%s)" % type(e).__name__)


def call(path, body=None):
    req = urllib.request.Request(API + path, data=json.dumps(body).encode() if body is not None else None,
                                 headers={"Authorization": "Bearer " + key(), "Content-Type": "application/json", "User-Agent": "curl/8.5.0"})
    with urllib.request.urlopen(req, timeout=120) as r:
        return json.loads(r.read())


def write(folder, note):
    tripo_sur.ecrire_json(os.path.join(folder, "tache.json"), note)   # temporaire puis remplacement d'un coup


def journal_path():
    return os.path.join(HERE, "depenses.json")


def lire_journal():
    """depenses.json en entier ; absent ou illisible, il arrête tout (jamais compté pour rien)."""
    try:
        with open(journal_path(), encoding="utf-8") as f:
            doc = json.load(f)
        if not all(isinstance(t, dict) and "tache" in t and "credits" in t for t in doc["taches"]):
            raise ValueError("tâches mal formées")
        return doc
    except (OSError, ValueError, KeyError, TypeError) as e:
        raise SystemExit("journal des dépenses depenses.json absent ou illisible (%s) : rien n'est commandé." % type(e).__name__)


@contextlib.contextmanager
def journal():
    """Le journal, sous verrou (fichier créé en O_EXCL, retiré à la sortie) : relu, donné à modifier, puis réécrit d'un coup s'il a changé. Une
    erreur dans le bloc n'écrit rien. Verrou occupé trop longtemps ou écriture impossible : SystemExit."""
    lock, limit = journal_path() + ".verrou", time.monotonic() + ATTENTE_VERROU
    while True:
        try:
            os.close(os.open(lock, os.O_CREAT | os.O_EXCL | os.O_WRONLY))
            break
        except FileExistsError:
            if time.monotonic() >= limit:
                raise SystemExit("journal des dépenses verrouillé par une autre commande : réessayer ; si aucune ne tourne, retirer " + lock)
            time.sleep(0.05)
        except OSError as e:
            raise SystemExit("journal des dépenses non inscriptible (%s)." % type(e).__name__)
    try:
        doc = lire_journal()
        before = copy.deepcopy(doc)
        yield doc
        if doc != before:
            doc["total"] = sum(t["credits"] or 0 for t in doc["taches"])
            try:
                tripo_sur.ecrire_json(journal_path(), doc)
            except OSError as e:
                raise SystemExit("journal des dépenses non inscriptible (%s)." % type(e).__name__)
    finally:
        os.remove(lock)


def local_tasks(note):
    """Les tâches de la note locale d'une fiche, anciennes comprises, avec le code et le nom de la fiche."""
    return [dict(t, code=note.get("code"), nom=note.get("nom")) for t in note.get("anciennes", []) + [note]] if note else []


def inscrire(taches, news):
    """Porte « news » dans la liste « taches » du journal (modifiée sur place), une fois par identifiant : une tâche connue garde la plus grande
    dépense relevée et reste réussie si l'un des deux le dit ; une réservation du même jeton reçoit son identifiant."""
    for t in news:
        old = next((x for x in taches if x["tache"] and x["tache"] == t["tache"]), None)
        if old is None and t.get("reservation"):
            old = next((x for x in taches if x.get("reservation") == t["reservation"]), None)
        if old is None:
            old = {"code": t.get("code"), "nom": t.get("nom"), "tache": t["tache"], "etat": None, "credits": None}
            taches.append(old)
        credits = [c for c in (old["credits"], t.get("credits")) if c is not None]
        old["tache"] = old["tache"] or t["tache"]
        old["credits"] = max(credits) if credits else None
        old["etat"] = "success" if "success" in (old.get("etat"), t.get("etat")) else t.get("etat") or old.get("etat")
        if old["tache"]:
            old.pop("reservation", None)


def known(note, book):
    """Toutes les tâches déjà engagées, une fois par identifiant : celles du journal « book », puis celles de la note locale. Une réservation sans
    identifiant est rangée sous son jeton. Ne modifie ni l'un ni l'autre."""
    taches = copy.deepcopy(book)
    inscrire(taches, local_tasks(note))
    return {t["tache"] or "réservation %s" % (t.get("reservation") or i): {"credits": t["credits"], "etat": t.get("etat")} for i, t in enumerate(taches)}


def spent(tasks):
    """Crédits engagés par ces tâches (known) ; une dépense inconnue compte pour COUT."""
    return sum(COUT if t["credits"] is None else t["credits"] for t in tasks.values())


def reporter(news):
    """Porte des tâches (identifiant, état, crédits) au journal. Après un paiement, un échec ici ne perd rien : il est dit, la réservation ou la
    tâche inscrite compte toujours, et la note locale sera reportée à la prochaine commande."""
    try:
        taches = lire_journal()["taches"]
        after = copy.deepcopy(taches)
        inscrire(after, news)
        if after != taches:
            with journal() as doc:
                inscrire(doc["taches"], news)
        return True
    except SystemExit as e:
        print("ATTENTION, journal des dépenses pas à jour :", e, flush=True)
        return False


def reserver(sheet, note):
    """Sous verrou : porte la note locale au journal, puis rend (None, tâche en cours à reprendre) ou (jeton, None) après avoir inscrit une
    réservation ; SystemExit, sans rien commander, si une nouvelle tâche n'est pas permise."""
    code = sheet["code"]
    with journal() as doc:
        taches = doc["taches"]
        inscrire(taches, local_tasks(note))
        if any(not t["tache"] for t in taches):
            raise SystemExit("%s : une réservation sans identifiant est dans depenses.json (commande en cours, ou arrêtée avant la réponse de Tripo) : "
                             "rien n'est commandé. Si aucune commande ne tourne, regarder les tâches du compte Tripo, puis écrire l'identifiant de la "
                             "tâche dans depenses.json, ou retirer la ligne si aucune n'a été créée." % code)
        own = [t for t in taches if t["code"] == code]
        running = [t["tache"] for t in own if tripo_sur.etat_note(t)["etat"] is None]
        if running:
            return None, running[-1]
        done = [t["tache"] for t in own if t["etat"] == "success"]
        if done and not os.environ.get("REFAIRE"):
            raise SystemExit("%s : déjà généré (tâche %s, depenses.json) : rien n'est commandé ; une nouvelle tâche (dépense) demande REFAIRE=1." % (code, ", ".join(done)))
        engaged = spent(known(None, taches))
        if engaged + COUT > PLAFOND:
            raise SystemExit("%s : plafond de %d crédits (%d déjà engagés, %d de plus demandés) : rien n'est commandé." % (code, PLAFOND, engaged, COUT))
        token = uuid.uuid4().hex
        taches.append({"code": code, "nom": sheet["nom"], "tache": None, "etat": None, "credits": None, "reservation": token})
    return token, None


def liberer(token):
    """Retire une réservation dont l'appel a franchement été refusé (aucune tâche créée)."""
    try:
        with journal() as doc:
            doc["taches"][:] = [t for t in doc["taches"] if t.get("reservation") != token]
    except SystemExit as e:
        print("ATTENTION, réservation non retirée de depenses.json :", e, flush=True)


def commander(token, body):
    """L'appel payant ; rend l'identifiant. La réservation n'est libérée que si aucune tâche n'a pu être créée."""
    try:
        return call("/task", body)["data"]["task_id"]
    except NonEnvoye as e:
        liberer(token)
        raise SystemExit("rien n'est commandé : %s." % e)
    except urllib.error.HTTPError as e:
        if e.code in REFUS:
            liberer(token)
            raise SystemExit("commande refusée par Tripo (HTTP %d) : rien n'est commandé." % e.code)
        raise SystemExit("réponse HTTP %d de Tripo : la tâche a peut-être été créée ; la réservation reste dans depenses.json." % e.code)
    except tripo_sur.DOWNLOAD_ERRORS + (KeyError,) as e:
        raise SystemExit("réponse de Tripo perdue (%s) : la tâche a peut-être été créée ; la réservation reste dans depenses.json." % type(e).__name__)


def generate(out, sheet, style):
    folder = os.path.join(out, sheet["code"])
    os.makedirs(folder, exist_ok=True)
    path = os.path.join(folder, "tache.json")
    note = None
    if os.path.exists(path):
        with open(path, encoding="utf-8") as f:
            note = json.load(f)

    if note:
        reporter(local_tasks(note))   # ce que ce dossier sait de plus que le journal (réponse reçue juste avant un arrêt)

    def create():   # appelée seulement quand une nouvelle tâche (payante) est permise : sans tâche notée, après un échec ou avec REFAIRE=1
        prompt = sheet["description"] + " " + style
        if len(prompt) > 1024:
            raise SystemExit(sheet["code"] + " : description trop longue (" + str(len(prompt)) + " caractères)")
        body = {"type": "text_to_model", "prompt": prompt, "negative_prompt": NEGATIVE, "texture": True, "pbr": True, "face_limit": 20000}
        token, task = reserver(sheet, note)   # d'abord le journal
        if task:
            print(sheet["code"], "tâche déjà en cours dans depenses.json : reprise, aucune nouvelle dépense", flush=True)
        else:
            task = commander(token, body)
        previous = [{k: t[k] for k in ("tache", "etat", "credits")} for t in local_tasks(note) if t["tache"] != task]
        fresh = {"anciennes": previous, "code": sheet["code"], "nom": sheet["nom"], "tache": task, "etat": None, "credits": None, "corps": body}
        if token:
            fresh["reservation"] = token
            reporter(local_tasks(fresh))   # l'identifiant d'abord, au journal commun puis dans la note locale
        write(folder, fresh)
        return fresh

    def save(done):
        write(folder, done)
        reporter(local_tasks(done))   # état et crédits réels

    _, ok = tripo_sur.etape_modele(call, note, os.path.join(folder, sheet["nom"] + ".glb"), os.path.join(folder, "apercu_tripo.webp"), create,
                                   save, refaire=bool(os.environ.get("REFAIRE")), nom=sheet["code"])
    return ok


def compte(out):
    """Relève chez Tripo les crédits de chaque tâche connue (journal commun et notes de « out »), les porte au journal et rend leur somme."""
    taches = lire_journal()["taches"]
    for code in sorted(os.listdir(out)):
        path = os.path.join(out, code, "tache.json")
        if os.path.exists(path):
            with open(path, encoding="utf-8") as f:
                inscrire(taches, local_tasks(json.load(f)))
    total = 0
    for t in taches:
        if not t["tache"]:
            print(t["code"], t["nom"], "réservation sans identifiant, comptée", COUT)
            continue
        data = call("/task/" + t["tache"])["data"]
        if data["status"] in tripo_sur.DONE:
            t = dict(t, etat=data["status"], credits=data.get("consumed_credit"))
        reporter([t])
        total += data.get("consumed_credit") or 0
        print(t["code"], t["nom"], t["tache"], data.get("consumed_credit"))
    return total


if __name__ == "__main__":
    out, wanted = sys.argv[1], sys.argv[2:]
    if wanted == ["compte"]:
        total = compte(out)
        print("total :", total, "crédits ; solde (compte partagé) :", call("/user/balance")["data"]["balance"])
        sys.exit(0)
    with open(os.path.join(HERE, "modeles.json"), encoding="utf-8") as f:
        sheets = json.load(f)
    ok = True
    for sheet in sheets["modeles"]:
        if sheet["code"] in wanted:
            ok = generate(out, sheet, sheets["style"]) and ok
    sys.exit(0 if ok else 1)
