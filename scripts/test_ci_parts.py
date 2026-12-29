"""Contrôles de scripts/ci_parts.py (Python 3, bibliothèque standard seulement, hors ligne, aucun appel à dotnet)."""
from __future__ import annotations

import itertools
from pathlib import Path
import re
import tempfile
import unittest
from xml.sax.saxutils import quoteattr

import category_results as cr
import ci_parts as cp

DLL = "/w/artifacts/bin/EdS.Data.Tests/release/EdS.Data.Tests.dll"
PARTS = [("a", [[cp.nom("x")]]), ("b", None)]


def matches(expression: str, test: dict[str, str]) -> bool:
    """Évalue un filtre vstest (« ~ », « !~ », « & », « | », parenthèses)."""
    def condition(m):
        found = m[3].lower() in test[m[1]].lower()
        return str(found != bool(m[2]))
    text = re.sub(r"(\w+)(!?)~([^&|()]+)", condition, expression)
    return eval(text.replace("&", " and ").replace("|", " or "))


class FilterTests(unittest.TestCase):
    def test_chaque_test_dans_une_et_une_seule_part(self):
        for parts in cp.PARTS.values():
            values = sorted({v for _, alts in parts if alts for a in alts for _, v in a}) + ["autre"]
            for a, b in itertools.product(values, repeat=2):
                test = {"DisplayName": f"{a} {b}", "FullyQualifiedName": f"{a}.{b}"}
                found = [name for name, _ in parts if matches(cp.filtre(parts, name), test)]
                self.assertEqual(1, len(found), (test, found))

    def test_la_derniere_part_prend_le_reste_et_part_inconnue_refusee(self):
        for parts in cp.PARTS.values():
            self.assertIsNone(parts[-1][1])
            self.assertEqual(len(parts), len({name for name, _ in parts}))
        with self.assertRaises(cp.Refused):
            cp.filtre(PARTS, "c")


class ControlTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.root = Path(self.temp.name)

    def tearDown(self):
        self.temp.cleanup()

    def part(self, part: str, names: list[str], start: str = "2026-12-28T10:00:00.0000000+00:00"):
        folder = self.root / "parts" / f"trx-release-{part}"
        folder.mkdir(parents=True)
        units = results = ""
        for i, name in enumerate(names):
            method = name.split("(")[0].rsplit(".", 1)
            units += (f'<UnitTest id="{part}{i}"><TestMethod codeBase="{DLL}" className="{method[0]}" name="{method[1]}"/></UnitTest>')
            results += f'<UnitTestResult testId="{part}{i}" testName={quoteattr(name)} outcome="Passed"/>'
        (folder / "r.trx").write_text(
            f'<TestRun xmlns="{cr.NS["t"]}"><Times start="{start}"/><Results>{results}</Results>'
            f'<TestDefinitions>{units}</TestDefinitions></TestRun>', encoding="utf-8")

    def run_control(self, listed: list[str]):
        listing = f"Test run for {DLL} (.NETCoreApp)\n" + "".join(f"    {n}\n" for n in listed)
        return cp.controle(PARTS, "release", self.root / "parts", listing)

    def test_total_identique_puis_reunion(self):
        self.part("a", ["N.C.x(1)", "N.C.x(2)"])
        self.part("b", ["N.C.y"], "2026-12-28T09:00:00.0000000+00:00")
        counts, roots = self.run_control(["N.C.x(1)", "N.C.x(2)", "N.C.y"])
        self.assertEqual({"a": 2, "b": 1}, counts)
        cp.reunir(roots, self.root / "out")
        merged = cr.read_results(self.root / "out", "Release")
        file, start, results = merged[DLL]
        self.assertEqual(3, len(results))
        self.assertEqual("09:00", __import__("time").strftime("%H:%M", __import__("time").gmtime(start)))

    def test_manquant_en_double_part_absente_ou_vide_refuses(self):
        self.part("a", ["N.C.x"])
        with self.assertRaisesRegex(cp.Refused, "parts attendues"):
            self.run_control(["N.C.x"])
        self.part("b", ["N.C.x"])
        with self.assertRaisesRegex(cp.Refused, "en trop"):
            self.run_control(["N.C.x"])
        with self.assertRaisesRegex(cp.Refused, "non exécuté"):
            self.run_control(["N.C.x", "N.C.x", "N.C.z"])
        (self.root / "parts" / "trx-release-b" / "r.trx").unlink()
        with self.assertRaisesRegex(cp.Refused, "aucun test exécuté"):
            self.run_control(["N.C.x"])

    def test_theorie_non_enumerable_dans_une_seule_part(self):
        self.part("a", ["N.C.t(1)", "N.C.t(2)"])
        self.part("b", ["N.C.y"])
        counts, _ = self.run_control(["N.C.t", "N.C.y"])
        self.assertEqual(2, counts["a"])

    def test_theorie_non_enumerable_aux_noms_abreges_identiques_acceptee(self):
        self.part("a", ["N.C.t(long...)", "N.C.t(long...)", "N.C.t(2)"])
        self.part("b", ["N.C.y"])
        counts, _ = self.run_control(["N.C.t", "N.C.y"])
        self.assertEqual(3, counts["a"])

    def test_theorie_non_enumerable_executee_deux_fois_dans_une_part_refusee(self):
        self.part("a", ["N.C.t(1)", "N.C.t(2)"])
        folder = self.root / "parts" / "trx-release-a"
        (folder / "bis.trx").write_bytes((folder / "r.trx").read_bytes())
        self.part("b", ["N.C.y"])
        with self.assertRaisesRegex(cp.Refused, "en trop"):
            self.run_control(["N.C.t", "N.C.y"])

    def test_theorie_non_enumerable_executee_dans_deux_parts_refusee(self):
        self.part("a", ["N.C.t(1)", "N.C.t(2)"])
        self.part("b", ["N.C.t(1)", "N.C.t(2)"])
        with self.assertRaisesRegex(cp.Refused, "en trop"):
            self.run_control(["N.C.t"])


if __name__ == "__main__":
    unittest.main()
