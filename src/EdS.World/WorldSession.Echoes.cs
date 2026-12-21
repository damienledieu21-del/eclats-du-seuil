using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Exploration;
using EdS.Data.Story;
using EdS.Domain.Space;
using EdS.Domain.Time;

namespace EdS.World
{
    /// <summary>
    /// V3.24.8 (plan « Les Vallons, encore plus loin », idée 5 ; décision 6 de Damien du 19 décembre 2026 : la quête des Échos ajoute à
    /// l'histoire sans changer la fin) : les Échos-souvenirs dans une session. Un Écho se montre quand ses conditions tiennent (moment, temps,
    /// saison, découvertes requises), une nuit de lune fendue s'il le demande, et le treizième (secret) seulement quand tous les autres sont
    /// regardés ; il ne se bat pas. À portée (<see cref="EchoReach"/> m), hors combat, la touche d'action le regarde : la première fois, la
    /// découverte est faite (« echo.… », sauvegarde v47) avec ses récompenses, en entier ou pas du tout ; ensuite il se revoit sur place, sans
    /// rien changer. Les douze regardés apprennent <see cref="EchoesTwelveFact"/> (le treizième se montre), les treize
    /// <see cref="EchoesAllFact"/> (la quête secrète s'ouvre chez Ysarn). Chaque opération est un refus atomique.
    /// </summary>
    public sealed partial class WorldSession
    {
        /// <summary>V3.24.8 : fait appris quand tous les Échos sauf le secret sont regardés (le treizième se montre).</summary>
        public const string EchoesTwelveFact = StoryValidator.EchoesTwelveFact;

        /// <summary>V3.24.8 : fait appris quand tous les Échos du catalogue sont regardés (la quête « Le nom gratté » s'ouvre).</summary>
        public const string EchoesAllFact = StoryValidator.EchoesAllFact;

        /// <summary>V3.24.8 : portée d'un Écho (m) : on s'approche d'une silhouette, sans la toucher.</summary>
        public const int EchoReach = 3;

        /// <summary>
        /// V3.24.7 (fusion avec la V3.24.8) : la nuit du monde en cours est une nuit de lune fendue, la Nuit Rouge de la session
        /// (<see cref="RedNightNow"/> : catalogue de la lune en jeu et date fournie par l'hôte, verdict gardé jusqu'à l'aube). Sans catalogue
        /// ou sans date, la lune est ordinaire : faux.
        /// </summary>
        public bool SplitMoonNight => RedNightNow;

        /// <summary>
        /// Décision de Damien du 21 décembre 2026 (vers 17 h) : les Échos de lune fendue se montrent la nuit de Nuit Rouge <b>et la nuit de
        /// sa veille</b> (ciel « omen »), deux soirs par mois réel : <see cref="SplitMoonNight"/> ou <see cref="EveNightNow"/>, le même verdict
        /// de nuit gardé jusqu'à l'aube. (La réponse du même jour, « visibles toutes les nuits », ne valait qu'en attendant la V3.24.7.)
        /// </summary>
        public bool MoonEchoNight => SplitMoonNight || EveNightNow;

        /// <summary>V3.24.8 : Échos de la zone de la partie (tous, visibles ou non).</summary>
        public IReadOnlyList<EchoMemory> EchoesHere => HereOf(_exploration?.Echoes).ToList();

        /// <summary>V3.24.8 : Échos regardés qui sont au catalogue.</summary>
        public int EchoesSeen => _exploration is ExplorationBook book ? book.Echoes.Count(e => Discovered(e.Key)) : 0;

        /// <summary>V3.24.8 : Échos du catalogue (le treizième compris).</summary>
        public int EchoesTotal => _exploration?.Echoes.Count ?? 0;

        /// <summary>V3.24.8 : tous les autres Échos du catalogue que <paramref name="e"/> sont regardés (le treizième peut se montrer).</summary>
        public bool OtherEchoesSeen(EchoMemory e) =>
            e != null && _exploration is ExplorationBook book && book.Echoes.All(x => x.Id == e.Id || Discovered(x.Key));

        /// <summary>
        /// V3.24.8 : le moment de l'Écho tient maintenant : ses conditions (moment, temps, saison, découvertes requises) et, pour un Écho de
        /// lune fendue, la nuit de Nuit Rouge ou de sa veille (<see cref="MoonEchoNight"/>, jamais sans catalogue de la lune ni date fournie).
        /// </summary>
        public bool EchoMoment(EchoMemory e) =>
            e != null && ConditionsHold(e.Conditions) && (!e.Moon || Zone.Time.Phase == DayPhase.Night && MoonEchoNight);

        /// <summary>V3.24.8 : l'Écho se montre maintenant (dans la zone de la partie, à son moment ; le secret, les autres regardés).</summary>
        public bool EchoShown(EchoMemory e) =>
            e != null && e.Zone == Definition?.Id && EchoMoment(e) && (!e.Secret || OtherEchoesSeen(e));

        /// <summary>V3.24.8 : Échos visibles de la zone de la partie (regardés compris : ils se revoient).</summary>
        public IReadOnlyList<EchoMemory> EchoesShown => HereOf(_exploration?.Echoes).Where(EchoShown).ToList();

        /// <summary>V3.24.8 : Écho visible à portée du personnage vivant, le plus proche, ou null.</summary>
        public EchoMemory? EchoInReach => Standing() is GroundVector p
            ? HereOf(_exploration?.Echoes).Where(e => Within(p, e.Position, EchoReach) && EchoShown(e))
                .OrderBy(e => Distance2(p, e.Position)).ThenBy(e => e.Id, StringComparer.Ordinal).FirstOrDefault()
            : null;

        /// <summary>
        /// V3.24.8 : indice d'un Écho pas encore regardé, à moins de <see cref="Discoveries.ClueRadius"/> m, qu'il se montre ou non (l'indice
        /// dit son moment : « À l'aube, quand la brume… ») ; celui du treizième seulement les autres regardés. La clé du texte, ou null.
        /// </summary>
        public string? EchoClueNearby => Standing() is GroundVector p
            ? HereOf(_exploration?.Echoes).Where(e => e.Clue != null && !Discovered(e.Key) && (!e.Secret || OtherEchoesSeen(e)) && Within(p, e.Position, Discoveries.ClueRadius))
                .OrderBy(e => Distance2(p, e.Position)).ThenBy(e => e.Id, StringComparer.Ordinal).Select(e => e.Clue).FirstOrDefault()
            : null;

        /// <summary>
        /// V3.24.8 : regarde l'Écho <paramref name="id"/>, à portée. Dans l'ordre : inconnu ici, hors de son moment
        /// (<see cref="DiscoveryRefusal.Hidden"/>), personnage absent, hors de portée, en combat ; déjà regardé : il se revoit
        /// (<see cref="DiscoveryNoticeKind.EchoReplayed"/>, rien ne change) ; sinon ses récompenses en entier ou pas du tout (sac, bourse,
        /// registre) et il compte (<see cref="DiscoveryNoticeKind.EchoWatched"/>). Le dernier des douze apprend <see cref="EchoesTwelveFact"/>
        /// (annonce <see cref="DiscoveryNoticeKind.EchoesGathered"/> au tick suivant), le dernier de tous <see cref="EchoesAllFact"/> (annonce
        /// <see cref="DiscoveryNoticeKind.EchoesComplete"/>). Rien ne change sur un refus.
        /// </summary>
        public DiscoveryRefusal WatchEcho(string id, out DiscoveryNotice? notice)
        {
            notice = null;
            if (!(_exploration?.EchoOf(id ?? string.Empty) is EchoMemory e) || e.Zone != Definition?.Id) return DiscoveryRefusal.Unknown;
            if (!EchoShown(e)) return DiscoveryRefusal.Hidden;
            if (!(Standing() is GroundVector p)) return DiscoveryRefusal.Unavailable;
            if (!Within(p, e.Position, EchoReach)) return DiscoveryRefusal.OutOfReach;
            if (InCombat) return DiscoveryRefusal.InCombat;
            if (Discovered(e.Key))
            {
                notice = new DiscoveryNotice(DiscoveryNoticeKind.EchoReplayed, e.Key);
                return DiscoveryRefusal.None;
            }
            DiscoveryRefusal granted = Grant(e, null, out long xp);
            if (granted != DiscoveryRefusal.None) return granted;
            notice = new DiscoveryNotice(DiscoveryNoticeKind.EchoWatched, e.Key, null, e.Rewards.Items, e.Rewards.Money, xp);
            ExplorationBook book = _exploration!;
            EchoMemory? secret = book.Echoes.FirstOrDefault(x => x.Secret);
            // Les douze (tous sauf le secret) : le treizième se montre ; sans secret au catalogue, il n'y a rien à annoncer.
            if (secret != null && !e.Secret && OtherEchoesSeen(secret) && LearnEchoFact(EchoesTwelveFact))
                _queuedDiscoveries.Add(new DiscoveryNotice(DiscoveryNoticeKind.EchoesGathered, secret.Key));
            if (book.Echoes.All(x => Discovered(x.Key)))
            {
                LearnEchoFact(EchoesTwelveFact);   // une partie qui aurait les douze sans le fait (sauvegarde d'essai)
                if (LearnEchoFact(EchoesAllFact)) _queuedDiscoveries.Add(new DiscoveryNotice(DiscoveryNoticeKind.EchoesComplete, (secret ?? e).Key));
            }
            return DiscoveryRefusal.None;
        }

        /// <summary>V3.24.8 : un fait des Échos, appris tout de suite (annoncé au tick suivant) ; vrai s'il était nouveau.</summary>
        private bool LearnEchoFact(string fact)
        {
            if (HasFact(fact)) return false;
            if (Narrative != null) Narrative.LearnQueued(fact);
            else _pendingFacts.Add(fact);
            return true;
        }
    }
}
