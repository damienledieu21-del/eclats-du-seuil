# Atelier Éclats du Seuil — kit des villageois (V3.24) : tests hors ligne de tripo_villageois.py (aucun réseau, aucune clé, aucune dépense).
#   python3 -I test_tripo_villageois.py
# Revue Codex de la PR #406 : une étape réussie dont le fichier local manque reprend la sortie de sa tâche (son identifiant) au lieu d'en
# créer une nouvelle, payante ; une nouvelle tâche ne part que sans tâche notée, après un échec, ou avec REFAIRE=1. Les appels à Tripo sont
# remplacés par des doublures : toute création de tâche (POST /task) ou tout contrôle de dépense fait échouer le test.
import json, os, sys, tempfile, unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import tripo_villageois as t  # noqa: E402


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
                f.write(b"glb")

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
            f.write(b"glb")
        t.step(self.out, {"code": "V02", "nom": "paysanne"}, "rig", "rig", {"type": "animate_rig"}, "paysanne_rig.glb")
        self.assertEqual([], self.calls)


if __name__ == "__main__":
    unittest.main()
