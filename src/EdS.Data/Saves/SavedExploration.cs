using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Exploration;

namespace EdS.Data.Saves
{
    /// <summary>
    /// V3.19 (sauvegarde v35) : l'exploration récompensée du personnage : les découvertes faites (trésors ouverts, pierres lues, cartes
    /// déterrées, énigmes résolues, chasses finies), par clé (« treasure.cache_du_saule »), et l'étape de chaque chasse en cours. Rien d'autre :
    /// l'avancée d'une énigme dans une session (leviers déjà tirés) ne se garde pas. Une clé que le catalogue n'a plus est gardée telle quelle,
    /// sans effet ; l'accord avec le catalogue n'est pas exigé (comme la corruption).
    /// V3.24.3 (sauvegarde v44, décision de Damien du 19 décembre 2026) : les cartes postales de l'album (<see cref="Postcards"/>), une par
    /// point de vue photographié au bon endroit, dans le bon sens et aux bonnes conditions ; un point de vue que la liste n'a plus est gardé
    /// tel quel, sans effet.
    /// </summary>
    public sealed class SavedExploration
    {
        /// <summary>Découvertes faites au plus (au-dessus de toutes celles que le catalogue peut tenir) ; chasses en cours au plus ; étape au plus.</summary>
        public const int MaxDone = 1024, MaxHunts = 32, MaxStage = 64;

        /// <summary>V3.24.3 : cartes postales au plus (au-dessus des points de vue de la liste) ; longueur au plus d'un identifiant.</summary>
        public const int MaxPostcards = 64, MaxPostcardId = 48;

        public static readonly SavedExploration Empty = new SavedExploration(Array.Empty<string>(), Array.Empty<KeyValuePair<string, int>>());

        /// <summary>Clés des découvertes faites, en ordre ordinal, sans doublon.</summary>
        public IReadOnlyList<string> Done { get; }

        /// <summary>Étape de chaque chasse en cours (de 1 à <see cref="MaxStage"/>), par identifiant de chasse, en ordre ordinal.</summary>
        public IReadOnlyList<KeyValuePair<string, int>> Hunts { get; }

        private readonly HashSet<string> _done;

        /// <summary>V3.24.3 (version 44) : points de vue dont la carte postale est à l'album, en ordre ordinal, sans doublon.</summary>
        public IReadOnlyList<string> Postcards { get; }

        public bool IsEmpty => Done.Count == 0 && Hunts.Count == 0 && Postcards.Count == 0;

        /// <summary>Un identifiant de point de vue au format des sauvegardes (« col_au_lever »).</summary>
        public static bool IsPostcardId(string? id) => id != null && id.Length <= MaxPostcardId && SavedRebuild.IsLocalId(id);

        public SavedExploration(IEnumerable<string> done, IEnumerable<KeyValuePair<string, int>> hunts, IEnumerable<string>? postcards = null)
        {
            if (done is null) throw new ArgumentNullException(nameof(done));
            if (hunts is null) throw new ArgumentNullException(nameof(hunts));
            var keys = done.OrderBy(k => k, StringComparer.Ordinal).ToList();
            if (keys.Count > MaxDone) throw new ArgumentException($"{keys.Count} découvertes, au plus {MaxDone}.", nameof(done));
            for (int i = 0; i < keys.Count; i++)
            {
                if (!ExplorationValidator.IsKey(keys[i])) throw new ArgumentException($"Découverte « {keys[i]} » hors du format des sauvegardes.", nameof(done));
                if (i > 0 && keys[i - 1] == keys[i]) throw new ArgumentException($"Découverte « {keys[i]} » en double.", nameof(done));
            }
            var stages = hunts.OrderBy(h => h.Key, StringComparer.Ordinal).ToList();
            if (stages.Count > MaxHunts) throw new ArgumentException($"{stages.Count} chasses en cours, au plus {MaxHunts}.", nameof(hunts));
            for (int i = 0; i < stages.Count; i++)
            {
                if (!SavedRebuild.IsLocalId(stages[i].Key)) throw new ArgumentException($"Chasse « {stages[i].Key} » hors du format des sauvegardes.", nameof(hunts));
                if (i > 0 && stages[i - 1].Key == stages[i].Key) throw new ArgumentException($"Chasse « {stages[i].Key} » en double.", nameof(hunts));
                if (stages[i].Value < 1 || stages[i].Value > MaxStage) throw new ArgumentOutOfRangeException(nameof(hunts), $"Étape hors de [1, {MaxStage}].");
                if (keys.Contains("hunt." + stages[i].Key)) throw new ArgumentException($"Chasse « {stages[i].Key} » à la fois finie et en cours.", nameof(hunts));
            }
            var cards = (postcards ?? Array.Empty<string>()).OrderBy(k => k, StringComparer.Ordinal).ToList();
            if (cards.Count > MaxPostcards) throw new ArgumentException($"{cards.Count} cartes postales, au plus {MaxPostcards}.", nameof(postcards));
            for (int i = 0; i < cards.Count; i++)
            {
                if (!IsPostcardId(cards[i])) throw new ArgumentException($"Carte postale « {cards[i]} » hors du format des sauvegardes.", nameof(postcards));
                if (i > 0 && cards[i - 1] == cards[i]) throw new ArgumentException($"Carte postale « {cards[i]} » en double.", nameof(postcards));
            }
            Done = keys.AsReadOnly();
            Hunts = stages.AsReadOnly();
            Postcards = cards.AsReadOnly();
            _done = new HashSet<string>(keys, StringComparer.Ordinal);
        }

        /// <summary>La découverte de clé <paramref name="key"/> est faite.</summary>
        public bool Has(string key) => key != null && _done.Contains(key);

        /// <summary>Étape de la chasse <paramref name="hunt"/> (0 : pas commencée, ou finie).</summary>
        public int StageOf(string hunt)
        {
            foreach (KeyValuePair<string, int> h in Hunts) if (h.Key == hunt) return h.Value;
            return 0;
        }

        /// <summary>
        /// La découverte <paramref name="key"/> peut être marquée faite sans dépasser <see cref="MaxDone"/> (déjà faite : rien à ajouter).
        /// Revue Codex de la PR #366 : une sauvegarde valide peut tenir des clés d'un autre catalogue ; vérifié avant toute mutation.
        /// </summary>
        public bool RoomFor(string key) => Has(key) || Done.Count < MaxDone;

        /// <summary>La chasse <paramref name="hunt"/> peut avoir une étape sans dépasser <see cref="MaxHunts"/> (déjà en cours : rien à ajouter).</summary>
        public bool RoomForHunt(string hunt) => StageOf(hunt) > 0 || Hunts.Count < MaxHunts;

        /// <summary>Découvertes faites d'un genre (préfixe de clé « stone. »…).</summary>
        public int CountOf(DiscoveryKind kind)
        {
            string prefix = ExplorationBook.PrefixOf(kind) + ".";
            return Done.Count(k => k.StartsWith(prefix, StringComparison.Ordinal));
        }

        /// <summary>Même état, la découverte <paramref name="key"/> faite (une chasse finie quitte les chasses en cours).</summary>
        public SavedExploration WithDone(string key)
        {
            if (Has(key)) return this;
            string? hunt = key != null && key.StartsWith("hunt.", StringComparison.Ordinal) ? key.Substring(5) : null;
            return new SavedExploration(Done.Append(key!), Hunts.Where(h => h.Key != hunt), Postcards);
        }

        /// <summary>Même état, la chasse <paramref name="hunt"/> à l'étape <paramref name="stage"/> (0 : retirée des chasses en cours).</summary>
        public SavedExploration WithStage(string hunt, int stage) =>
            new SavedExploration(Done, Hunts.Where(h => h.Key != hunt).Concat(stage > 0 ? new[] { new KeyValuePair<string, int>(hunt, stage) } : Array.Empty<KeyValuePair<string, int>>()),
                Postcards);

        /// <summary>V3.24.3 : la carte postale du point de vue <paramref name="viewpoint"/> est à l'album.</summary>
        public bool HasPostcard(string viewpoint) => viewpoint != null && Postcards.Contains(viewpoint);

        /// <summary>V3.24.3 : la carte postale peut entrer à l'album sans dépasser <see cref="MaxPostcards"/> (déjà là : rien à ajouter).</summary>
        public bool RoomForPostcard(string viewpoint) => HasPostcard(viewpoint) || Postcards.Count < MaxPostcards;

        /// <summary>V3.24.3 : même état, la carte postale du point de vue <paramref name="viewpoint"/> à l'album.</summary>
        public SavedExploration WithPostcard(string viewpoint) =>
            HasPostcard(viewpoint) ? this : new SavedExploration(Done, Hunts, Postcards.Append(viewpoint));
    }
}
