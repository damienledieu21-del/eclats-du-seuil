# Atelier Éclats du Seuil — kit des villageois (V3.24) : modèle texturé et squelette humanoïde chez Tripo.
#   python -I tripo_villageois.py <bruts> solde                         solde du compte (gratuit)
#   python -I tripo_villageois.py <bruts> generer <code>                modèle texturé (text_to_model), 20 crédits
#   python -I tripo_villageois.py <bruts> verifier <code>               contrôle gratuit : le modèle peut-il recevoir un squelette, et lequel
#   python -I tripo_villageois.py <bruts> riguer <code>                 squelette humanoïde aux noms de Mixamo (animate_rig), 25 crédits
#   python -I tripo_villageois.py <bruts> essayer <code>                animation d'essai de la fiche (« essai » : la marche de V01), 10 crédits
#   python -I tripo_villageois.py <bruts> chaine <code> [code…]         generer, verifier puis riguer chaque code, dans l'ordre
#   python -I tripo_villageois.py <bruts> compte                        crédits comptés par Tripo pour chaque tâche du dossier, et leur somme
#   python -I tripo_villageois.py <bruts> releve                        écrit depenses.json (à côté de ce script) d'après les notes, sans réseau
# Décision de Damien du 19 décembre 2026 (20 h 33) : 560 crédits au plus pour tout le kit, reprises comprises (PLAFOND). Le squelette est
# le bipède de Tripo aux noms de Mixamo (rig_type « biped », spec « mixamo ») ; les noms d'os de Mixamo laissent Unity faire un avatar
# Humanoid : le jeu joue ses propres animations humaines. Version : celle par défaut de l'API v2 (« v1.0-20240301 ») ; la v3.0
# (« v3.0-20260909 ») n'existe que dans l'API v3 (openapi.tripo3d.ai, fermée au réseau de la session ; l'API v2 refuse ce numéro, HTTP 400,
# sans dépense) ; le préréglage bipède de la v2.5, qui a échoué pour le golem et le spectre, n'est pas employé.
# La clé n'est ni dans ce script ni dans le dépôt : elle est lue dans le fichier nommé par TRIPO_KEY_FILE (défaut ~/.secrets/tripo_api_key),
# jamais écrite ni affichée. Chaque étape payante est une DÉPENSE : la somme des tâches notées dans <bruts>/*/taches.json (dépense réelle
# relevée par Tripo, sinon prix prévu) plus l'étape demandée ne dépasse jamais PLAFOND ; le solde est relu avant chaque commande.
# L'identifiant d'une tâche est écrit dès sa création : une étape interrompue est reprise par son identifiant, sans seconde dépense.
# Une étape réussie n'est refaite qu'avec REFAIRE=1 (l'ancienne reste dans les notes et compte dans le plafond) ; si seul son fichier
# manque (ou est vide, ou tronqué), sa sortie est retéléchargée par l'identifiant de la tâche, sans nouvelle dépense (decide) ; un
# téléchargement passe par un fichier temporaire remplacé d'un coup, jamais un fichier à moitié écrit à sa place (fetch).
# Les fichiers reçus sont des données : <bruts> est un dossier à part, hors du dépôt, et rien n'y est exécuté.
import json, os, sys, time, urllib.error, urllib.request

API = "https://api.tripo3d.ai/v2/openapi"
HERE = os.path.dirname(os.path.abspath(__file__))
PLAFOND = 560   # crédits, décision de Damien du 19 décembre 2026
PRICES = {"modele": 20, "rig": 25, "animation": 10, "verification": 0}
DONE = ("success", "failed", "cancelled", "unknown", "banned", "expired")


def key():
    with open(os.path.expanduser(os.environ.get("TRIPO_KEY_FILE", "~/.secrets/tripo_api_key"))) as f:
        return f.read().strip()


def call(path, body=None):
    req = urllib.request.Request(API + path, data=json.dumps(body).encode() if body is not None else None,
                                 headers={"Authorization": "Bearer " + key(), "Content-Type": "application/json", "User-Agent": "curl/8.5.0"})
    try:
        with urllib.request.urlopen(req, timeout=120) as r:
            return json.loads(r.read())
    except urllib.error.HTTPError as e:   # refus de Tripo (aucune tâche créée, rien de dépensé) : son motif, jamais la requête
        raise SystemExit("Tripo refuse %s (HTTP %d) : %s" % (path, e.code, e.read().decode("utf-8", "replace")[:400]))


def balance():
    return call("/user/balance")["data"]["balance"]


def notes_of(out):
    found = {}
    for code in sorted(os.listdir(out)) if os.path.isdir(out) else []:
        path = os.path.join(out, code, "taches.json")
        if os.path.exists(path):
            with open(path, encoding="utf-8") as f:
                found[code] = json.load(f)
    return found


def counted(out):
    """Crédits déjà engagés d'après les notes : la dépense relevée par Tripo si elle est connue, sinon le prix prévu de l'étape."""
    total = 0
    for note in notes_of(out).values():
        for s in note["etapes"]:
            total += s["credits"] if s.get("credits") is not None else PRICES.get(s["genre"], 0)
    return total


def guard(out, genre):
    price, already = PRICES[genre], counted(out)
    if already + price > PLAFOND:
        raise SystemExit("Plafond du kit dépassé : %d crédits déjà comptés, %d demandés, plafond %d." % (already, price, PLAFOND))
    left = balance()
    if left < price:
        raise SystemExit("Solde insuffisant : %s crédits, %d demandés." % (left, price))


def save(out, code, note):
    folder = os.path.join(out, code)
    os.makedirs(folder, exist_ok=True)
    with open(os.path.join(folder, "taches.json"), "w", encoding="utf-8") as f:
        json.dump(note, f, ensure_ascii=False, indent=1)


def wait(task):
    while True:
        data = call("/task/" + task)["data"]
        if data["status"] in DONE:
            return data
        time.sleep(8)


# Revue Codex de la PR #406 : un fichier plus petit que ceci (vide ou tronqué par une coupure) ne compte pas comme reçu.
MIN_BYTES = 1024


def glb_problem(path):
    """
    Revue Codex de la PR #406 : un .glb est entier si son en-tête binaire le dit (magie « glTF », puis version et longueur totale sur
    4 octets chacune, petit-boutiste) et que cette longueur est la taille du fichier ; rend le défaut, ou None s'il est entier.
    """
    size = os.path.getsize(path)
    with open(path, "rb") as f:
        head = f.read(12)
    if len(head) < 12 or head[:4] != b"glTF":
        return "en-tête glTF absent"
    declared = int.from_bytes(head[8:12], "little")
    if declared != size:
        return "longueur annoncée %d, %d octets reçus" % (declared, size)
    return None


def received(path):
    """Le fichier d'une étape est-il là, et complet ? (absent, vide, de moins de MIN_BYTES octets ou .glb tronqué : non)"""
    if not os.path.isfile(path) or os.path.getsize(path) < MIN_BYTES:
        return False
    return not path.lower().endswith(".glb") or glb_problem(path) is None


def fetch(url, path, opener=None):
    """
    Télécharge « url » dans « path » sans jamais laisser un fichier tronqué à sa place (revue Codex de la PR #406) : réception dans un
    fichier temporaire du même dossier ; refus si moins de MIN_BYTES octets, si le nombre d'octets reçus n'est pas le Content-Length
    annoncé (une fermeture propre du serveur avant la fin ne lève aucune erreur), ou, pour un .glb, si son en-tête ne dit pas sa taille ;
    remplacement atomique (os.replace) une fois tout vérifié ; en cas d'échec le temporaire est supprimé et l'erreur remonte.
    « opener » : pour les tests hors ligne (par défaut urllib.request.urlopen).
    """
    opener = opener or urllib.request.urlopen
    temp = path + ".partiel"
    try:
        with opener(urllib.request.Request(url, headers={"User-Agent": "curl/8.5.0"}), timeout=600) as r, open(temp, "wb") as f:
            announced = (getattr(r, "headers", None) or {}).get("Content-Length")
            while True:
                block = r.read(1 << 20)
                if not block:
                    break
                f.write(block)
        got = os.path.getsize(temp)
        if got < MIN_BYTES:
            raise ValueError("réponse trop courte (%d octets)" % got)
        if announced is not None and str(announced).strip().isdigit() and int(announced) != got:
            raise ValueError("réponse coupée : %d octets reçus, %s annoncés" % (got, announced))
        if path.lower().endswith(".glb") and glb_problem(temp) is not None:
            raise ValueError("GLB incomplet : " + glb_problem(temp))
        os.replace(temp, path)
    except BaseException:
        if os.path.exists(temp):
            os.remove(temp)
        raise


def decide(last, has_file, refaire):
    """
    Ce que fait une étape d'après sa dernière note (fonction pure, testée hors ligne par test_tripo_villageois.py) :
    « reprendre » une tâche notée sans résultat (son identifiant, sans nouvelle dépense) ; « fait » si elle a réussi et que son fichier
    est là ; « retelecharger » si elle a réussi mais que son fichier manque (revue Codex de la PR #406 : sa sortie est reprise par son
    identifiant, sans nouvelle dépense) ; « nouvelle » (tâche payante) seulement sans tâche notée, après un échec, ou avec REFAIRE=1.
    """
    if last is not None and last["etat"] is None:
        return "reprendre"
    if last is not None and last["etat"] == "success" and not refaire:
        return "fait" if has_file else "retelecharger"
    return "nouvelle"


def step(out, sheet, genre, name, body, target):
    """Lance (ou reprend) l'étape « name » de la fiche et range son fichier dans « target » ; rend la note de l'étape."""
    code = sheet["code"]
    note = notes_of(out).get(code) or {"code": code, "nom": sheet["nom"], "etapes": []}
    last = next((s for s in reversed(note["etapes"]) if s["nom"] == name), None)
    path = os.path.join(out, code, target) if target else None
    action = decide(last, path is None or received(path), bool(os.environ.get("REFAIRE")))
    if action == "fait":
        print(code, name, "déjà fait, tâche", last["tache"], flush=True)
        return last
    if action == "reprendre":
        print(code, name, "reprise de la tâche", last["tache"], flush=True)
    elif action == "retelecharger":
        print(code, name, "fichier absent : sortie reprise de la tâche réussie", last["tache"], "(aucune nouvelle dépense)", flush=True)
    else:
        if PRICES[genre] > 0:
            guard(out, genre)
        task = call("/task", body)["data"]["task_id"]
        last = {"nom": name, "genre": genre, "tache": task, "etat": None, "credits": None, "corps": body}
        note["etapes"].append(last)
        save(out, code, note)   # l'identifiant d'abord
        print(code, name, "tâche", task, flush=True)
    data = wait(last["tache"])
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
            if output.get("rendered_image") and genre == "modele":
                fetch(output["rendered_image"], os.path.join(out, code, sheet["nom"] + "_apercu.webp"))
        except (urllib.error.URLError, OSError, TypeError, ValueError) as e:   # sortie expirée chez Tripo (7 jours), absente ou coupée
            if action != "retelecharger":
                raise
            raise SystemExit("%s %s : sortie de la tâche %s introuvable (%s) ; une nouvelle tâche (dépense) demande REFAIRE=1."
                             % (code, name, last["tache"], type(e).__name__))
    save(out, code, note)
    print(code, name, data["status"], "crédits de la tâche :", data.get("consumed_credit"), last.get("reponse", ""), flush=True)
    return last


def task_of(out, code, name):
    note = notes_of(out).get(code) or {"etapes": []}
    done = next((s for s in reversed(note["etapes"]) if s["nom"] == name and s["etat"] == "success"), None)
    if not done:
        raise SystemExit(code + " : l'étape « " + name + " » n'est pas faite.")
    return done["tache"]


def run(out, sheets, sheet, verb):
    name = sheet["nom"]
    rig = sheets["squelette"]
    if verb == "generer":
        prompt = " ".join((sheet["description"], sheets["pose"], sheets["style"]))
        if len(prompt) > 1024:
            raise SystemExit(sheet["code"] + " : description trop longue (" + str(len(prompt)) + " caractères)")
        return step(out, sheet, "modele", "modele", {"type": "text_to_model", "prompt": prompt, "negative_prompt": sheets["negatif"],
                                                     "texture": True, "pbr": True, "face_limit": sheet.get("faces", 12000)}, name + ".glb")
    if verb == "verifier":
        return step(out, sheet, "verification", "verification",
                    {"type": "animate_prerigcheck", "original_model_task_id": task_of(out, sheet["code"], "modele")}, None)
    if verb == "riguer":
        return step(out, sheet, "rig", "rig", {"type": "animate_rig", "original_model_task_id": task_of(out, sheet["code"], "modele"),
                                               "out_format": "glb", "rig_type": rig["rig_type"], "spec": rig["spec"]}, name + "_rig.glb")
    if verb == "essayer":
        last = None
        for take in sheet.get("essai", []):
            last = step(out, sheet, "animation", "animation_" + take["nom"],
                        {"type": "animate_retarget", "original_model_task_id": task_of(out, sheet["code"], "rig"), "out_format": "glb",
                         "animation": take["preset"], "bake_animation": True}, name + "_" + take["nom"] + ".glb")
        return last
    raise SystemExit("Verbe inconnu : " + verb)


if __name__ == "__main__":
    out, verb, wanted = sys.argv[1], sys.argv[2], sys.argv[3:]
    os.makedirs(out, exist_ok=True)
    if verb == "solde":
        print("solde :", balance(), "; crédits du kit comptés dans", out, ":", counted(out), "sur", PLAFOND)
        sys.exit(0)
    if verb == "releve":
        lines = []
        for code, note in notes_of(out).items():
            for s in note["etapes"]:
                line = {"code": code, "nom": note["nom"], "etape": s["nom"], "tache": s["tache"], "etat": s["etat"], "credits": s["credits"]}
                if s["genre"] == "rig":
                    line["squelette"] = {k: s["corps"].get(k) for k in ("rig_type", "spec") if s["corps"].get(k)}
                lines.append(line)
        total = sum(l["credits"] or 0 for l in lines)
        with open(os.path.join(HERE, "depenses.json"), "w", encoding="utf-8") as f:
            json.dump({"commentaire": "Dépenses Tripo du kit des villageois (V3.24), relevées par tâche (champ consumed_credit). Plafond : %d crédits "
                                      "(décision de Damien du 19 décembre 2026, 20 h 33), reprises comprises. Squelettes : version « v1.0-20240301 » "
                                      "relevée par Tripo sur les tâches (la v3.0 n'est pas joignable par l'API v2 ; le champ « model » envoyé pour "
                                      "V01 a été ignoré). Deux demandes refusées (HTTP 400, aucune tâche, rien de dépensé) ne figurent pas ici." % PLAFOND,
                       "plafond": PLAFOND, "taches": lines, "total": total}, f, ensure_ascii=False, indent=1)
            f.write("\n")
        print("depenses.json :", len(lines), "tâches,", total, "crédits sur", PLAFOND)
        sys.exit(0)
    if verb == "compte":
        total = 0
        for code, note in notes_of(out).items():
            for s in note["etapes"]:
                spent = call("/task/" + s["tache"])["data"].get("consumed_credit") or 0
                total += spent
                print(code, note["nom"], s["nom"], s["tache"], s["etat"], spent)
        print("total :", total, "crédits ; solde du compte :", balance())
        sys.exit(0)
    with open(os.path.join(HERE, "modeles.json"), encoding="utf-8") as f:
        sheets = json.load(f)
    chosen = [next((s for s in sheets["modeles"] if s["code"] == c), None) for c in wanted]
    if not chosen or None in chosen:
        raise SystemExit("Code inconnu ou absent : " + " ".join(wanted))
    for sheet in chosen:
        for v in (("generer", "verifier", "riguer") if verb == "chaine" else (verb,)):
            done = run(out, sheets, sheet, v)
            if done is not None and done["etat"] != "success":
                raise SystemExit(sheet["code"] + " : l'étape « " + v + " » a échoué (" + str(done["etat"]) + ") ; arrêt.")
            if v == "verifier" and not (done.get("reponse") or {}).get("riggable"):
                raise SystemExit(sheet["code"] + " : Tripo ne peut pas lui poser de squelette ; arrêt avant toute dépense de squelette.")
