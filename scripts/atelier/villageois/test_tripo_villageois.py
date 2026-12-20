# Atelier Éclats du Seuil — kit des villageois (V3.24) : tests hors ligne de tripo_villageois.py (aucun réseau, aucune clé, aucune dépense).
#   python3 -I test_tripo_villageois.py
# Revue Codex de la PR #406 : une étape réussie dont le fichier local manque reprend la sortie de sa tâche (son identifiant) au lieu d'en
# créer une nouvelle, payante ; une nouvelle tâche ne part que sans tâche notée, après un échec, ou avec REFAIRE=1. Les appels à Tripo sont
# remplacés par des doublures : toute création de tâche (POST /task) ou tout contrôle de dépense fait échouer le test. Un téléchargement
# coupé ne laisse jamais de fichier à sa place, et un fichier vide ou tronqué compte comme absent.
import io, json, os, struct, sys, tempfile, unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import tripo_villageois as t  # noqa: E402


def glb(size, declared=None):
    """Un .glb minimal de « size » octets dont l'en-tête annonce « declared » (par défaut sa vraie taille)."""
    return b"glTF" + struct.pack("<II", 2, size if declared is None else declared) + b"\0" * (size - 12)


class Decide(unittest.TestCase):
    def test_regles(self):
        ok, pending, failed = {"etat": "success"}, {"etat": None}, {"etat": "failed"}
        self.assertEqual("nouvelle", t.decide(None, False, False))
        self.assertEqual("fait", t.decide(ok, True, False))
        self.assertEqual("retelecharger", t.decide(ok, False, False))
        self.assertEqual("nouvelle", t.decide(ok, True, True))       # REFAIRE=1 : reprise voulue (dépense)
        self.assertEqual("nouvelle", t.decide(ok, False, True))
        self.assertEqual("reprendre", t.decide(pending, False, False))
        self.assertEqual("reprendre", t.decide(pending, False, True))  # une tâche en cours n'est jamais doublée
        self.assertEqual("nouvelle", t.decide(failed, False, False))


class Step(unittest.TestCase):
    def setUp(self):
        self.saved = (t.call, t.fetch, t.guard, t.wait)
        self.calls = []

        def call(path, body=None):
            self.calls.append((path, body is not None))
            if body is not None:
                raise AssertionError("nouvelle tâche créée : " + path)
            return {"data": {"status": "success", "consumed_credit": 25, "output": {"model": {"url": "https://exemple.invalid/rig.glb"}}}}

        def guard(out, genre):
            raise AssertionError("contrôle de dépense : une tâche payante allait partir")

        def fetch(url, path):
            with open(path, "wb") as f:
                f.write(glb(4096))

        t.call, t.guard, t.fetch = call, guard, fetch
        t.wait = lambda task: call("/task/" + task)["data"]
        self.out = tempfile.mkdtemp()
        os.makedirs(os.path.join(self.out, "V02"))
        note = {"code": "V02", "nom": "paysanne", "etapes": [
            {"nom": "rig", "genre": "rig", "tache": "0a9a93fb-2530-4fe5-9e1e-519a510b0517", "etat": "success", "credits": 25, "corps": {}}]}
        with open(os.path.join(self.out, "V02", "taches.json"), "w", encoding="utf-8") as f:
            json.dump(note, f)
        os.environ.pop("REFAIRE", None)

    def tearDown(self):
        t.call, t.fetch, t.guard, t.wait = self.saved

    def test_fichier_absent_retelecharge_sans_nouvelle_tache(self):
        sheet = {"code": "V02", "nom": "paysanne"}
        last = t.step(self.out, sheet, "rig", "rig", {"type": "animate_rig"}, "paysanne_rig.glb")
        self.assertEqual("success", last["etat"])
        self.assertTrue(os.path.exists(os.path.join(self.out, "V02", "paysanne_rig.glb")))
        self.assertEqual([("/task/0a9a93fb-2530-4fe5-9e1e-519a510b0517", False)], self.calls)   # une lecture, aucune création
        notes = t.notes_of(self.out)["V02"]["etapes"]
        self.assertEqual(1, len(notes))   # aucune tâche ajoutée : le plafond ne compte rien de plus
        self.assertEqual(25, t.counted(self.out))

    def test_fichier_present_rien_a_faire(self):
        with open(os.path.join(self.out, "V02", "paysanne_rig.glb"), "wb") as f:
            f.write(glb(4096))
        t.step(self.out, {"code": "V02", "nom": "paysanne"}, "rig", "rig", {"type": "animate_rig"}, "paysanne_rig.glb")
        self.assertEqual([], self.calls)

    def test_fichier_vide_ou_tronque_compte_comme_absent(self):
        # Le fichier laissé par une coupure (vide ou de quelques octets) : la sortie est reprise, sans nouvelle tâche.
        # Plus de 1 Ko mais tronqué (en-tête qui annonce plus), ou pas un GLB : comptés comme absents aussi.
        for content in (b"", b"glTF" * 10, glb(4096)[:3000], b"x" * 4096):
            with open(os.path.join(self.out, "V02", "paysanne_rig.glb"), "wb") as f:
                f.write(content)
            self.calls.clear()
            t.step(self.out, {"code": "V02", "nom": "paysanne"}, "rig", "rig", {"type": "animate_rig"}, "paysanne_rig.glb")
            self.assertEqual([("/task/0a9a93fb-2530-4fe5-9e1e-519a510b0517", False)], self.calls)
            self.assertEqual(4096, os.path.getsize(os.path.join(self.out, "V02", "paysanne_rig.glb")))
            self.assertEqual(1, len(t.notes_of(self.out)["V02"]["etapes"]))


class Fetch(unittest.TestCase):
    """Le vrai fetch, avec une réponse simulée (aucun réseau)."""

    class Answer(io.BytesIO):
        def __init__(self, data, cut_after=None, length=None):
            super().__init__(data)
            self.cut_after = cut_after
            self.sent = 0
            self.headers = {} if length is None else {"Content-Length": str(length)}

        def read(self, size=-1):
            block = super().read(size)
            self.sent += len(block)
            if self.cut_after is not None and self.sent > self.cut_after:
                raise ConnectionResetError("coupure simulée")
            return block

    def setUp(self):
        self.folder = tempfile.mkdtemp()
        self.path = os.path.join(self.folder, "paysan_rig.glb")

    def opener(self, answer):
        return lambda request, timeout=None: answer

    def test_coupure_ne_laisse_aucun_fichier(self):
        answer = self.Answer(glb(3 << 20), cut_after=(1 << 20))
        with self.assertRaises(ConnectionResetError):
            t.fetch("https://exemple.invalid/rig.glb", self.path, self.opener(answer))
        self.assertEqual([], os.listdir(self.folder))   # ni le fichier, ni le temporaire
        self.assertFalse(t.received(self.path))

    def test_coupure_garde_l_ancien_fichier_entier(self):
        with open(self.path, "wb") as f:
            f.write(glb(4096))
        with self.assertRaises(ConnectionResetError):
            t.fetch("https://exemple.invalid/rig.glb", self.path, self.opener(self.Answer(glb(3 << 20), cut_after=10)))
        with open(self.path, "rb") as f:
            self.assertEqual(glb(4096), f.read())
        self.assertEqual(["paysan_rig.glb"], os.listdir(self.folder))

    def test_reponse_trop_courte_refusee(self):
        with self.assertRaises(ValueError):
            t.fetch("https://exemple.invalid/rig.glb", self.path, self.opener(self.Answer(b"")))
        self.assertEqual([], os.listdir(self.folder))

    def test_fermeture_propre_avant_la_fin_refusee(self):
        # Le serveur ferme proprement : read() rend un bloc partiel puis b"", sans erreur ; le Content-Length annoncé le trahit.
        data = glb(3 << 20)
        with self.assertRaises(ValueError):
            t.fetch("https://exemple.invalid/rig.glb", self.path, self.opener(self.Answer(data[:(2 << 20)], length=len(data))))
        self.assertEqual([], os.listdir(self.folder))
        # Sans Content-Length, l'en-tête du GLB le trahit (longueur annoncée plus grande que reçue).
        with self.assertRaises(ValueError):
            t.fetch("https://exemple.invalid/rig.glb", self.path, self.opener(self.Answer(data[:(2 << 20)])))
        self.assertEqual([], os.listdir(self.folder))

    def test_glb_sans_en_tete_refuse(self):
        with self.assertRaises(ValueError):
            t.fetch("https://exemple.invalid/rig.glb", self.path, self.opener(self.Answer(b"<html>" + b"x" * 4096)))
        self.assertEqual([], os.listdir(self.folder))
        # Un autre fichier (l'aperçu .webp) n'a pas d'en-tête GLB à vérifier : seule la longueur compte.
        image = os.path.join(self.folder, "apercu.webp")
        t.fetch("https://exemple.invalid/apercu.webp", image, self.opener(self.Answer(b"RIFF" + b"w" * 4096, length=4100)))
        self.assertTrue(t.received(image))

    def test_received_lit_l_en_tete_du_glb(self):
        for content, ok in ((glb(4096), True), (glb(4096)[:3000], False), (glb(4096, declared=5000), False), (b"x" * 4096, False)):
            with open(self.path, "wb") as f:
                f.write(content)
            self.assertEqual(ok, t.received(self.path), len(content))

    def test_reception_complete(self):
        data = glb(2 << 20)
        t.fetch("https://exemple.invalid/rig.glb", self.path, self.opener(self.Answer(data, length=len(data))))
        with open(self.path, "rb") as f:
            self.assertEqual(data, f.read())
        self.assertEqual(["paysan_rig.glb"], os.listdir(self.folder))
        self.assertTrue(t.received(self.path))


if __name__ == "__main__":
    unittest.main()
