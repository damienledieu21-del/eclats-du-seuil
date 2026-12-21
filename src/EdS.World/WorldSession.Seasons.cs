using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Crafting;
using EdS.Data.Seasons;
using EdS.Data.Zones;
using EdS.Domain.Space;
using EdS.Data.Story;
using EdS.Domain.Numerics;
using EdS.Domain.Time;

namespace EdS.World
{
    /// <summary>
    /// Saisons (décisions de Damien du 14 et du 15 novembre 2026) : la saison du monde vient de la date réelle, fournie par l'hôte ou le
    /// serveur (<see cref="SetCivilTime"/>, instant UTC ramené à l'heure de Paris), jamais d'une horloge lue par le cœur. Sans date fournie,
    /// la saison reste celle du calendrier du jeu (<see cref="WorldCalendar"/>, comme avant) et rien de saisonnier n'est ouvert : nœuds de
    /// saison fermés, passage du lac gelé fermé, île verrouillée (option prudente), contenu saisonnier en jeu ou non. La neige et l'hiver blanc restent un effet visuel : aucune
    /// règle de combat ne lit la saison.
    /// </summary>
    public sealed partial class WorldSession
    {
        private SeasonBook? _seasons;
        private SeasonState? _civilSeason;

        /// <summary>Contenu saisonnier en jeu (null : aucun ; aucun passage saisonnier ouvert).</summary>
        public SeasonBook? Seasons => _seasons;

        /// <summary>Instant UTC (secondes) fourni en dernier par l'hôte ou le serveur, ou null.</summary>
        public long? CivilUtcSeconds { get; private set; }

        /// <summary>Saison réelle (heure de Paris) au dernier instant fourni, ou null si l'hôte n'a pas fourni de date.</summary>
        public SeasonState? CivilSeason => _civilSeason;

        /// <summary>Met en jeu le contenu saisonnier validé (null : aucun).</summary>
        public void UseSeasons(SeasonBook? book) => _seasons = book;

        /// <summary>
        /// L'hôte ou le serveur fournit l'instant UTC <paramref name="unixSeconds"/> (secondes depuis le 1er janvier 1970) ; le serveur fait
        /// foi. Instant hors bornes : refusé, rien ne change.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Instant hors de [<see cref="ParisTime.MinUnixSeconds"/>, <see cref="ParisTime.MaxUnixSeconds"/>].</exception>
        public void SetCivilTime(long unixSeconds)
        {
            SeasonState state = SeasonCalendar.AtUtc(unixSeconds);   // lève avant toute mutation
            var before = Definition is ZoneDefinition zone ? SeasonalPassageKeys(zone).ToList() : null;
            _civilSeason = state;
            CivilUtcSeconds = unixSeconds;
            _civilTick = Zone.WorldTick;
            // Revue Codex de la PR #206 : gel ou fonte en direct : les sessions ouvertes que touche un passage saisonnier qui change sont
            // renouvelées au prochain tick avec l'aire de la saison nouvelle ; à la fonte, un joueur sur la glace va sur la rive la plus proche.
            if (_host != null && before != null && Definition is ZoneDefinition z)
            {
                var after = SeasonalPassageKeys(z).ToList();
                var changed = z.Passages.Where(p => before.Contains(z.PassageKey(p.Id)) != after.Contains(z.PassageKey(p.Id))).Select(p => p.Obstacle).ToList();
                if (changed.Count > 0) _seasonChanged = (_seasonChanged ?? new List<string>()).Concat(changed).Distinct(StringComparer.Ordinal).ToList();
            }
        }

        /// <summary>
        /// Revue Codex de la PR #206 : positions libres quand un passage saisonnier (une bande, comme la glace du lac) redevient un obstacle
        /// sous un joueur : les deux bouts du grand axe de la bande, 1 m au-delà de son rayon, le plus proche d'abord ; ailleurs, aucune. Déterministe (virgule fixe, ordre de la zone).
        /// </summary>
        internal static IReadOnlyList<GroundVector> OffSeasonalStrip(ZoneDefinition zone, SeasonBook? seasons, GroundVector at, Fixed radius)
        {
            if (seasons is null) return Array.Empty<GroundVector>();
            foreach (Passage p in zone.Passages)
            {
                bool ford = seasons.FloodsPassage(p.Id);   // V3.24.5 : un gué en crue
                if (!ford && !seasons.Passages.Any(s => s.Id == p.Id)) continue;   // seulement les passages saisonniers
                if (!(zone.Setup.Space?.Obstacles.FirstOrDefault(o => o.Id == p.Obstacle) is SpaceObstacle strip)) continue;
                Fixed minX = strip.Points.Min(q => q.X), maxX = strip.Points.Max(q => q.X), minZ = strip.Points.Min(q => q.Z), maxZ = strip.Points.Max(q => q.Z);
                Fixed m = radius + Fixed.FromInt(1);
                if (at.X < minX - m || at.X > maxX + m || at.Z < minZ - m || at.Z > maxZ + m) continue;
                // V3.24.5 : sur un gué qui monte, la rive de son côté, en face (le gué est une bande en travers de la rivière).
                if (ford)
                {
                    IReadOnlyList<GroundVector> banks = FloodRules.BankSpots(strip.Points, at, radius);
                    if (banks.Count > 0) return banks;
                    continue;
                }
                // Les deux bouts du grand axe, le plus proche d'abord (à égalité : le bout bas d'abord, ordre fixe).
                if (maxZ - minZ >= maxX - minX)
                {
                    Fixed x = at.X < minX + radius ? minX + radius : at.X > maxX - radius ? maxX - radius : at.X;
                    var low = new GroundVector(x, minZ - m);
                    var high = new GroundVector(x, maxZ + m);
                    return at.Z - minZ <= maxZ - at.Z ? new[] { low, high } : new[] { high, low };
                }
                Fixed z = at.Z < minZ + radius ? minZ + radius : at.Z > maxZ - radius ? maxZ - radius : at.Z;
                var west = new GroundVector(minX - m, z);
                var east = new GroundVector(maxX + m, z);
                return at.X - minX <= maxX - at.X ? new[] { west, east } : new[] { east, west };
            }
            return Array.Empty<GroundVector>();
        }

        private long _civilTick;

        /// <summary>Revue Codex de la PR #206 : obstacles des passages saisonniers changés par la date, à renouveler au prochain tick joué
        /// (après le premier tick de la session : la session de départ a d'abord reçu le personnage).</summary>
        private List<string>? _seasonChanged;

        private void RenewSeasonalSessions()
        {
            if (_seasonChanged is null || _host is null || Zone.Engine.CurrentTick == 0) return;
            _host.RenewForSeason(_seasonChanged);
            _seasonChanged = null;
        }

        /// <summary>
        /// Fêtes aux vraies dates : jour réel (heure de Paris) du jour du monde <paramref name="day"/>, pris à midi du monde, projeté depuis le
        /// dernier instant fourni par l'hôte et le tick du monde où il l'a été (une journée du monde dure <see cref="WorldClock.DayLengthMs"/>
        /// de jeu) ; null sans date fournie ou hors du calendrier.
        /// </summary>
        public CivilDate? CivilDateOfDay(long day) => CivilDateOf(day, Zone.Clock);

        /// <summary>V3.24.5 : <see cref="CivilDateOfDay"/> avec l'horloge <paramref name="clock"/> (l'hôte des secteurs, avant la session de la partie).</summary>
        private CivilDate? CivilDateOf(long day, WorldClock clock) => CivilUtcSeconds is long utc ? CivilDateAt(day, clock, utc, _civilTick) : (CivilDate?)null;

        /// <summary>
        /// V3.24.5 (revue Codex de la PR #409) : la même projection, pure : jour réel du jour du monde <paramref name="day"/> quand l'instant
        /// <paramref name="utc"/> a été fourni au tick du monde <paramref name="civilTick"/> (l'arrivée d'une partie : le tick de sa sauvegarde).
        /// </summary>
        internal static CivilDate? CivilDateAt(long day, WorldClock clock, long utc, long civilTick)
        {
            if (day < 0) return null;
            long noon = WorldEventSchedule.TickAt(clock, checked(day * WorldClock.MinutesPerDay + WorldClock.MinutesPerDay / 2));
            long ms = checked((noon - civilTick) * clock.TickMilliseconds);
            long seconds = checked(utc + (ms >= 0 ? ms / 1000 : -((-ms + 999) / 1000)));
            if (seconds < ParisTime.MinUnixSeconds || seconds > ParisTime.MaxUnixSeconds) return null;
            return ParisTime.ToLocal(seconds).Date;
        }

        /// <summary>Rang de la saison du monde (0 : printemps … 3 : hiver) : la saison réelle si une date est fournie, sinon celle du calendrier du jeu.</summary>
        public int SeasonIndex => _civilSeason is SeasonState s ? (int)s.Season : WorldCalendar.SeasonIndexOf(Zone.Time.Day);

        /// <summary>
        /// Le nœud de récolte <paramref name="node"/> se récolte en cette saison : un nœud de toute l'année toujours ; un nœud de saison (métiers,
        /// version 4) seulement pendant ses saisons, et jamais sans date fournie (option prudente). Nœud inconnu : vrai (la récolte le refuse).
        /// </summary>
        public bool NodeInSeason(string node) =>
            !(Workshop?.Book.Nodes.FirstOrDefault(n => n.Id == node) is GatheringNode g) || g.InSeason(_civilSeason?.Season)
                && (_seasons is null || !_seasons.IsVineNode(node) || VineNow == VineState.Ripe);   // V2.44.2 : vendanges, vigne mûre

        /// <summary>
        /// V3.23.27 (métiers, version 5) : la recette <paramref name="recipe"/> se fait en cette saison : une recette de toute l'année toujours ;
        /// une recette de saison (les plats des quatre saisons) seulement pendant ses saisons, et jamais sans date fournie (comme les nœuds).
        /// </summary>
        public bool RecipeInSeason(Recipe recipe) => (recipe ?? throw new ArgumentNullException(nameof(recipe))).InSeason(_civilSeason?.Season);

        /// <summary>Jour réel (heure de Paris) du dernier instant fourni par l'hôte ou le serveur, ou null.</summary>
        public CivilDate? CivilDay => CivilUtcSeconds is long utc ? ParisTime.ToLocal(utc).Date : (CivilDate?)null;

        /// <summary>
        /// Sous-lot V2.44.2 (décision de Damien du 20 novembre 2026) : état de la vigne ce jour (verte, mûre en septembre, vendangée) ; null
        /// sans contenu saisonnier de version 2 ou sans date fournie.
        /// </summary>
        public VineState? VineNow => _seasons?.VineOn(CivilDay);

        /// <summary>
        /// Sous-lot V2.44.2 : le sol est enneigé sous le joueur (neige de plaine ou du col, contenu saisonnier de version 2, date fournie) ;
        /// faux dans un intérieur, sans date, sans joueur présent.
        /// </summary>
        public bool SnowUnderPlayer => _seasons?.Snow != null && InSeasonZone && ((INarrativeWorld)this).PlayerPosition is GroundVector at && _seasons.SnowAt(CivilDay, at);

        /// <summary>
        /// Relecture indépendante de la PR #229 : la partie se joue dehors, dans la zone du contenu saisonnier (jamais dans un intérieur : la
        /// boulangerie, l'auberge ; jamais dans une autre zone, où les lieux du col et les routes ne veulent rien dire).
        /// </summary>
        private bool InSeasonZone => _seasons != null && Definition is ZoneDefinition d && !d.Indoor && d.Id == _seasons.ZoneId;

        /// <summary>
        /// Sous-lot V2.44.2 (décision de Damien du 20 novembre 2026 : la neige ralentit hors des chemins, hors combat) : le joueur doit
        /// marcher dans la neige maintenant : sol enneigé, hors des chemins de la zone (à plus d'une demi-largeur de leur axe) et hors combat.
        /// Le pont l'envoie au moteur (commandes <c>snow</c> et <c>snowEnd</c>) : pas −10 %. Déterministe (date fournie, position, combat).
        /// </summary>
        public bool SnowWanted =>
            !InCombat && SnowUnderPlayer && ((INarrativeWorld)this).PlayerPosition is GroundVector at && !SeasonSnow.OnRoad(Definition?.Roads ?? Array.Empty<Road>(), at);

        /// <summary>
        /// Le passage saisonnier <paramref name="passage"/> est ouvert (le lac gelé : glace praticable). Sans contenu saisonnier ou sans date
        /// fournie : fermé (option prudente).
        /// </summary>
        /// <exception cref="ArgumentException">Passage inconnu du contenu saisonnier.</exception>
        public bool PassageOpen(string passage) => _seasons != null && _seasons.Passage(passage).IsOpen(_civilSeason?.Ice);

        /// <summary>Le verrou saisonnier <paramref name="id"/> (l'île secrète) est ouvert : son passage l'est (sans contenu saisonnier : fermé).</summary>
        public bool LockOpen(string id) => _seasons != null && _seasons.LockOpen(id, _civilSeason?.Ice);

        /// <summary>
        /// Taux de présence d'un Écho dans la brume en cette saison (borné par le validateur), ou null sans contenu saisonnier ni date
        /// fournie. Le tirage, par volume de brume et au plus <see cref="SeasonBook.MaxEchoesPerVolume"/> Échos, revient à qui fait apparaître
        /// les Échos de la brume.
        /// </summary>
        public Fixed? MistEchoPresence => _seasons != null && _civilSeason is SeasonState s ? _seasons.MistEchoPresence(s.Season) : (Fixed?)null;

        /// <summary>
        /// V3.23.26 : l'Écho de la brume <paramref name="population"/> vient le jour de <paramref name="time"/> : tirage du jour
        /// (<see cref="MistEchoes.Comes"/>) au taux de la saison du monde (<see cref="SeasonIndex"/> : la date fournie, sinon le calendrier du
        /// jeu). Sans contenu saisonnier : jamais (option prudente). Le temps (la brume) est vérifié à part, comme pour les autres créatures.
        /// </summary>
        private bool MistEchoComes(Population population, WorldTime time) =>
            _seasons is SeasonBook book && MistEchoes.Comes(Zone.Id, time.Day, population.Creature, book.MistEchoPresence((Season)SeasonIndex));

        /// <summary>V3.23.26 : les Échos de la brume de cette zone qui viennent aujourd'hui (tirage du jour), dans l'ordre des volumes.</summary>
        public IReadOnlyList<string> MistEchoesToday
        {
            get
            {
                if (!(_seasons is SeasonBook book) || Definition is null || Definition.Id != book.ZoneId) return Array.Empty<string>();
                var list = new List<string>();
                long day = Zone.Time.Day;
                Fixed presence = book.MistEchoPresence((Season)SeasonIndex);
                foreach (MistVolume v in book.MistVolumes)
                    foreach (string c in v.Creatures)
                        if (MistEchoes.Comes(Zone.Id, day, c, presence)) list.Add(c);
                return list;
            }
        }
    }
}
