using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Seasons;
using EdS.Data.Zones;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Domain.Time;

namespace EdS.World
{
    /// <summary>V3.24.5 : une épave sur la berge, telle que la partie la montre.</summary>
    public sealed class WreckView
    {
        public FloodWreck Wreck { get; }

        /// <summary>Premier jour du monde de l'épisode de crue qui l'a laissée (sa clé au registre).</summary>
        public long FloodDay { get; }

        internal WreckView(FloodWreck wreck, long floodDay)
        {
            Wreck = wreck;
            FloodDay = floodDay;
        }
    }

    /// <summary>V3.24.5 : refus de la fouille d'une épave (refus atomique : rien ne change).</summary>
    public enum WreckRefusal
    {
        None = 0,

        /// <summary>Aucune épave de ce nom sur la berge aujourd'hui (pas de crue finie, ou déjà fouillée).</summary>
        NotHere = 1,

        /// <summary>Trop loin de l'épave.</summary>
        TooFar = 2,

        /// <summary>Le sac ou la bourse ne peut pas tout prendre : rien n'est pris.</summary>
        Full = 3,

        /// <summary>Le registre du monde est presque plein (borne technique).</summary>
        RegistryFull = 4,

        /// <summary>Personnage vaincu ou absent de la session.</summary>
        Unable = 5,
    }

    /// <summary>
    /// V3.24.5 (« une météo qui compte », décision de Damien du 19 décembre 2026 : le gué en crue est coupé quelques jours au printemps,
    /// <b>jamais le chemin</b> ; le pont et le voyage rapide restent ouverts, aucune quête n'est bloquée) : la crue des gués dans la partie,
    /// recalculée (<see cref="FloodRules"/>) du jour du monde, de sa date réelle (projetée de celle fournie par l'hôte) et de la pluie des
    /// jours d'avant. En crue, chaque session qui s'ouvre garde l'obstacle des gués (même ouverts pour de bon par la quête des passages, rien
    /// n'est retiré du registre) ; quand la crue monte ou baisse avec le jour, les sessions qui touchent un gué sont renouvelées (comme la glace
    /// du lac), et un joueur dans l'eau est porté sur la rive de son côté. Après la crue, ses épaves attendent sur la berge (fouillées une fois
    /// par crue, clé au registre du monde). Sauvegarde inchangée.
    /// </summary>
    public sealed partial class WorldSession
    {
        /// <summary>V3.24.5 : portée de la fouille d'une épave (m).</summary>
        public static readonly Fixed WreckReach = Fixed.FromInt(3);

        /// <summary>État de la crue avec lequel les sessions ont été ouvertes ou renouvelées en dernier (null : aucune encore).</summary>
        private bool? _floodKnown;

        private string WeatherZone => _storyZone ?? Zone.Id;

        /// <summary>V3.24.5 : le jour du monde <paramref name="day"/> est en crue (contenu saisonnier de version 4, date fournie ; sinon jamais).</summary>
        public bool FloodOn(long day) => FloodAt(day, WeatherZone, Zone.Clock);

        private bool FloodAt(long day, string weatherZone, WorldClock clock)
        {
            if (!(_seasons?.Flood is SeasonFlood f)) return false;
            CivilDate? date = CivilDateOf(day, clock);
            // Mémoire de quelques jours (la crue est lue à chaque tick et à chaque image) : même jour, même date, même zone du temps, même réponse.
            for (int i = 0; i < _floodMemo.Count; i++)
            {
                (long d, CivilDate? c, string z, bool v) = _floodMemo[i];
                if (d == day && Equals(c, date) && z == weatherZone) return v;
            }
            bool flooded = FloodRules.Flooded(f, weatherZone, day, date);
            if (_floodMemo.Count >= FloodMemoSize) _floodMemo.RemoveAt(0);
            _floodMemo.Add((day, date, weatherZone, flooded));
            return flooded;
        }

        private const int FloodMemoSize = 8;
        private readonly List<(long Day, CivilDate? Date, string Zone, bool Flooded)> _floodMemo = new List<(long, CivilDate?, string, bool)>(FloodMemoSize);

        /// <summary>V3.24.5 : les gués sont en crue aujourd'hui.</summary>
        public bool Flooded => FloodOn(Zone.Time.Day);

        /// <summary>V3.24.5 : le passage <paramref name="passage"/> est un gué en crue maintenant.</summary>
        public bool FordFlooded(string passage) => _seasons != null && _seasons.FloodsPassage(passage) && Flooded;

        /// <summary>
        /// V3.24.5 : clés des passages de <paramref name="zone"/> que la crue ferme maintenant (les gués de la crue, dans la zone du contenu
        /// saisonnier) ; vide hors crue, sans contenu de version 4 ou sans date.
        /// </summary>
        /// <remarks>Appelé par l'hôte des secteurs à chaque session qui s'ouvre, avec son jour du monde ; la première fois, l'état de la crue
        /// retenu pour les sessions (<see cref="WatchFlood"/> le compare ensuite à celui du moment).</remarks>
        internal IEnumerable<string> FloodedPassageKeys(ZoneDefinition zone, long day, string weatherZone, WorldClock clock)
        {
            // Revue Codex de la PR #409 (P1) : l'état appliqué est retenu même sans crue possible (pas encore de saisons ni de date, à
            // l'ouverture d'une session construite avant elles) : la première crue constatée ensuite renouvelle les sessions.
            if (!(_seasons?.Flood is SeasonFlood f) || zone.Id != _seasons.ZoneId)
            {
                _floodKnown ??= false;
                return Array.Empty<string>();
            }
            bool flooded = FloodAt(day, weatherZone, clock);
            _floodKnown ??= flooded;
            if (!flooded) return Array.Empty<string>();
            return zone.Passages.Where(p => f.Passages.Contains(p.Id)).Select(p => zone.PassageKey(p.Id)).ToList();
        }

        /// <summary>
        /// V3.24.5 (revue Codex de la PR #409, P1) : clés des gués que la crue ferme à l'arrivée d'une partie sur une sauvegarde au tick du monde
        /// <paramref name="worldTick"/>, la date <paramref name="civilUtcSeconds"/> fournie à ce tick (vide sans crue, sans date, ou hors de la
        /// zone du contenu saisonnier). Fonction pure, même règle que les sessions de la partie : la place d'arrivée (reprise, halte, voyage,
        /// réveil) se juge avec les mêmes passages fermés que la session qui s'ouvrira.
        /// </summary>
        public static IReadOnlyList<string> FloodClosedKeys(ZoneDefinition zone, SeasonBook? seasons, long? civilUtcSeconds, long worldTick, string? weatherZone = null)
        {
            if (zone is null) throw new ArgumentNullException(nameof(zone));
            if (!(seasons?.Flood is SeasonFlood f) || !(civilUtcSeconds is long utc) || zone.Id != seasons.ZoneId || worldTick < 0) return Array.Empty<string>();
            var clock = new WorldClock(zone.Setup.Combat.TickMilliseconds);
            long day = clock.At(worldTick).Day;
            if (!FloodRules.Flooded(f, weatherZone ?? zone.Id, day, CivilDateAt(day, clock, utc, worldTick))) return Array.Empty<string>();
            return zone.Passages.Where(p => f.Passages.Contains(p.Id)).Select(p => zone.PassageKey(p.Id)).ToList();
        }

        /// <summary>
        /// À chaque tick, avant les renouvellements de saison : la crue a-t-elle monté ou baissé (jour du monde nouveau, date nouvelle) ? Les
        /// sessions qui touchent un gué sont alors renouvelées avec l'aire nouvelle.
        /// </summary>
        private void WatchFlood()
        {
            if (!(_seasons?.Flood is SeasonFlood f) || !(Definition is ZoneDefinition zone) || zone.Id != _seasons.ZoneId) return;
            bool now = Flooded;
            if (_floodKnown is bool before && before != now && _host != null)
            {
                var obstacles = zone.Passages.Where(p => f.Passages.Contains(p.Id)).Select(p => p.Obstacle).ToList();
                if (obstacles.Count > 0) _seasonChanged = (_seasonChanged ?? new List<string>()).Concat(obstacles).Distinct(StringComparer.Ordinal).ToList();
            }
            _floodKnown = now;
        }

        /// <summary>
        /// V3.24.5 : le gué en crue le plus proche à moins de la distance d'avertissement (pour le dire avant d'y entrer : « Le gué est en
        /// crue »), ou null. Dehors, dans la zone du contenu saisonnier seulement.
        /// </summary>
        public string? FloodedFordNear
        {
            get
            {
                if (!(_seasons?.Flood is SeasonFlood f) || !InSeasonZone || !Flooded || !(((INarrativeWorld)this).PlayerPosition is GroundVector at)) return null;
                long warn = f.WarnMeters.Raw;
                foreach (Passage p in Definition!.Passages)
                {
                    if (!f.Passages.Contains(p.Id) || !(Definition.Setup.Space?.Obstacles.FirstOrDefault(o => o.Id == p.Obstacle) is SpaceObstacle strip)) continue;
                    long cx = 0, cz = 0;
                    foreach (GroundVector q in strip.Points) { cx += q.X.Raw; cz += q.Z.Raw; }
                    cx /= strip.Points.Count;
                    cz /= strip.Points.Count;
                    if (Planar.LengthSquared(checked(cx - at.X.Raw), checked(cz - at.Z.Raw)) <= checked(warn * warn)) return p.Id;
                }
                return null;
            }
        }

        private Func<long, bool>? _floodOn;
        private IReadOnlyList<WreckView>? _wrecks;
        private (long Day, long? Utc, long CivilTick, int Searched, Zone? Zone) _wrecksKey;
        private int _wrecksSearched;

        /// <summary>
        /// V3.24.5 : les épaves sur la berge aujourd'hui, pas encore fouillées après leur épisode de crue (ordre des données). Relecture
        /// indépendante de la PR #409 : gardées pour le jour du monde, la date fournie, la session et les fouilles faites (lues à chaque image).
        /// </summary>
        public IReadOnlyList<WreckView> Wrecks
        {
            get
            {
                if (!(_seasons?.Flood is SeasonFlood f) || f.Wrecks.Count == 0 || !InSeasonZone) return Array.Empty<WreckView>();
                var key = (Zone.Time.Day, CivilUtcSeconds, _civilTick, _wrecksSearched, (Zone?)Zone);
                if (_wrecks != null && _wrecksKey.Equals(key)) return _wrecks;
                Func<long, bool> flooded = _floodOn ??= FloodOn;
                var list = new List<WreckView>();
                foreach (FloodWreck w in f.Wrecks)
                    if (FloodRules.WreckThere(w, key.Day, flooded, out long episode) && !Registered(FloodRules.WreckKey(Zone.Id, episode, w.Id)))
                        list.Add(new WreckView(w, episode));
                _wrecks = list;
                _wrecksKey = key;
                return list;
            }
        }

        /// <summary>
        /// V3.24.5 : fouille l'épave <paramref name="wreck"/> : tout ou rien (objets au sac, cuivre à la bourse, expérience sous le plafond),
        /// réservé sur une copie de l'inventaire avant toute mutation ; sa clé entre au registre du monde (une fois par crue). Refus atomique.
        /// </summary>
        public WreckRefusal SearchWreck(string wreck, out WreckView? found)
        {
            found = null;
            if (wreck is null) throw new ArgumentNullException(nameof(wreck));
            if (IsDefeated || !(((INarrativeWorld)this).PlayerPosition is GroundVector at)) return WreckRefusal.Unable;
            WreckView? v = Wrecks.FirstOrDefault(x => x.Wreck.Id == wreck);
            if (v is null) return WreckRefusal.NotHere;
            GroundVector w = v.Wreck.At;
            if (Planar.LengthSquared(checked(w.X.Raw - at.X.Raw), checked(w.Z.Raw - at.Z.Raw)) > checked(WreckReach.Raw * WreckReach.Raw)) return WreckRefusal.TooFar;
            if (RegistryRoom - 1 < DeathReserve) return WreckRefusal.RegistryFull;
            Inventory trial = Inventory.Clone();
            foreach ((string item, int count) in v.Wreck.Items)
                if (trial.Add(item, count) != InventoryRefusal.None) return WreckRefusal.Full;
            if (!EdS.Data.Saves.Coins.TryAdd(_character.Money, v.Wreck.Money, out long money)) return WreckRefusal.Full;
            long xp = Math.Min(EdS.Data.Saves.SaveValidator.MaxXp, checked(_character.Xp + v.Wreck.Xp));
            if (!Zone.Consume(FloodRules.WreckKey(Zone.Id, v.FloodDay, v.Wreck.Id))) return WreckRefusal.NotHere;
            _wrecksSearched = unchecked(_wrecksSearched + 1);
            Inventory.CopyFrom(trial);
            _character = _character.WithMoney(money).WithXp(xp);
            found = v;
            return WreckRefusal.None;
        }
    }
}
