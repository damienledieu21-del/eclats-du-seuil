# Atelier Éclats du Seuil — garde-fous communs des scripts Tripo (V3.24.9), tirés de villageois/tripo_villageois.py (revue Codex de la PR #406).
# Ce module ne parle jamais au réseau de lui-même et ne lit jamais la clé : chaque script lui passe ses propres « call » et « opener ».
#   - un téléchargement passe par un fichier temporaire du même dossier, vérifié (au moins MIN_BYTES octets, égal au Content-Length annoncé,
#     en-tête du .glb qui dit la taille du fichier), puis remplacé d'un coup (os.replace) : jamais un fichier à moitié écrit à sa place ;
#   - un fichier absent, vide ou tronqué compte comme absent (received) ;
#   - une tâche réussie dont le fichier manque est retéléchargée par son identifiant, sans nouvelle dépense ; une nouvelle tâche (payante) ne
#     part que sans tâche notée, après un échec, ou avec REFAIRE=1 (decide) ; une tâche notée sans résultat est reprise, jamais doublée ;
#   - une note (tache.json, depenses.json) est écrite dans un temporaire puis remplacée d'un coup (ecrire_json).
# Importé par les scripts de scripts/atelier/** : sous « python -I » le dossier du script n'est pas dans sys.path, chaque script y ajoute
# donc explicitement le dossier de ce module (voir son en-tête).
import http.client, json, os, time, urllib.error, urllib.request

MIN_BYTES = 1024

# Erreurs d'un téléchargement coupé ou refusé (IncompleteRead et RemoteDisconnected ne sont ni des OSError ni des URLError).
DOWNLOAD_ERRORS = (urllib.error.URLError, OSError, TypeError, ValueError, http.client.HTTPException)
DONE = ("success", "failed", "cancelled", "unknown", "banned", "expired")


def glb_problem(path):
    """Un .glb est entier si son en-tête binaire le dit (magie « glTF », puis version et longueur totale sur 4 octets, petit-boutiste) et que
    cette longueur est la taille du fichier ; rend le défaut, ou None s'il est entier."""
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
    """Télécharge « url » dans « path » sans jamais laisser un fichier tronqué à sa place : temporaire du même dossier ; refus si moins de
    MIN_BYTES octets, si le nombre d'octets reçus n'est pas le Content-Length annoncé, ou (pour un .glb) si son en-tête ne dit pas sa taille ;
    remplacement atomique une fois tout vérifié ; en cas d'échec le temporaire est supprimé et l'erreur remonte. « opener » : tests hors ligne."""
    if not isinstance(url, str) or not url:
        raise ValueError("adresse du fichier absente de la réponse de Tripo")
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


def ecrire_json(path, data):
    """Écrit « data » en JSON dans un temporaire du même dossier, puis le remplace d'un coup (une coupure ne laisse pas une note à moitié écrite)."""
    temp = path + ".partiel"
    try:
        with open(temp, "w", encoding="utf-8") as f:
            json.dump(data, f, ensure_ascii=False, indent=1)
            f.write("\n")
        os.replace(temp, path)
    except BaseException:
        if os.path.exists(temp):
            os.remove(temp)
        raise


def decide(last, has_file, refaire):
    """Ce que fait une étape d'après sa dernière note (fonction pure) : « reprendre » une tâche notée sans résultat (son identifiant, sans
    nouvelle dépense) ; « fait » si elle a réussi et que son fichier est là ; « retelecharger » si elle a réussi mais que son fichier manque
    (sa sortie est reprise par son identifiant, sans nouvelle dépense) ; « nouvelle » (tâche payante) seulement sans tâche notée, après un
    échec, ou avec REFAIRE=1."""
    if last is not None and last["etat"] is None:
        return "reprendre"
    if last is not None and last["etat"] == "success" and not refaire:
        return "fait" if has_file else "retelecharger"
    return "nouvelle"


def etat_note(entry):
    """L'état d'une note de tâche pour « decide » : None tant que la tâche n'a pas de résultat (état absent, « queued », « running » ou « lancee »)."""
    if entry is None:
        return None
    etat = entry.get("etat")
    return {"etat": None if etat in (None, "queued", "running", "lancee") else etat}


def model_url(output, data=None):
    """L'adresse du modèle dans la sortie d'une tâche : pbr_model, model ou base_model (objet {url} ou texte), sinon l'ancien « result »."""
    for k in ("pbr_model", "model", "base_model"):
        url = (output or {}).get(k)
        if isinstance(url, dict):
            url = url.get("url")
        if url:
            return url
    return (((data or {}).get("result") or {}).get("pbr_model") or {}).get("url")


def attendre(call, task, pause=8):
    """Attend la fin d'une tâche ; « call » : (chemin) -> réponse de Tripo avec son champ « data »."""
    while True:
        data = call("/task/" + task)["data"]
        if data["status"] in DONE:
            return data
        time.sleep(pause)


def etape_modele(call, last, glb, apercu, creer, enregistrer, refaire=False, attendre_fn=None, journal=print, nom=""):
    """
    Une génération de modèle (text_to_model) sûre, pour les scripts d'une tâche par fiche. « last » : la dernière note de la fiche (dict avec
    « tache », « etat », « credits ») ou None ; « glb » : le fichier attendu ; « apercu » : chemin de l'aperçu .webp (ou None) ; « creer() » :
    contrôle la dépense, crée la tâche et NOTE son identifiant avant de rendre la note ; « enregistrer(note) » : écrit la note. Rend
    (note, réussi). Une tâche réussie dont le fichier manque est retéléchargée sans nouvelle dépense ; l'aperçu, accessoire, ne fait jamais
    perdre le modèle (échec signalé seulement).
    """
    action = decide(etat_note(last), received(glb), refaire)
    if action == "fait":
        journal(nom, "déjà fait, tâche", last["tache"], flush=True)
        return last, True
    if action == "reprendre":
        journal(nom, "reprise de la tâche", last["tache"], flush=True)
    elif action == "retelecharger":
        journal(nom, "fichier absent : sortie reprise de la tâche réussie", last["tache"], "(aucune nouvelle dépense)", flush=True)
    else:
        last = creer()
        journal(nom, "tâche", last["tache"], flush=True)
    data = (attendre_fn or attendre)(call, last["tache"])
    if action == "retelecharger" and data["status"] != "success":
        # La note « success » reste telle quelle (rien n'est enregistré ni modifié) : sinon la commande suivante créerait une tâche payante.
        raise SystemExit("%s : sortie de la tâche %s indisponible (statut %s) ; une nouvelle tâche (dépense) demande REFAIRE=1." % (nom, last["tache"], data["status"]))
    last["etat"], last["credits"] = data["status"], data.get("consumed_credit")
    if data["status"] == "success":
        output = data.get("output") or {}
        try:
            fetch(model_url(output, data), glb)
        except DOWNLOAD_ERRORS as e:   # sortie expirée chez Tripo (7 jours), absente ou coupée
            if action != "retelecharger":
                raise   # la note sur disque n'a pas encore de résultat : la prochaine commande reprend cette tâche, sans nouvelle dépense
            raise SystemExit("%s : sortie de la tâche %s introuvable (%s) ; une nouvelle tâche (dépense) demande REFAIRE=1." % (nom, last["tache"], type(e).__name__))
        if apercu and output.get("rendered_image"):
            try:
                fetch(output["rendered_image"], apercu)
            except DOWNLOAD_ERRORS as e:
                journal(nom, "aperçu non reçu (%s) ; le modèle est là." % type(e).__name__, flush=True)
    enregistrer(last)
    journal(nom, data["status"], "crédits de la tâche :", data.get("consumed_credit"), flush=True)
    return last, data["status"] == "success"
