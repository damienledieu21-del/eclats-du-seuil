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
        /// <summary>Flux tirés (état, incrément) : emplacement, errance, cible.</summary>
        public IReadOnlyList<KeyValuePair<ulong, ulong>> Streams { get; }

        public SavedWorldBossOccurrence(string boss, long window, long signsStartMs, long memoryWins, long memoryLosses, long memoryLastWindow, int memoryOutcome,
            long nowMs, long gridMs, int stage, int outcome, string site, long x, long z, string? target, IEnumerable<KeyValuePair<long, long>> path, int destroyed,
            long objectiveSince, long health, long maxHealth, int plate, int players, bool shared, IEnumerable<KeyValuePair<string, long>> contributions,
            IEnumerable<KeyValuePair<ulong, ulong>> streams)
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
            if (destroyed < 0 || destroyed > 64 || objectiveSince < -1 || plate < 0 || plate > 16 || players < 0 || players > 100)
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
            Streams = rolls.AsReadOnly();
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
