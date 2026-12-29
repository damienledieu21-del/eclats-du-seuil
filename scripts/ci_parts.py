#!/usr/bin/env python3
"""Parts de tests de la CI : filtres « dotnet test » et contrôle qu'aucun test n'est perdu ni exécuté deux fois.

Usage :
  ci_parts.py filtre CONFIGURATION PART
  ci_parts.py controle CONFIGURATION DOSSIER LISTE [--reunir SORTIE]

Partition prouvée par construction : la part n° i prend ses motifs ET exclut ceux de toutes les parts précédentes ; la dernière
(motifs « None ») exclut tous les motifs et prend tout le reste, quoi que contienne le dépôt.

« controle » : DOSSIER contient un sous-dossier « trx-<configuration>-<part> » par part (artefacts téléchargés), LISTE est la sortie de
« dotnet test --no-build -c CONFIGURATION -m:1 --list-tests » sans filtre. Échoue (code 1) si une part manque, est en trop ou n'a
exécuté aucun test, ou si les tests exécutés diffèrent de la liste (nom par nom et assemblage par assemblage, en comptant les
répétitions). « --reunir » écrit ensuite un seul fichier TRX par assemblage, forme attendue par scripts/category_results.py.
"""
from __future__ import annotations

import collections
from pathlib import Path
import sys
import xml.etree.ElementTree as ET

sys.path.insert(0, str(Path(__file__).resolve().parent))   # « python3 -I » n'ajoute pas le dossier du script
import category_results as cr  # noqa: E402

NS = cr.NS


def nom(texte):
    return ("DisplayName", texte)


def classe(texte):
    return ("FullyQualifiedName", texte)


# Lot114dSnapshotDataTests est une seule classe : xUnit exécute ses cas (un par scénario) à la suite, sur un seul fil. Elle est donc
# répartie cas par cas entre les machines.
INSTANTANES = classe("Lot114dSnapshotDataTests")
VALLONS = [nom("zones/vallons.json")]
ENVERS = [nom("zones/envers_vallons.json")]


def instantanes(*zones):
    return [[INSTANTANES, nom("zones/" + zone)] for zone in zones]


# Une part : (nom, alternatives) ; une alternative est une liste de conditions « contient » toutes exigées.
PARTS = {
    "release": [
        ("vallons-v3", [VALLONS, [classe("EdS.Data.Tests.V3")]]),
        ("envers-v1-v2", [ENVERS, [classe("EdS.Data.Tests.V1")], [classe("EdS.Data.Tests.V2")]]),
        ("instantanes", instantanes("crypte", "mine", "egouts", "grotte")),
        ("reste", None),
    ],
    "debug": [
        ("vallons", [VALLONS]),
        ("envers", [ENVERS]),
        ("instantanes-a", instantanes("crypte")),
        ("instantanes-b", instantanes("mine", "egouts", "grotte")),
        ("instantanes-c", [[INSTANTANES]]),
        ("v1-v3", [[classe("EdS.Data.Tests.V1")], [classe("EdS.Data.Tests.V3")]]),
        ("reste", None),
    ],
}


class Refused(Exception):
    pass


def filtre(parts, part: str) -> str:
    exclusions = []
    for name, alternatives in parts:
        if name == part:
            clauses = list(exclusions)
            if alternatives is not None:
                choix = "|".join("&".join(f"{p}~{v}" for p, v in a) for a in alternatives)
                clauses.insert(0, f"({choix})")
            return "&".join(clauses)
        if alternatives is None:
            break
        # Négation d'une alternative « a et b » : « non a ou non b ».
        for a in alternatives:
            non = "|".join(f"{p}!~{v}" for p, v in a)
            exclusions.append(f"({non})" if len(a) > 1 else non)
    raise Refused(f"part inconnue « {part} ».")


def lire_part(dossier: Path, configuration: str):
    """Fichiers TRX non vides d'une part : (assemblage, racine, [(nom affiché, méthode)])."""
    segment = "/" + configuration + "/"
    for file in sorted(dossier.rglob("*.trx")):
        root = ET.parse(file).getroot()
        methods, paths = {}, set()
        for unit in root.iterfind(".//t:UnitTest", NS):
            method = unit.find("t:TestMethod", NS)
            path = (method.get("codeBase") or "").replace("\\", "/")
            if segment not in path.lower():
                raise Refused(f"{file.name} : résultats d'une autre configuration ({path}).")
            paths.add(path)
            methods[unit.get("id")] = f"{method.get('className')}.{method.get('name')}"
        results = [(r.get("testName"), methods.get(r.get("testId"))) for r in root.iterfind(".//t:UnitTestResult", NS)]
        if not paths and not results:
            continue
        if len(paths) != 1 or any(key is None for _, key in results):
            raise Refused(f"{file.name} : fichier de résultats incohérent.")
        yield paths.pop(), root, results


def controle(parts, configuration: str, dossier: Path, listing: str):
    """Rend (nombre de tests exécutés par part, {assemblage : [racines TRX]}) ; lève Refused au moindre écart avec la liste."""
    attendus = {f"trx-{configuration}-{name}": name for name, _ in parts}
    presents = {d.name for d in dossier.iterdir()}
    if presents != set(attendus):
        raise Refused(f"parts attendues {sorted(attendus)}, présentes {sorted(presents)}.")
    executed = collections.defaultdict(list)   # assemblage -> [(n° du fichier TRX, nom affiché, méthode)]
    roots = collections.defaultdict(list)
    counts = {}
    for folder, part in attendus.items():
        counts[part] = 0
        for path, root, results in lire_part(dossier / folder, configuration):
            roots[path].append(root)
            executed[path].extend((len(roots[path]), name, key) for name, key in results)
            counts[part] += len(results)
        if counts[part] == 0:
            raise Refused(f"aucun test exécuté dans la part « {part} ».")
    listed = collections.defaultdict(collections.Counter)
    for dll, names in cr.parse_listing(listing):
        listed[dll].update(cr.as_in_trx(name) for name in names)
    if not listed:
        raise Refused("liste des tests vide.")
    for path in sorted(set(listed) | set(executed)):
        results = executed.get(path, [])
        names = collections.Counter(name for _, name, _ in results)
        expected = collections.Counter(listed.get(path, {}))
        # Théorie dont les données ne sont pas énumérables : listée sous le seul nom de sa méthode, un résultat par cas. C'est un seul
        # cas de test pour le filtre, donc tous ses résultats viennent d'un seul fichier TRX (une seule exécution) ; deux fichiers
        # prouvent une double exécution. Les noms affichés ne prouvent rien : xUnit abrège les longs, deux cas peuvent s'y confondre.
        for method in [m for m in expected if m not in names]:
            cases = [(file, name) for file, name, key in results if key == method and name.startswith(method + "(")]
            if expected[method] == 1 and len({file for file, _ in cases}) == 1:
                del expected[method]
                names -= collections.Counter(name for _, name in cases)
        missing, extra = expected - names, names - expected
        if missing or extra:
            exemple = next(iter(missing or extra))
            raise Refused(f"{Path(path).stem} : {sum(missing.values())} test(s) listé(s) non exécuté(s), {sum(extra.values())} "
                          f"exécuté(s) en trop (double ou absent de la liste), dont « {exemple} ».")
    return counts, dict(roots)


def reunir(roots, sortie: Path) -> None:
    """Un fichier TRX par assemblage ; début retenu : le plus ancien (contrôle de péremption le plus sévère)."""
    ET.register_namespace("", NS["t"])
    sortie.mkdir(parents=True, exist_ok=False)
    for path, parts in roots.items():
        base = min(parts, key=lambda r: cr.run_start(r, Path(path)))
        definitions = base.find("t:TestDefinitions", NS)
        results = base.find("t:Results", NS)
        known = {unit.get("id") for unit in definitions}
        for root in parts:
            if root is base:
                continue
            for unit in root.find("t:TestDefinitions", NS):
                if unit.get("id") not in known:
                    known.add(unit.get("id"))
                    definitions.append(unit)
            results.extend(list(root.find("t:Results", NS)))
        # Les totaux d'une seule part seraient faux ; category_results.py ne les lit pas.
        for tag in ("t:ResultSummary", "t:TestEntries", "t:TestLists"):
            for element in base.findall(tag, NS):
                base.remove(element)
        ET.ElementTree(base).write(sortie / f"{Path(path).stem}.trx", encoding="utf-8", xml_declaration=True)


def main(argv: list[str]) -> int:
    try:
        if len(argv) == 4 and argv[1] == "filtre":
            print(filtre(PARTS[argv[2]], argv[3]))
            return 0
        if len(argv) in (5, 7) and argv[1] == "controle" and (len(argv) == 5 or argv[5] == "--reunir"):
            configuration = argv[2].lower()
            counts, roots = controle(PARTS[configuration], configuration, Path(argv[3]), Path(argv[4]).read_text(encoding="utf-8-sig"))
            for part, count in counts.items():
                print(f"part {part} : {count} test(s)")
            print(f"total exécuté : {sum(counts.values())} test(s), identique à la liste complète.")
            if len(argv) == 7:
                reunir(roots, Path(argv[6]))
            return 0
        print(__doc__, file=sys.stderr)
        return 1
    except (Refused, cr.Refused, OSError, KeyError, ET.ParseError, UnicodeDecodeError) as error:
        print(f"Parts de tests refusées : {error}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main(sys.argv))
