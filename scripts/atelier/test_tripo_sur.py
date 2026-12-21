# Atelier Éclats du Seuil — tests hors ligne des garde-fous Tripo communs (V3.24.9) : tripo_sur.py et les huit scripts qui l'emploient
# (donjons/tripo_creatures.py, coteaux/tripo_coteaux.py, fort/tripo_fort.py, vallee/tripo_vallee.py, cascade/tripo_cascade.py,
# kit_abbaye_tripo.py, lac/tripo_lac.py, heros/tripo_heros.py ; villageois/ a ses propres tests), et cadre/tripo_cadre.py (V3.24.10 : plafond).
#   TRIPO_KEY_FILE=/nonexistent python3 -I test_tripo_sur.py
# AUCUN réseau, AUCUNE clé, AUCUNE dépense : urllib.request.urlopen est remplacé par une doublure qui échoue, les appels à Tripo (« call ») par
# des doublures, et toute création de tâche (POST /task) non attendue fait échouer le test. La clé n'est jamais lue (fichier inexistant).
import http.client, importlib.util, io, json, os, struct, sys, tempfile, threading, unittest, urllib.error, urllib.request

os.environ["TRIPO_KEY_FILE"] = "/nonexistent"
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import tripo_sur as ts  # noqa: E402

TASK = "0a9a93fb-2530-4fe5-9e1e-519a510b0517"


def glb(size, declared=None):
    return b"glTF" + struct.pack("<II", 2, size if declared is None else declared) + b"\0" * (size - 12)


def load(rel):
    spec = importlib.util.spec_from_file_location("t_" + os.path.basename(rel)[:-3], os.path.join(HERE, rel))
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


class Offline(unittest.TestCase):
    """Base : aucun accès réseau, REFAIRE absent, dossier temporaire ; « self.posts » compte les créations de tâche demandées."""

    def setUp(self):
        self.saved_urlopen = urllib.request.urlopen
        self.saved_fetch, self.saved_attendre = ts.fetch, ts.attendre
        self.refaire = os.environ.pop("REFAIRE", None)
        self.out = tempfile.mkdtemp()
        self.posts, self.reads, self.fetched = [], [], []
        self.status = "success"

        def no_network(*a, **k):
            raise AssertionError("accès réseau réel")
        urllib.request.urlopen = no_network

        def fake_fetch(url, path, opener=None):
            self.fetched.append(path)
            with open(path, "wb") as f:
                f.write(glb(4096) if path.endswith(".glb") else b"RIFF" + b"w" * 4096)
        ts.fetch = fake_fetch
        ts.attendre = lambda call, task, pause=8: self.finished(task)

    def tearDown(self):
        urllib.request.urlopen = self.saved_urlopen
        ts.fetch, ts.attendre = self.saved_fetch, self.saved_attendre
        if self.refaire is not None:
            os.environ["REFAIRE"] = self.refaire

    def finished(self, task):
        self.reads.append(task)
        return {"status": self.status, "consumed_credit": 20, "output": {"pbr_model": "https://exemple.invalid/m.glb",
                                                                         "rendered_image": "https://exemple.invalid/a.webp"}}

    def fake_call(self, module=None, enveloped=True):
        def call(path, body=None):
            if body is not None:
                self.posts.append(path)
                data = {"task_id": "nouvelle-tache"}
            elif path == "/user/balance":
                data = {"balance": 1000}
            else:
                data = {"status": "success"}
            return {"data": data} if enveloped else data
        return call


class Commun(Offline):
    def test_decide(self):
        ok, pending, failed = {"etat": "success"}, {"etat": None}, {"etat": "failed"}
        self.assertEqual("nouvelle", ts.decide(None, False, False))
        self.assertEqual("fait", ts.decide(ok, True, False))
        self.assertEqual("retelecharger", ts.decide(ok, False, False))
        self.assertEqual("nouvelle", ts.decide(ok, True, True))
        self.assertEqual("reprendre", ts.decide(pending, False, True))
        self.assertEqual("nouvelle", ts.decide(failed, False, False))

    def test_etat_note(self):
        for etat in (None, "queued", "running", "lancee"):
            self.assertIsNone(ts.etat_note({"etat": etat})["etat"])
        self.assertEqual("failed", ts.etat_note({"etat": "failed"})["etat"])
        self.assertIsNone(ts.etat_note(None))

    def test_received(self):
        path = os.path.join(self.out, "m.glb")
        for content, ok in ((glb(4096), True), (b"", False), (glb(4096)[:3000], False), (glb(4096, declared=5000), False), (b"x" * 4096, False)):
            with open(path, "wb") as f:
                f.write(content)
            self.assertEqual(ok, ts.received(path), len(content))
        self.assertFalse(ts.received(os.path.join(self.out, "absent.glb")))

    def test_ecrire_json_atomique(self):
        path = os.path.join(self.out, "tache.json")
        ts.ecrire_json(path, {"a": 1})
        with self.assertRaises(TypeError):
            ts.ecrire_json(path, {"a": object()})   # sérialisation impossible : l'ancienne note reste, aucun temporaire
        with open(path, encoding="utf-8") as f:
            self.assertEqual({"a": 1}, json.load(f))
        self.assertEqual(["tache.json"], os.listdir(self.out))

    def test_model_url(self):
        self.assertEqual("u", ts.model_url({"pbr_model": {"url": "u"}}))
        self.assertEqual("m", ts.model_url({"model": "m"}))
        self.assertEqual("r", ts.model_url({}, {"result": {"pbr_model": {"url": "r"}}}))
        self.assertIsNone(ts.model_url({}))


class RealFetch(unittest.TestCase):
    class Answer(io.BytesIO):
        def __init__(self, data, cut_after=None, length=None):
            super().__init__(data)
            self.cut_after, self.sent = cut_after, 0
            self.headers = {} if length is None else {"Content-Length": str(length)}

        def read(self, size=-1):
            block = super().read(size)
            self.sent += len(block)
            if self.cut_after is not None and self.sent > self.cut_after:
                raise ConnectionResetError("coupure simulée")
            return block

    def setUp(self):
        self.folder = tempfile.mkdtemp()
        self.path = os.path.join(self.folder, "m.glb")

    def test_refus_ne_laissent_rien(self):
        data = glb(3 << 20)
        cases = (self.Answer(data, cut_after=1 << 20), self.Answer(b""), self.Answer(data[:2 << 20], length=len(data)),
                 self.Answer(data[:2 << 20]), self.Answer(b"<html>" + b"x" * 4096))
        for answer in cases:
            with self.assertRaises((ConnectionResetError, ValueError)):
                ts.fetch("https://exemple.invalid/m.glb", self.path, lambda request, timeout=None, a=answer: a)
            self.assertEqual([], os.listdir(self.folder))   # ni le fichier ni le temporaire

    def test_adresse_absente(self):
        with self.assertRaises(ValueError):
            ts.fetch(None, self.path, lambda request, timeout=None: self.Answer(b""))

    def test_reception_complete_et_ancien_fichier_garde(self):
        with open(self.path, "wb") as f:
            f.write(glb(4096))
        with self.assertRaises(ConnectionResetError):
            ts.fetch("https://exemple.invalid/m.glb", self.path, lambda request, timeout=None: self.Answer(glb(3 << 20), cut_after=10))
        with open(self.path, "rb") as f:
            self.assertEqual(glb(4096), f.read())
        data = glb(2 << 20)
        ts.fetch("https://exemple.invalid/m.glb", self.path, lambda request, timeout=None: self.Answer(data, length=len(data)))
        with open(self.path, "rb") as f:
            self.assertEqual(data, f.read())
        self.assertEqual(["m.glb"], os.listdir(self.folder))


class EtapeModele(Offline):
    def run_step(self, last, glb_path=None, apercu=None, refaire=False):
        glb_path = glb_path or os.path.join(self.out, "m.glb")
        saved, created = [], []

        def creer():
            created.append(1)
            return {"tache": "nouvelle-tache", "etat": None, "credits": None}
        result = ts.etape_modele(None, last, glb_path, apercu, creer, lambda note: saved.append(dict(note)), refaire, nom="X")
        return result, saved, created

    def test_reussie_fichier_absent_retelecharge_sans_creer(self):
        (note, ok), saved, created = self.run_step({"tache": TASK, "etat": "success", "credits": 20})
        self.assertTrue(ok)
        self.assertEqual([], created)
        self.assertEqual([TASK], self.reads)
        self.assertEqual([os.path.join(self.out, "m.glb")], self.fetched)

    def test_fichier_vide_ou_tronque_compte_comme_absent(self):
        path = os.path.join(self.out, "m.glb")
        for content in (b"", glb(4096)[:3000], b"x" * 4096):
            with open(path, "wb") as f:
                f.write(content)
            self.fetched.clear()
            _, _, created = self.run_step({"tache": TASK, "etat": "success", "credits": 20})
            self.assertEqual([], created)
            self.assertEqual([path], self.fetched)

    def test_fichier_present_rien_a_faire(self):
        with open(os.path.join(self.out, "m.glb"), "wb") as f:
            f.write(glb(4096))
        (_, ok), saved, created = self.run_step({"tache": TASK, "etat": "success", "credits": 20})
        self.assertTrue(ok)
        self.assertEqual(([], [], []), (created, self.reads, self.fetched))

    def test_tache_sans_resultat_reprise(self):
        for etat in (None, "queued", "running", "lancee"):
            self.reads.clear()
            _, _, created = self.run_step({"tache": TASK, "etat": etat, "credits": None}, refaire=True)
            self.assertEqual(([], [TASK]), (created, self.reads))

    def test_nouvelle_seulement_sans_note_apres_echec_ou_refaire(self):
        for last, refaire in ((None, False), ({"tache": TASK, "etat": "failed", "credits": 0}, False),
                              ({"tache": TASK, "etat": "success", "credits": 20}, True)):
            _, _, created = self.run_step(last, refaire=refaire)
            self.assertEqual([1], created)

    def test_coupure_du_telechargement_garde_la_tache_reprenable(self):
        def broken(url, path, opener=None):
            raise ConnectionResetError("coupure")
        ts.fetch = broken
        saved = []
        with self.assertRaises(ConnectionResetError):
            ts.etape_modele(None, None, os.path.join(self.out, "m.glb"), None, lambda: {"tache": TASK, "etat": None, "credits": None},
                            saved.append, False, nom="X")
        self.assertEqual([], saved)   # la note sur disque garde « sans résultat » : la prochaine commande reprend, sans dépense

    def test_sortie_expiree_demande_refaire(self):
        def gone(url, path, opener=None):
            raise urllib.error.URLError("expirée")
        ts.fetch = gone
        with self.assertRaises(SystemExit) as e:
            self.run_step({"tache": TASK, "etat": "success", "credits": 20})
        self.assertIn("REFAIRE=1", str(e.exception))

    def test_apercu_accessoire(self):
        def selective(url, path, opener=None):
            if path.endswith(".webp"):
                raise ValueError("trop court")
            self.fetched.append(path)
            with open(path, "wb") as f:
                f.write(glb(4096))
        ts.fetch = selective
        (_, ok), saved, _ = self.run_step(None, apercu=os.path.join(self.out, "a.webp"))
        self.assertTrue(ok)
        self.assertEqual(1, len(saved))   # le modèle est reçu et noté malgré l'aperçu manquant

    def test_sortie_indisponible_ne_perd_pas_la_note_success(self):
        # Tripo répond expired/failed/unknown pour une tâche notée « success » : rien n'est enregistré, aucune tâche n'est créée.
        for status in ("expired", "failed", "unknown"):
            self.status = status
            note = {"tache": TASK, "etat": "success", "credits": 20}
            saved, created = [], []
            with self.assertRaises(SystemExit) as e:
                ts.etape_modele(None, note, os.path.join(self.out, "m.glb"), None, lambda: created.append(1) or {}, saved.append, False, nom="X")
            self.assertIn("REFAIRE=1", str(e.exception))
            self.assertIn(status, str(e.exception))
            self.assertEqual(([], {"tache": TASK, "etat": "success", "credits": 20}), (saved, note))
            self.assertEqual([], created)

    def test_coupures_http_client_traitees_comme_les_autres(self):
        for error in (http.client.IncompleteRead(b"x"), http.client.RemoteDisconnected("fermé")):
            def broken(url, path, opener=None, error=error):
                raise error
            ts.fetch = broken
            with self.assertRaises(SystemExit):   # retéléchargement : message clair, pas une trace
                self.run_step({"tache": TASK, "etat": "success", "credits": 20})
            saved = []
            with self.assertRaises(type(error)):   # nouvelle tâche : l'erreur remonte, la note reste sans résultat
                ts.etape_modele(None, None, os.path.join(self.out, "m.glb"), None, lambda: {"tache": TASK, "etat": None, "credits": None}, saved.append, False, nom="X")
            self.assertEqual([], saved)
        # L'aperçu accessoire : une coupure HTTP ne fait pas perdre le modèle.
        def selective(url, path, opener=None):
            if path.endswith(".webp"):
                raise http.client.IncompleteRead(b"")
            with open(path, "wb") as f:
                f.write(glb(4096))
        ts.fetch = selective
        (_, ok), saved, _ = self.run_step(None, apercu=os.path.join(self.out, "a.webp"))
        self.assertTrue(ok)

    def test_echec_de_tripo_noté_sans_fichier(self):
        self.status = "failed"
        (note, ok), saved, _ = self.run_step(None)
        self.assertFalse(ok)
        self.assertEqual("failed", saved[0]["etat"])
        self.assertEqual([], self.fetched)


class ScriptsTacheJson(Offline):
    """coteaux, fort, vallee, cascade et abbaye : une note « tache.json » par fiche."""

    SCRIPTS = (("coteaux/tripo_coteaux.py", lambda m, o, s: m.generate(o, s, "style", "neg")),
               ("fort/tripo_fort.py", lambda m, o, s: m.generate(o, s, "style")),
               ("vallee/tripo_vallee.py", lambda m, o, s: m.generate(o, s, "style")),
               ("cascade/tripo_cascade.py", lambda m, o, s: m.generate(o, s, "style")),
               ("kit_abbaye_tripo.py", lambda m, o, s: m.generate(o, s, "style")))

    def sheet(self, rel):
        return {"code": "A01", "nom": "arche", "description": "une arche", "prompt": "une arche"}

    def write_note(self, etat, with_glb=None):
        folder = os.path.join(self.out, "A01")
        os.makedirs(folder, exist_ok=True)
        with open(os.path.join(folder, "tache.json"), "w", encoding="utf-8") as f:
            json.dump({"anciennes": [], "code": "A01", "nom": "arche", "tache": TASK, "etat": etat, "credits": 20, "corps": {}}, f)
        if with_glb is not None:
            with open(os.path.join(folder, "arche.glb"), "wb") as f:
                f.write(with_glb)

    def note(self):
        with open(os.path.join(self.out, "A01", "tache.json"), encoding="utf-8") as f:
            return json.load(f)

    def each(self):
        for rel, run in self.SCRIPTS:
            with self.subTest(script=rel):
                self.posts.clear(), self.reads.clear(), self.fetched.clear()
                self.out = tempfile.mkdtemp()
                module = load(rel)
                module.call = self.fake_call(enveloped=True)
                module.time.sleep = lambda s: None
                yield module, lambda m=module, r=run, s=self.sheet(rel): r(m, self.out, s)

    def test_reussie_sans_fichier_ne_depense_rien(self):
        for module, go in self.each():
            self.write_note("success")
            self.assertTrue(go())
            self.assertEqual([], self.posts)
            self.assertEqual([TASK], self.reads)
            self.assertTrue(ts.received(os.path.join(self.out, "A01", "arche.glb")))
            self.assertEqual(TASK, self.note()["tache"])

    def test_fichier_vide_ou_tronque_ne_depense_rien(self):
        for module, go in self.each():
            self.write_note("success", with_glb=glb(4096)[:3000])
            self.assertTrue(go())
            self.assertEqual([], self.posts)
            self.assertEqual(4096, os.path.getsize(os.path.join(self.out, "A01", "arche.glb")))

    def test_fichier_entier_rien_a_faire(self):
        for module, go in self.each():
            self.write_note("success", with_glb=glb(4096))
            self.assertTrue(go())
            self.assertEqual(([], []), (self.posts, self.reads))

    def test_tache_interrompue_reprise_par_son_identifiant(self):
        for module, go in self.each():
            self.write_note(None)
            self.assertTrue(go())
            self.assertEqual(([], [TASK]), (self.posts, self.reads))
            self.assertEqual("success", self.note()["etat"])

    def test_nouvelle_tache_note_son_identifiant_avant_l_attente(self):
        for module, go in self.each():
            def interrupted(call, task, pause=8):
                raise KeyboardInterrupt
            ts.attendre = interrupted
            with self.assertRaises(KeyboardInterrupt):
                go()
            self.assertEqual(["/task"], self.posts)
            self.assertEqual(("nouvelle-tache", None), (self.note()["tache"], self.note()["etat"]))
            ts.attendre = lambda call, task, pause=8: self.finished(task)
            self.assertTrue(go())   # reprise : aucune seconde tâche
            self.assertEqual(["/task"], self.posts)

    def test_refaire_garde_l_ancienne_tache(self):
        for module, go in self.each():
            self.write_note("success", with_glb=glb(4096))
            os.environ["REFAIRE"] = "1"
            try:
                self.assertTrue(go())
            finally:
                del os.environ["REFAIRE"]
            self.assertEqual(["/task"], self.posts)
            self.assertEqual([TASK], self.note()["anciennes"])

    def test_aucune_note_ne_reste_a_moitie_ecrite(self):
        for module, go in self.each():
            self.write_note("success")
            go()
            self.assertEqual([], [n for n in os.listdir(os.path.join(self.out, "A01")) if n.endswith(".partiel")])


class Cascade(Offline):
    def test_essais_bornes(self):
        module = load("cascade/tripo_cascade.py")
        module.call = self.fake_call(enveloped=True)
        folder = os.path.join(self.out, "G01")
        os.makedirs(folder)
        with open(os.path.join(folder, "tache.json"), "w", encoding="utf-8") as f:
            json.dump({"anciennes": ["a"], "code": "G01", "nom": "glace", "tache": TASK, "etat": "failed", "credits": 0}, f)
        with self.assertRaises(SystemExit):
            module.generate(self.out, {"code": "G01", "nom": "glace", "description": "x"}, "style")
        self.assertEqual([], self.posts)


class Cadre(Offline):
    """V3.24.10 : le Cadre des Vallons, plafond strict de 45 crédits, reprises comprises (décision de Damien du 21 décembre 2026), compté dans un
    journal commun à tous les dossiers de bruts (revue Codex de la PR #417). Le vrai depenses.json n'est que lu : chaque test a son journal."""

    SHEET = {"code": "K01", "nom": "cadre", "description": "un cadre"}
    REAL = os.path.join(HERE, "cadre", "depenses.json")

    def setUp(self):
        super().setUp()
        with open(self.REAL, "rb") as f:
            self.real_before = f.read()
        self.module = load("cadre/tripo_cadre.py")
        self.module.HERE = tempfile.mkdtemp()   # journal et verrou des tests, hors du dépôt
        self.module.ATTENTE_VERROU = 0.1
        self.numbers = 0
        self.fail = None   # erreur levée par l'appel payant
        self.on_post = lambda: None

        def call(path, body=None):
            if body is None:
                return {"data": dict(self.finished(path.rsplit("/", 1)[-1]))}
            self.posts.append(path)
            self.on_post()
            if self.fail:
                raise self.fail
            self.numbers += 1
            return {"data": {"task_id": "nouvelle-%d" % self.numbers}}
        self.module.call = call
        self.book()
        self.folder = os.path.join(self.out, "K01")
        os.makedirs(self.folder)

    def tearDown(self):
        super().tearDown()
        with open(self.REAL, "rb") as f:
            self.assertEqual(self.real_before, f.read(), "le vrai depenses.json a changé")
        self.assertFalse(os.path.exists(self.REAL + ".verrou"))

    def journal_file(self):
        return os.path.join(self.module.HERE, "depenses.json")

    def book(self, *tasks):
        with open(self.journal_file(), "w", encoding="utf-8") as f:
            json.dump({"plafond": 45, "taches": [{"code": "K01", "nom": "cadre", "tache": i, "etat": etat, "credits": credits} for i, etat, credits in tasks]}, f)

    def journal(self):
        with open(self.journal_file(), encoding="utf-8") as f:
            return [(t["tache"], t["etat"], t["credits"]) for t in json.load(f)["taches"]]

    def write_note(self, etat, credits, anciennes=(), **more):
        with open(os.path.join(self.folder, "tache.json"), "w", encoding="utf-8") as f:
            json.dump(dict({"anciennes": list(anciennes), "code": "K01", "nom": "cadre", "tache": TASK, "etat": etat, "credits": credits}, **more), f)

    def note(self):
        with open(os.path.join(self.folder, "tache.json"), encoding="utf-8") as f:
            return json.load(f)

    def lancer(self, out=None):
        return self.module.generate(out or self.out, self.SHEET, "style")

    def relancer(self, out=None):
        os.environ["REFAIRE"] = "1"
        try:
            return self.lancer(out)
        finally:
            del os.environ["REFAIRE"]

    def refused(self, words, run):
        posts = len(self.posts)
        with self.assertRaises(SystemExit) as e:
            run()
        self.assertIn(words, str(e.exception))
        self.assertEqual(posts, len(self.posts), "aucun appel payant")

    def test_sans_note_une_tache_puis_plus_rien(self):
        self.assertTrue(self.lancer())
        self.assertTrue(self.lancer())
        self.assertEqual(["/task"], self.posts)
        self.assertEqual([("nouvelle-1", "success", 20)], self.journal())   # état et crédits réels au journal
        self.assertEqual(["depenses.json"], os.listdir(self.module.HERE))   # ni verrou ni temporaire

    def test_sans_fichier_ou_interrompue_ne_depense_rien(self):
        for etat in ("success", None):
            self.write_note(etat, 20)
            self.assertTrue(self.lancer())
            os.remove(os.path.join(self.folder, "cadre.glb"))
        self.assertEqual([], self.posts)

    def test_une_seule_reprise_sous_le_plafond(self):
        self.write_note("success", 20)
        self.assertTrue(self.relancer())   # 20 + 20 = 40
        self.assertEqual([TASK], [t["tache"] for t in self.note()["anciennes"]])
        self.refused("plafond", self.relancer)   # 40 + 20 = 60
        self.assertEqual(["/task"], self.posts)

    def test_deux_reprises_depuis_deux_dossiers(self):
        """Le scénario de la revue Codex : REFAIRE=1 dans deux dossiers de bruts neufs faisait 60 crédits."""
        self.book((TASK, "success", 20))
        first, second = tempfile.mkdtemp(), tempfile.mkdtemp()
        self.assertTrue(self.relancer(first))   # 20 + 20 = 40
        self.refused("40 déjà engagés", lambda: self.relancer(second))
        self.assertEqual(["/task"], self.posts)
        self.assertEqual([(TASK, "success", 20), ("nouvelle-1", "success", 20)], self.journal())

    def test_lancements_simultanes_une_seule_commande(self):
        self.book((TASK, "success", 20))
        self.module.ATTENTE_VERROU = 5
        start, os.environ["REFAIRE"] = threading.Barrier(6), "1"

        def run():
            start.wait()
            try:
                self.lancer(tempfile.mkdtemp())
            except SystemExit:
                pass   # réservation d'un autre, ou plafond
        threads = [threading.Thread(target=run) for _ in range(6)]
        try:
            [t.start() for t in threads]
            [t.join() for t in threads]
        finally:
            del os.environ["REFAIRE"]
        self.assertEqual(["/task"], self.posts)
        self.assertEqual([(TASK, "success", 20), ("nouvelle-1", "success", 20)], self.journal())

    def test_plafond_exact_et_depense_inconnue(self):
        for credits, anciennes in ((30, ()), (None, ({"tache": "a", "etat": "failed", "credits": None},)), (0, ({"tache": "a", "etat": "success", "credits": 26},))):
            self.book()
            self.write_note("failed", credits, anciennes)
            self.refused("plafond", self.relancer)
        self.assertEqual([], self.posts)

    def test_dossier_neuf_le_depenses_versionne_empeche_une_seconde_depense(self):
        with open(self.journal_file(), "wb") as f:
            f.write(self.real_before)   # copie du vrai fichier du dépôt : K01 y est déjà payé et réussi
        self.refused("REFAIRE=1", self.lancer)
        self.assertEqual([], os.listdir(self.folder))   # rien n'est noté

    def test_tache_des_deux_fichiers_comptee_une_fois(self):
        self.book((TASK, "success", 20))
        self.write_note("success", 20)
        self.assertTrue(self.relancer())   # 20 et non 40 déjà engagés
        self.assertEqual(["/task"], self.posts)

    def test_depense_connue_d_un_seul_cote_et_reussite_gardee(self):
        note, book = {"tache": TASK, "etat": None, "credits": None}, [{"tache": TASK, "etat": "success", "credits": 26}]
        self.assertEqual({TASK: {"credits": 26, "etat": "success"}}, self.module.known(note, book))
        self.assertEqual([{"tache": TASK, "etat": "success", "credits": 26}], book)   # known ne modifie rien
        self.assertEqual(self.module.COUT, self.module.spent(self.module.known(note, [])))   # inconnue des deux côtés : COUT

    def test_echec_au_depenses_versionne_n_interdit_pas_mais_compte(self):
        self.book((TASK, "failed", 26))
        self.refused("plafond", self.lancer)
        self.book((TASK, "failed", 0))
        self.assertTrue(self.lancer())
        self.assertEqual(["/task"], self.posts)

    def test_reservation_inscrite_avant_l_appel_payant(self):
        seen = []

        def during():
            seen.append(self.journal())
            self.assertFalse(os.path.exists(self.journal_file() + ".verrou"))   # le verrou n'est pas gardé pendant l'appel
            self.refused("sans identifiant", lambda: self.relancer(tempfile.mkdtemp()))   # un second lancement pendant le premier
        self.on_post = during
        self.assertTrue(self.lancer())
        self.assertEqual([[(None, None, None)]], seen)
        self.assertEqual([("nouvelle-1", "success", 20)], self.journal())

    def test_reservation_sans_identifiant_bloque_et_compte(self):
        # Arrêt, coupure ou réponse douteuse : la tâche existe peut-être.
        for error in (KeyboardInterrupt(), TimeoutError(), urllib.error.URLError("coupée"), http.client.RemoteDisconnected("x"),
                      urllib.error.HTTPError("u", 502, "x", None, None), KeyError("task_id")):
            self.book()
            self.fail = error
            with self.assertRaises((KeyboardInterrupt, SystemExit)):
                self.lancer()
            self.assertEqual([(None, None, None)], self.journal(), repr(error))
            self.fail = None
            self.assertEqual(self.module.COUT, self.module.spent(self.module.known(None, self.module.lire_journal()["taches"])))
            self.refused("sans identifiant", self.lancer)
            self.refused("sans identifiant", lambda: self.relancer(tempfile.mkdtemp()))

    def test_refus_franc_libere_la_reservation(self):
        for error in [urllib.error.HTTPError("u", code, "x", None, None) for code in self.module.REFUS] + [self.module.NonEnvoye("clé")]:
            self.fail = error
            with self.assertRaises(SystemExit):
                self.lancer()
            self.assertEqual([], self.journal())
        self.fail = None
        self.assertTrue(self.lancer())

    def test_cle_illisible_n_envoie_rien(self):
        with self.assertRaises(self.module.NonEnvoye):
            self.module.key()   # TRIPO_KEY_FILE=/nonexistent

    def test_journal_non_inscriptible_rien_n_est_commande(self):
        saved = ts.ecrire_json

        def denied(path, data):
            if path == self.journal_file():
                raise PermissionError("lecture seule")
            saved(path, data)
        ts.ecrire_json = denied
        try:
            self.refused("non inscriptible", self.lancer)
        finally:
            ts.ecrire_json = saved
        real_open = os.open

        def no_lock(path, *a, **k):
            raise PermissionError("lecture seule")
        os.open = no_lock
        try:
            self.refused("non inscriptible", self.lancer)
        finally:
            os.open = real_open
        self.assertEqual([], self.posts)
        self.assertEqual(["depenses.json"], os.listdir(self.module.HERE))

    def test_journal_absent_ou_illisible_rien_n_est_commande(self):
        for content in ("{", "[]", '{"taches": [1]}', '{"plafond": 45}'):
            with open(self.journal_file(), "w", encoding="utf-8") as f:
                f.write(content)
            self.refused("illisible", self.lancer)
        os.remove(self.journal_file())
        self.refused("absent", self.lancer)

    def test_verrou_occupe_rien_n_est_commande(self):
        lock = self.journal_file() + ".verrou"
        with open(lock, "w"):
            pass
        self.refused("verrouillé", self.lancer)
        self.assertTrue(os.path.exists(lock))   # le verrou d'un autre n'est jamais retiré
        os.remove(lock)
        self.assertTrue(self.lancer())

    def test_tache_en_cours_reprise_depuis_un_autre_dossier(self):
        def interrupted(call, task, pause=8):
            raise KeyboardInterrupt
        saved, ts.attendre = ts.attendre, interrupted
        with self.assertRaises(KeyboardInterrupt):
            self.lancer()
        self.assertEqual([("nouvelle-1", None, None)], self.journal())
        ts.attendre = saved
        other = tempfile.mkdtemp()
        self.assertTrue(self.relancer(other))   # même avec REFAIRE=1 : reprise, jamais doublée
        self.assertEqual((["/task"], ["nouvelle-1"]), (self.posts, self.reads))
        self.assertTrue(ts.received(os.path.join(other, "K01", "cadre.glb")))
        self.assertEqual([("nouvelle-1", "success", 20)], self.journal())

    def test_identifiant_note_localement_complete_la_reservation(self):
        # Le journal n'a pas pu être complété après la réponse : la note locale porte l'identifiant et le jeton.
        with open(self.journal_file(), "w", encoding="utf-8") as f:
            json.dump({"taches": [{"code": "K01", "nom": "cadre", "tache": None, "etat": None, "credits": None, "reservation": "j"}]}, f)
        self.write_note(None, None, reservation="j")
        self.assertTrue(self.lancer())
        self.assertEqual([], self.posts)
        self.assertEqual([(TASK, "success", 20)], self.journal())   # une seule ligne

    def test_journal_perdu_apres_le_paiement_garde_la_tache(self):
        self.on_post = lambda: os.rename(self.journal_file(), self.journal_file() + ".ailleurs")
        self.assertTrue(self.lancer())   # modèle reçu, avertissement
        os.rename(self.journal_file() + ".ailleurs", self.journal_file())
        self.assertEqual([(None, None, None)], self.journal())   # la réservation compte toujours
        self.assertTrue(self.lancer())   # la note locale est reportée, sans dépense
        self.assertEqual((["/task"], [("nouvelle-1", "success", 20)]), (self.posts, self.journal()))

    def test_compte_met_le_journal_a_jour(self):
        self.book((TASK, None, None))
        self.write_note("success", None, anciennes=({"tache": "a", "etat": "failed", "credits": None},))
        self.assertEqual(40, self.module.compte(self.out))
        self.assertEqual([(TASK, "success", 20), ("a", "success", 20)], self.journal())
        self.assertEqual([], self.posts)


class JournalLacHeros(Offline):
    def run_main(self, rel, argv):
        module = load(rel)
        module.call = self.fake_call(enveloped=False)
        module.time.sleep = lambda s: None
        saved = sys.argv
        sys.argv = ["x"] + argv
        try:
            module.main()
        finally:
            sys.argv = saved
        return module

    def test_lac(self):
        sheets = load("lac/tripo_lac.py")
        name = json.load(open(os.path.join(HERE, "lac", "modeles.json"), encoding="utf-8"))["modeles"][0]["nom"]
        log = os.path.join(self.out, "depenses.json")
        # journal d'avant V3.24.9 (sans « etat »), fichier absent : tâche reprise par son identifiant, rien de recommandé
        with open(log, "w", encoding="utf-8") as f:
            json.dump([{"nom": name, "tache": TASK, "solde_avant": 100, "solde_apres": 80}], f)
        self.run_main("lac/tripo_lac.py", [self.out, name])
        self.assertEqual(([], [TASK]), (self.posts, self.reads))
        self.assertTrue(ts.received(os.path.join(self.out, name, name + ".glb")))
        # relancé : fichier entier, rien du tout
        self.reads.clear()
        self.run_main("lac/tripo_lac.py", [self.out, name])
        self.assertEqual(([], []), (self.posts, self.reads))
        # nom jamais commandé : une seule tâche, notée tout de suite
        other = os.path.join(self.out, "autre")
        os.makedirs(other)
        self.run_main("lac/tripo_lac.py", [other, name])
        self.assertEqual(["/task"], self.posts)
        with open(os.path.join(other, "depenses.json"), encoding="utf-8") as f:
            entry = json.load(f)[0]
        self.assertEqual(("nouvelle-tache", "success"), (entry["tache"], entry["etat"]))

    def test_heros(self):
        name = json.load(open(os.path.join(HERE, "heros", "modeles.json"), encoding="utf-8"))["modeles"][0]["nom"]
        log = os.path.join(self.out, "depenses.json")
        # plafond déjà atteint par des tâches réussies : une reprise de fichier manquant ne dépense rien et n'est pas refusée
        with open(log, "w", encoding="utf-8") as f:
            json.dump([{"nom": name, "tache": TASK, "etat": "success", "credits": 180}], f)
        self.run_main("heros/tripo_heros.py", [self.out, name])
        self.assertEqual(([], [TASK]), (self.posts, self.reads))
        self.assertTrue(ts.received(os.path.join(self.out, name, name + ".glb")))
        with open(log, encoding="utf-8") as f:
            entries = json.load(f)
        entries[0]["credits"] = 180   # la dépense relevée par la doublure (20) remplacée par le plafond
        with open(log, "w", encoding="utf-8") as f:
            json.dump(entries, f)
        # une vraie nouvelle tâche au plafond atteint : refusée avant tout appel payant
        os.environ["REFAIRE"] = "1"
        try:
            with self.assertRaises(SystemExit):
                self.run_main("heros/tripo_heros.py", [self.out, name])
        finally:
            del os.environ["REFAIRE"]
        self.assertEqual([], self.posts)


class Creatures(Offline):
    def test_etape_reussie_sans_fichier_ne_paie_pas(self):
        module = load("donjons/tripo_creatures.py")
        calls = []
        module.call = lambda path, body=None: calls.append((path, body is not None)) or {"data": {"status": "success", "consumed_credit": 25}}
        module.guard = lambda out, genre: self.fail("contrôle de dépense : une tâche payante allait partir")
        module.fetch = lambda url, path, opener=None: open(path, "wb").write(glb(4096))
        module.wait = lambda task: {"status": "success", "consumed_credit": 25, "output": {"model": {"url": "https://exemple.invalid/r.glb"}}}
        os.makedirs(os.path.join(self.out, "D01"))
        with open(os.path.join(self.out, "D01", "taches.json"), "w", encoding="utf-8") as f:
            json.dump({"code": "D01", "nom": "gobelin", "etapes": [{"nom": "rig", "genre": "rig", "tache": TASK, "etat": "success", "credits": 25,
                                                                  "corps": {}}]}, f)
        last = module.step(self.out, {"code": "D01", "nom": "gobelin"}, "rig", "rig", {"type": "animate_rig"}, "gobelin_rig.glb")
        self.assertEqual("success", last["etat"])
        self.assertTrue(ts.received(os.path.join(self.out, "D01", "gobelin_rig.glb")))
        self.assertEqual(1, len(module.notes_of(self.out)["D01"]["etapes"]))
        self.assertEqual([], calls)

    def test_sortie_indisponible_garde_la_note_success(self):
        for rel in ("donjons/tripo_creatures.py", "villageois/tripo_villageois.py"):
            module = load(rel)
            out = tempfile.mkdtemp()
            os.makedirs(os.path.join(out, "D01"))
            note = {"code": "D01", "nom": "gobelin", "etapes": [{"nom": "rig", "genre": "rig", "tache": TASK, "etat": "success", "credits": 25, "corps": {}}]}
            path = os.path.join(out, "D01", "taches.json")
            with open(path, "w", encoding="utf-8") as f:
                json.dump(note, f)
            module.call = lambda p, body=None: self.fail("aucun appel direct attendu")
            module.guard = lambda o, g: self.fail("contrôle de dépense")
            module.wait = lambda task: {"status": "expired", "output": {}}
            with self.assertRaises(SystemExit) as e:
                module.step(out, {"code": "D01", "nom": "gobelin"}, "rig", "rig", {"type": "animate_rig"}, "gobelin_rig.glb")
            self.assertIn("REFAIRE=1", str(e.exception))
            with open(path, encoding="utf-8") as f:
                self.assertEqual(note, json.load(f))

    def test_apercu_manquant_ne_fait_pas_perdre_le_modele(self):
        module = load("donjons/tripo_creatures.py")

        def fetch(url, path, opener=None):
            if path.endswith(".webp"):
                raise ValueError("trop court")
            open(path, "wb").write(glb(4096))
        module.fetch, module.guard = fetch, lambda out, genre: None
        module.call = lambda path, body=None: {"data": {"task_id": "t"}}
        module.wait = lambda task: {"status": "success", "consumed_credit": 20, "output": {"model": "https://x.invalid/m.glb",
                                                                                           "rendered_image": "https://x.invalid/a.webp"}}
        last = module.step(self.out, {"code": "D02", "nom": "orc"}, "modele", "modele", {"type": "text_to_model"}, "orc.glb")
        self.assertEqual("success", last["etat"])
        self.assertEqual("success", module.notes_of(self.out)["D02"]["etapes"][0]["etat"])


if __name__ == "__main__":
    unittest.main()
