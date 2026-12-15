using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Domain.Numerics;
using EdS.Domain.Space;

namespace EdS.Data.Saves
{
    /// <summary>
    /// V3.23 (sauvegarde v39) : une occurrence en cours d'un boss du monde (Grand Solitaire), telle que l'événement la capture
    /// (<c>WorldBossEvent.Capture</c>) : elle reprend exactement là où elle était (vie, participation, place, chemin, flux tirés). Les places
    /// sont en unités brutes (1/10 000 m). Seule la forme est vérifiée ici ; l'accord avec le livre des boss (emplacement, cible, objectifs)
    /// est vérifié à la reprise : une occurrence qui ne s'accorde plus est rejouée depuis ses signes, comme avant la version 39.
    /// </summary>
    public sealed class SavedWorldBossOccurrence
    {
        /// <summary>Points du chemin au plus ; joueurs comptés dans la participation au plus.</summary>
        public const int MaxPath = 64, MaxContributors = 128;

        /// <summary>Revue Codex de la PR #370 : coordonnée brute la plus grande (en valeur absolue) d'une place ou d'un point de chemin.</summary>
        public const long MaxCoordinateRaw = (long)SpaceLimits.MaxCoordinateMeters * Fixed.Scale;

        private static bool InSpace(long raw) => raw >= -MaxCoordinateRaw && raw <= MaxCoordinateRaw;

        /// <summary>
        /// Revue Codex de la PR #370 : temps serveur le plus grand d'une occurrence (ms, 2⁵⁰ : plus de 35 000 ans) ; ses échéances (début +
        /// signes, apparition + annonce ou limite, charge d'un objectif : des durées d'au plus 24 h) restent toujours représentables.
        /// </summary>
        public const long MaxTimeMs = 1L << 50;

        /// <summary>Fenêtre de planification la plus grande (fenêtres d'au moins une heure).</summary>
        public const long MaxWindow = MaxTimeMs / 3_600_000;

        /// <summary>Victoires et défaites gardées par la mémoire du boss (comme le registre des événements).</summary>
        public const long MaxCount = SavedEvent.MaxCount;

        /// <summary>Vie la plus grande d'un boss du monde (comme ses données) ; participation la plus grande d'un joueur.</summary>
        /// <summary>Joueurs actifs gardés (comme <c>WorldBossEvent.SetPlayers</c> : la vie, elle, suit les joueurs des données).</summary>
        public const int MaxPlayers = 10_000;

        public const long MaxBossHealth = WorldBosses.WorldBossValidator.MaxHealth, MaxContribution = 1_000_000_000_000_000;

        public string Boss { get; }
        public long Window { get; }
        public long SignsStartMs { get; }
        public long MemoryWins { get; }
        public long MemoryLosses { get; }
        public long MemoryLastWindow { get; }
        public int MemoryOutcome { get; }
        public long NowMs { get; }
        public long GridMs { get; }
        public int Stage { get; }
        public int Outcome { get; }
        public string Site { get; }
        public long X { get; }
        public long Z { get; }
        public string? Target { get; }
        public IReadOnlyList<KeyValuePair<long, long>> Path { get; }
        public int Destroyed { get; }
        public long ObjectiveSince { get; }
        public long Health { get; }
        public long MaxHealth { get; }
        public int Plate { get; }
        public int Players { get; }
        public bool Shared { get; }
        public IReadOnlyList<KeyValuePair<string, long>> Contributions { get; }

        /// <summary>
        /// V3.23.12 (sauvegarde v41, décision de Damien du 15 décembre 2026, « le héros doit s'impliquer ») : dégâts portés par chaque joueur
        /// <b>lui-même</b> (sans ses compagnons), triés ; seulement des participants, chacun au plus sa participation ; vide avant la version 41.
        /// </summary>
        public IReadOnlyList<KeyValuePair<string, long>> Own { get; }

        /// <summary>Flux tirés (état, incrément) : emplacement, errance, cible.</summary>
        public IReadOnlyList<KeyValuePair<ulong, ulong>> Streams { get; }

        public SavedWorldBossOccurrence(string boss, long window, long signsStartMs, long memoryWins, long memoryLosses, long memoryLastWindow, int memoryOutcome,
            long nowMs, long gridMs, int stage, int outcome, string site, long x, long z, string? target, IEnumerable<KeyValuePair<long, long>> path, int destroyed,
            long objectiveSince, long health, long maxHealth, int plate, int players, bool shared, IEnumerable<KeyValuePair<string, long>> contributions,
            IEnumerable<KeyValuePair<ulong, ulong>> streams, IEnumerable<KeyValuePair<string, long>>? own = null)
        {
            if (!SavedRebuild.IsLocalId(boss)) throw new ArgumentException($"Boss « {boss} » hors du format des sauvegardes.", nameof(boss));
            if (!SavedRebuild.IsLocalId(site)) throw new ArgumentException($"Emplacement « {site} » hors du format des sauvegardes.", nameof(site));
            if (target != null && !SavedRebuild.IsLocalId(target)) throw new ArgumentException($"Cible « {target} » hors du format des sauvegardes.", nameof(target));
            // Revue Codex de la PR #370 : temps bornés et ordonnés (signes ≤ maintenant ≤ 2⁵⁰ ms ; grille et charge au plus maintenant).
            if (window < 0 || window > MaxWindow || signsStartMs < 0 || nowMs < 0 || nowMs > MaxTimeMs || signsStartMs > nowMs || gridMs < 0 || gridMs > nowMs
                || objectiveSince > nowMs)
                throw new ArgumentOutOfRangeException(nameof(nowMs), "temps de l'occurrence incohérents.");
            if (memoryWins < 0 || memoryWins > MaxCount || memoryLosses < 0 || memoryLosses > MaxCount || memoryLastWindow < -1 || memoryLastWindow > MaxWindow
                || memoryOutcome < 0 || memoryOutcome > 2)
                throw new ArgumentOutOfRangeException(nameof(memoryWins), "mémoire du boss hors des bornes.");
            if (stage < 0 || stage > 6 || outcome < 0 || outcome > 2) throw new ArgumentOutOfRangeException(nameof(stage), "étape ou issue inconnue.");
            if (destroyed < 0 || destroyed > 64 || objectiveSince < -1 || plate < 0 || plate > 16 || players < 0 || players > MaxPlayers)
                throw new ArgumentOutOfRangeException(nameof(destroyed), "état de l'assaut hors des bornes.");
            if (maxHealth < 0 || maxHealth > MaxBossHealth || health < 0 || health > maxHealth) throw new ArgumentOutOfRangeException(nameof(health), "vie hors de [0, max].");
            var steps = (path ?? throw new ArgumentNullException(nameof(path))).ToList();
            if (steps.Count > MaxPath) throw new ArgumentException($"{steps.Count} points de chemin, au plus {MaxPath}.", nameof(path));
            // Revue Codex de la PR #370 : place et chemin dans l'espace (±4 096 m), comme toute position du jeu.
            if (!InSpace(x) || !InSpace(z)) throw new ArgumentOutOfRangeException(nameof(x), "place hors de l'espace (±4 096 m).");
            if (steps.Any(s => !InSpace(s.Key) || !InSpace(s.Value))) throw new ArgumentOutOfRangeException(nameof(path), "point de chemin hors de l'espace (±4 096 m).");
            var given = (contributions ?? throw new ArgumentNullException(nameof(contributions))).OrderBy(c => c.Key, StringComparer.Ordinal).ToList();
            if (given.Count > MaxContributors) throw new ArgumentException($"{given.Count} participants, au plus {MaxContributors}.", nameof(contributions));
            for (int i = 0; i < given.Count; i++)
            {
                if (!SaveValidator.IsDataId(given[i].Key)) throw new ArgumentException($"Participant « {given[i].Key} » hors du format.", nameof(contributions));
                if (i > 0 && given[i - 1].Key == given[i].Key) throw new ArgumentException($"Participant « {given[i].Key} » en double.", nameof(contributions));
                if (given[i].Value < 0 || given[i].Value > MaxContribution) throw new ArgumentOutOfRangeException(nameof(contributions), "participation hors des bornes.");
            }
            // V3.23.12 (version 41) : dégâts du joueur lui-même, même forme que la participation.
            var mine = (own ?? Array.Empty<KeyValuePair<string, long>>()).OrderBy(c => c.Key, StringComparer.Ordinal).ToList();
            if (mine.Count > MaxContributors) throw new ArgumentException($"{mine.Count} joueurs, au plus {MaxContributors}.", nameof(own));
            for (int i = 0; i < mine.Count; i++)
            {
                if (!SaveValidator.IsDataId(mine[i].Key)) throw new ArgumentException($"Joueur « {mine[i].Key} » hors du format.", nameof(own));
                if (i > 0 && mine[i - 1].Key == mine[i].Key) throw new ArgumentException($"Joueur « {mine[i].Key} » en double.", nameof(own));
                if (mine[i].Value < 0 || mine[i].Value > MaxContribution) throw new ArgumentOutOfRangeException(nameof(own), "dégâts du joueur hors des bornes.");
            }
            var rolls = (streams ?? throw new ArgumentNullException(nameof(streams))).ToList();
            if (rolls.Count != 3) throw new ArgumentException("trois flux tirés attendus (emplacement, errance, cible).", nameof(streams));
            if (rolls.Any(r => (r.Value & 1UL) == 0)) throw new ArgumentException("incrément d'un flux pair.", nameof(streams));
            Boss = boss;
            Window = window;
            SignsStartMs = signsStartMs;
            MemoryWins = memoryWins;
            MemoryLosses = memoryLosses;
            MemoryLastWindow = memoryLastWindow;
            MemoryOutcome = memoryOutcome;
            NowMs = nowMs;
            GridMs = gridMs;
            Stage = stage;
            Outcome = outcome;
            Site = site;
            X = x;
            Z = z;
            Target = target;
            Path = steps.AsReadOnly();
            Destroyed = destroyed;
            ObjectiveSince = objectiveSince;
            Health = health;
            MaxHealth = maxHealth;
            Plate = plate;
            Players = players;
            Shared = shared;
            Contributions = given.AsReadOnly();
            Own = mine.AsReadOnly();
            Streams = rolls.AsReadOnly();
        }

        /// <summary>Étapes de l'événement (comme <c>WorldBossStage</c>) et pas de la grille du temps serveur (ms).</summary>
        public const int Signs = 0, Roaming = 1, Announced = 2, Assault = 3, Defeated = 4, Victorious = 5, Gone = 6;
        public const long StepMs = 1000;

        /// <summary>
        /// Revue Codex de la PR #370 : invariants de l'état que le moteur de l'événement peut atteindre, sans le livre des boss (ceux qui
        /// dépendent du livre sont vérifiés à la reprise, <c>WorldBossSaves.Problem</c>) ; null si l'état est atteignable, sinon le champ
        /// fautif (chemin relatif à l'occurrence) et le motif. États atteignables :
        /// <list type="bullet">
        /// <item>issue : aucune (0) de « signes » à « assaut » ; joueurs (1) si et seulement si vaincu ; boss (2) si et seulement si vainqueur
        /// ou parti ;</item>
        /// <item>grille : multiple de la seconde, au moins la seconde des signes, au plus « maintenant » ; tant que l'événement n'est pas clos
        /// (vaincu ou parti), « maintenant » est dans la seconde de la grille ;</item>
        /// <item>signes : ni vie, ni vie maximale, ni plaque, ni participation, ni dégâts d'un joueur, ni cible, ni objectif détruit, ni chemin, ni charge ;</item>
        /// <item>dégâts d'un joueur lui-même (V3.23.12) : d'un participant, au plus sa participation ;</item>
        /// <item>présent (errance à départ) : vie maximale non nulle ; vie de 1 au maximum, nulle seulement vaincu ;</item>
        /// <item>cible : aucune en errance ; présente de l'annonce au départ ; vaincu, présente ou non ;</item>
        /// <item>objectifs détruits : aucun avant l'assaut ou sans cible ; parti : chemin vide ;</item>
        /// <item>charge commencée : seulement à l'assaut (ou vaincu pendant l'assaut), chemin vide, à une seconde de la grille, entre les
        /// signes et la grille.</item>
        /// </list>
        /// </summary>
        public (string Field, string Message)? Inconsistency()
        {
            bool closed = Stage == Defeated || Stage == Gone;
            if (Outcome != (Stage == Defeated ? 1 : Stage == Victorious || Stage == Gone ? 2 : 0)) return ("outcome", "issue incohérente avec l'étape.");
            if (GridMs % StepMs != 0 || GridMs < SignsStartMs - SignsStartMs % StepMs) return ("gridMs", "grille hors de la seconde du temps serveur ou avant les signes.");
            if (!closed && NowMs >= GridMs + StepMs) return ("nowMs", "temps au-delà de la seconde de la grille d'un événement en cours.");
            if (Stage == Signs)
            {
                if (MaxHealth != 0) return ("maxHealth", "vie maximale pendant les signes.");
                if (Health != 0) return ("health", "vie pendant les signes.");
                if (Plate != 0) return ("plate", "plaque pendant les signes.");
                if (Contributions.Count != 0) return ("contributions", "participation pendant les signes.");
                if (Own.Count != 0) return ("own", "dégâts du joueur pendant les signes.");
                if (Path.Count != 0) return ("path", "chemin pendant les signes.");
            }
            else
            {
                if (MaxHealth == 0) return ("maxHealth", "vie maximale nulle d'un boss présent.");
                if ((Stage == Defeated) != (Health == 0)) return ("health", Stage == Defeated ? "boss vaincu encore en vie." : "boss sans vie qui n'est pas vaincu.");
            }
            // V3.23.12 : les dégâts d'un joueur lui-même font partie de sa participation.
            foreach (KeyValuePair<string, long> m in Own)
                if (!(Contributions.FirstOrDefault(c => c.Key == m.Key) is { Key: not null } c) || m.Value > c.Value)
                    return ("own", $"dégâts de « {m.Key} » au-delà de sa participation.");
            if ((Stage == Signs || Stage == Roaming) && Target != null) return ("target", "cible avant son annonce.");
            if (Stage >= Announced && Stage != Defeated && Target is null) return ("target", "cible absente après son annonce.");
            if ((Stage < Assault || Target is null) && Destroyed != 0) return ("destroyed", "objectif détruit hors de l'assaut.");
            if (Stage == Gone && Path.Count != 0) return ("path", "chemin d'un boss parti.");
            if (ObjectiveSince >= 0)
            {
                if (Stage != Assault && !(Stage == Defeated && Target != null)) return ("objectiveSince", "charge commencée hors de l'assaut.");
                if (Path.Count != 0) return ("objectiveSince", "charge commencée avant d'être devant l'objectif (chemin non vide).");
                if (ObjectiveSince % StepMs != 0 || ObjectiveSince > GridMs || ObjectiveSince < SignsStartMs)
                    return ("objectiveSince", "charge commencée hors de la grille de l'événement.");
            }
            return null;
        }
    }

    /// <summary>V3.23 (sauvegarde v39) : un objectif d'une cible villageoise brisé par un boss du monde, à réparer.</summary>
    public sealed class SavedWorldBossDamage
    {
        public string Boss { get; }
        public string Target { get; }
        public string Objective { get; }

        /// <summary>Clé de tri et d'unicité (« boss.cible.objectif »).</summary>
        public string Key => Boss + "." + Target + "." + Objective;

        public SavedWorldBossDamage(string boss, string target, string objective)
        {
            if (!SavedRebuild.IsLocalId(boss)) throw new ArgumentException($"Boss « {boss} » hors du format des sauvegardes.", nameof(boss));
            if (!SavedRebuild.IsLocalId(target)) throw new ArgumentException($"Cible « {target} » hors du format des sauvegardes.", nameof(target));
            if (!SavedRebuild.IsLocalId(objective)) throw new ArgumentException($"Objectif « {objective} » hors du format des sauvegardes.", nameof(objective));
            Boss = boss;
            Target = target;
            Objective = objective;
        }
    }

    /// <summary>
    /// V3.23 (sauvegarde v39) : les boss du monde du personnage : occurrences en cours (une par boss au plus) et dégâts laissés au village
    /// (objectifs brisés, réparés par le joueur). Vide : rien ; absent du fichier tant qu'il est vide.
    /// </summary>
    public sealed class SavedWorldBosses
    {
        public const int MaxOccurrences = 8, MaxDamages = 64;

        public static readonly SavedWorldBosses Empty = new SavedWorldBosses(Array.Empty<SavedWorldBossOccurrence>(), Array.Empty<SavedWorldBossDamage>());

        public IReadOnlyList<SavedWorldBossOccurrence> Occurrences { get; }
        public IReadOnlyList<SavedWorldBossDamage> Damages { get; }

        public bool IsEmpty => Occurrences.Count == 0 && Damages.Count == 0;

        public SavedWorldBosses(IEnumerable<SavedWorldBossOccurrence> occurrences, IEnumerable<SavedWorldBossDamage> damages)
        {
            var o = (occurrences ?? throw new ArgumentNullException(nameof(occurrences))).OrderBy(x => x.Boss, StringComparer.Ordinal).ToList();
            if (o.Count > MaxOccurrences) throw new ArgumentException($"{o.Count} occurrences, au plus {MaxOccurrences}.", nameof(occurrences));
            for (int i = 1; i < o.Count; i++)
                if (o[i - 1].Boss == o[i].Boss) throw new ArgumentException($"Deux occurrences de « {o[i].Boss} ».", nameof(occurrences));
            var d = (damages ?? throw new ArgumentNullException(nameof(damages))).OrderBy(x => x.Key, StringComparer.Ordinal).ToList();
            if (d.Count > MaxDamages) throw new ArgumentException($"{d.Count} dégâts, au plus {MaxDamages}.", nameof(damages));
            for (int i = 1; i < d.Count; i++)
                if (d[i - 1].Key == d[i].Key) throw new ArgumentException($"Dégât « {d[i].Key} » en double.", nameof(damages));
            Occurrences = o.AsReadOnly();
            Damages = d.AsReadOnly();
        }

        /// <summary>L'objectif est-il brisé (pas encore réparé) ?</summary>
        public bool IsDamaged(string boss, string target, string objective) => Damages.Any(x => x.Boss == boss && x.Target == target && x.Objective == objective);

        /// <summary>Même état avec un objectif brisé de plus (déjà brisé, ou plus de place : inchangé).</summary>
        public SavedWorldBosses WithDamage(SavedWorldBossDamage damage)
        {
            if (damage is null) throw new ArgumentNullException(nameof(damage));
            if (Damages.Any(x => x.Key == damage.Key) || Damages.Count >= MaxDamages) return this;
            return new SavedWorldBosses(Occurrences, Damages.Concat(new[] { damage }));
        }

        /// <summary>Même état sans ce dégât (réparé).</summary>
        public SavedWorldBosses WithoutDamage(string key) => new SavedWorldBosses(Occurrences, Damages.Where(x => x.Key != key));

        /// <summary>Même état avec d'autres occurrences en cours.</summary>
        public SavedWorldBosses WithOccurrences(IEnumerable<SavedWorldBossOccurrence> occurrences) => new SavedWorldBosses(occurrences, Damages);
    }
}
