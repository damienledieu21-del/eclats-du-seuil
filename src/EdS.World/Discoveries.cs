using System;
using System.Collections.Generic;
using EdS.Data.Exploration;
using EdS.Data.Saves;
using EdS.Domain.Time;

namespace EdS.World
{
    /// <summary>V3.19 : motif d'un refus de l'exploration récompensée (rien n'a changé).</summary>
    public enum DiscoveryRefusal
    {
        None = 0,

        /// <summary>Découverte (ou élément) inconnue dans la zone de la partie, ou partie sans catalogue.</summary>
        Unknown,

        /// <summary>Déjà faite : trésor ouvert, carte déterrée, énigme résolue, chasse finie.</summary>
        AlreadyDone,

        /// <summary>Personnage absent, mort ou vaincu.</summary>
        Unavailable,

        /// <summary>Hors de portée.</summary>
        OutOfReach,

        /// <summary>En plein combat.</summary>
        InCombat,

        /// <summary>Pas là maintenant : caché (pas encore fouillé), ou ses conditions (moment, temps, saison, découverte requise) manquent.</summary>
        Hidden,

        /// <summary>Les objets ne tiennent pas dans l'inventaire.</summary>
        BagFull,

        /// <summary>L'or dépasserait la bourse.</summary>
        PurseFull,

        /// <summary>Creuser : aucune carte de cette zone dans le sac.</summary>
        NoMap,

        /// <summary>Creuser : pas au bon endroit.</summary>
        WrongPlace,

        /// <summary>Chasse : la bête n'est pas encore vaincue (sa tanière ne se fouille qu'après).</summary>
        BeastAlive,

        /// <summary>
        /// Le registre de l'exploration du personnage est plein : plus de place pour une découverte faite (<see cref="SavedExploration.MaxDone"/>)
        /// ou pour une nouvelle chasse en cours (<see cref="SavedExploration.MaxHunts"/>), occupées par des clés d'un autre catalogue gardées
        /// telles quelles (revue Codex de la PR #366).
        /// </summary>
        RegistryFull,

        /// <summary>V3.24.1 : une cloche gardée : son gardien est là, vivant, tout près (<see cref="EdS.Data.Exploration.ExplorationValidator.GuardianRadius"/> m).</summary>
        GuardianNear,

        /// <summary>V3.24.1 : une cloche encore muette : une découverte qu'elle requiert (une énigme tout près) n'est pas faite.</summary>
        Silent,
    }

    /// <summary>V3.19 : ce qui vient de se passer dans l'exploration (annonces, crochets des hauts faits du V3.17).</summary>
    public enum DiscoveryNoticeKind
    {
        TreasureRevealed = 0,
        TreasureOpened,
        StoneRead,
        StoneReread,
        MapDug,
        PuzzleMoved,
        PuzzleSolved,
        TraceFound,
        DenFound,
        BeastSlain,
        HuntDone,
        RankReached,

        /// <summary>V3.24.1 : une cloche sonne pour la première fois (découverte faite).</summary>
        BellRung,

        /// <summary>V3.24.1 : une cloche déjà sonnée sonne encore (rien ne change).</summary>
        BellRerung,

        /// <summary>V3.24.1 : la dernière des cloches a sonné : le Cerf d'Aube descend, la salle cachée s'ouvre (clé : celle de la salle).</summary>
        CrownsAwakened,

        /// <summary>V3.24.1 : la salle cachée ouverte : le Cerf d'Aube devient la monture du personnage (clé : celle de la salle).</summary>
        StagTamed,

        /// <summary>V3.24.8 : un Écho-souvenir regardé pour la première fois (découverte faite ; la scène est à montrer).</summary>
        EchoWatched,

        /// <summary>V3.24.8 : un Écho-souvenir déjà regardé, revu sur place (rien ne change).</summary>
        EchoReplayed,

        /// <summary>V3.24.8 : tous les Échos sauf le secret sont regardés : le treizième se montre (clé : la sienne).</summary>
        EchoesGathered,

        /// <summary>V3.24.8 : tous les Échos du catalogue sont regardés, le treizième compris (clé : celle du treizième).</summary>
        EchoesComplete,
    }

    /// <summary>V3.19 : une annonce de l'exploration (texte à montrer, récompenses données).</summary>
    public sealed class DiscoveryNotice
    {
        public DiscoveryNoticeKind Kind { get; }

        /// <summary>Clé de la découverte (« treasure.cache_du_saule »), ou du rang atteint (son texte).</summary>
        public string Key { get; }

        /// <summary>Clé du texte à montrer (ouverture, pierre, trace…), ou null.</summary>
        public string? Text { get; }

        public IReadOnlyList<(string Item, int Count)> Items { get; }
        public long Money { get; }
        public long Xp { get; }

        /// <summary>Énigme : l'issue du coup joué ; sinon <see cref="PuzzleMove.Refused"/>.</summary>
        public PuzzleMove Move { get; }

        public DiscoveryNotice(DiscoveryNoticeKind kind, string key, string? text = null, IReadOnlyList<(string Item, int Count)>? items = null, long money = 0,
            long xp = 0, PuzzleMove move = PuzzleMove.Refused)
        {
            Kind = kind;
            Key = key ?? throw new ArgumentNullException(nameof(key));
            Text = text;
            Items = items ?? Array.Empty<(string, int)>();
            Money = money;
            Xp = xp;
            Move = move;
        }
    }

    /// <summary>V3.19 : creuser loin de la carte : plus loin que le voisinage, dans le voisinage, ou tout près.</summary>
    public enum DigHint
    {
        Far = 0,
        Near = 1,
        VeryNear = 2,
    }

    /// <summary>
    /// V3.19 : règles pures de l'exploration récompensée (aucun état) : les conditions d'une découverte, à l'heure, au temps et à la saison
    /// du monde, et contre les découvertes déjà faites.
    /// </summary>
    public static class Discoveries
    {
        /// <summary>Portée d'un trésor, d'une pierre, d'un élément d'énigme, d'une trace (comme un secret de zone).</summary>
        public const int Reach = 2;

        /// <summary>Fouille : un trésor caché à moins de <see cref="SearchRadius"/> m est trouvé.</summary>
        public const int SearchRadius = 5;

        /// <summary>Indice d'un trésor caché, montré à moins de <see cref="ClueRadius"/> m.</summary>
        public const int ClueRadius = 15;

        /// <summary>Traces d'une piste visibles à moins de <see cref="TraceSight"/> m ; une piste commence à moins de <see cref="TraceSight"/> m de sa première trace.</summary>
        public const int TraceSight = 30;

        /// <summary>Creuser : « dans le voisinage » à moins de <see cref="NearMeters"/> m de la cachette (ou tout près à trois rayons).</summary>
        public const int NearMeters = 25;

        public static string PhaseId(DayPhase phase) => phase switch
        {
            DayPhase.Night => "night",
            DayPhase.Dawn => "dawn",
            DayPhase.Day => "day",
            _ => "dusk",
        };

        /// <summary>
        /// Les conditions de moment, de temps, de saison et de découvertes requises tiennent (la fouille est à part). Sous terre ou à
        /// l'intérieur (<paramref name="sheltered"/>), le temps ne compte pas (il n'y en a pas).
        /// </summary>
        /// <param name="requires">V3.24.1 : faux, les découvertes requises ne comptent pas (une cloche se voit avant que son énigme soit résolue).</param>
        public static bool Hold(DiscoveryConditions c, DayPhase phase, WeatherKind weather, int season, bool sheltered, SavedExploration done, bool requires = true)
        {
            if (c is null) throw new ArgumentNullException(nameof(c));
            if (done is null) throw new ArgumentNullException(nameof(done));
            if (c.Phases.Count > 0 && !Contains(c.Phases, PhaseId(phase))) return false;
            if (c.Weather.Count > 0 && !sheltered)
            {
                bool any = false;
                foreach (string w in c.Weather) any |= WorldWeather.Matches(weather, w);
                if (!any) return false;
            }
            if (c.Seasons.Count > 0 && !Contains(c.Seasons, SeasonCalendar.Id((Season)season))) return false;
            if (requires) foreach (string k in c.Requires) if (!done.Has(k)) return false;
            return true;
        }

        private static bool Contains(IReadOnlyList<string> list, string value)
        {
            foreach (string s in list) if (s == value) return true;
            return false;
        }

        /// <summary>Découvertes faites qui sont au catalogue (le rang d'explorateur les compte).</summary>
        public static int DoneIn(ExplorationBook book, SavedExploration done)
        {
            if (book is null) throw new ArgumentNullException(nameof(book));
            int n = 0;
            foreach (string k in done.Done) if (book.Of(k) != null) n++;
            return n;
        }
    }
}
