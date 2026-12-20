using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Dungeons;
using EdS.Data.Saves;
using EdS.Data.Zones;
using EdS.Domain.Numerics;
using EdS.Domain.Space;

namespace EdS.World
{
    /// <summary>
    /// V3.24.4 (donjons héroïques ; décisions de Damien du 19 décembre 2026 : « Héroïque et Érance, deux modes séparés, non cumulables ; une
    /// règle propre au donjon plus une règle de la semaine, un chrono et des apparences ; l'Érance ne change pas ») : la course héroïque dans une
    /// session.
    /// <list type="bullet">
    /// <item><b>Lancer</b> : à la pierre de l'Héroïque, à côté du sceau, une fois le dernier chef vaincu en Normal, sans Érance éveillée dans ce
    /// donjon ; la règle de la semaine est tirée au départ (<see cref="Heroic.WeekRule"/>) et gardée toute la course ; une course lancée ailleurs
    /// est abandonnée. Les pièges désarmés du donjon se réarment. L'aventure rouvre la session : la zone est renforcée (force de l'Héroïque,
    /// « Ennemis enragés » sur les dégâts).</item>
    /// <item><b>Chrono</b> : compté en ticks du monde joués (jamais d'horloge réelle) : un par tick de la session tant que la course dure, où que
    /// soit le personnage ; une halte, un chargement ou le jeu fermé ne comptent pas. Gardé dans la sauvegarde (v45) à chaque écriture.</item>
    /// <item><b>Règles</b> : « Sans soins » (ni potion, ni plat, ni repos hors combat dans le donjon), « Pièges réveillés » (un piège désarmé se
    /// réarme), « Noir complet » (attention aux pièges réduite), « Un seul compagnon » (le premier de la troupe seulement) ; « Ennemis enragés »
    /// est porté par la zone donnée à la session. Le moteur de combat ne change pas.</item>
    /// <item><b>Fin</b> : le dernier chef du donjon tombe, le personnage présent : temps gardé (record, courses), faits de la victoire et des
    /// paliers atteints ; chaque chef du donjon tombé pour la première fois en Héroïque apprend son fait (pièce d'apparence, par les collections).
    /// Une défaite arrête la course (rien de gardé) ; on peut l'abandonner à la pierre.</item>
    /// </list>
    /// Aucune puissance : ni or, ni expérience, ni objet ; les apparences et les titres passent par les hauts faits des collections. Refus
    /// atomiques : refusée, une opération ne change rien.
    /// </summary>
    public sealed partial class WorldSession
    {
        /// <summary>Ticks courus dans cette session par la course en cours, pas encore écrits dans le personnage (voir <see cref="Save"/>).</summary>
        private long _heroicTicks;

        /// <summary>« Pièges réveillés » : tick de la session où chaque piège désarmé a commencé d'attendre son réarmement.</summary>
        private readonly Dictionary<string, long> _disarmedAt = new Dictionary<string, long>(StringComparer.Ordinal);

        private (SavedHeroicRun? Run, Dungeon? Dungeon, IReadOnlyList<HeroicRule> Rules) _heroicRules = (null, null, Array.Empty<HeroicRule>());

        /// <summary>La course héroïque en cours du personnage (dans ce donjon ou un autre), ou null.</summary>
        public SavedHeroicRun? HeroicRun => _character.Heroic.Run;

        /// <summary>Le chrono de la course en cours, en ticks du monde (0 sans course).</summary>
        public long HeroicTicks => HeroicRun is SavedHeroicRun run ? Math.Min(SavedHeroic.MaxTicks, checked(run.Ticks + _heroicTicks)) : 0;

        /// <summary>Le chrono de la course en cours, en millisecondes.</summary>
        public long HeroicMs => Heroic.Milliseconds(HeroicTicks, Zone.Engine.TickMilliseconds);

        /// <summary>La course en cours est dans le donjon dont la zone de la partie est un niveau.</summary>
        public bool HeroicHere => HeroicRun is SavedHeroicRun run && Dungeon is Dungeon d && d.Id == run.Dungeon && d.Heroic != null && _dungeons?.Heroic != null;

        /// <summary>Les règles de la course en cours ici (règle propre, règle de la semaine) ; vide hors d'une course dans ce donjon.</summary>
        public IReadOnlyList<HeroicRule> HeroicRulesHere
        {
            get
            {
                if (!HeroicHere) return Array.Empty<HeroicRule>();
                SavedHeroicRun run = HeroicRun!;
                Dungeon d = Dungeon!;
                // Demandées plusieurs fois par tick (repos, potion, troupe, pièges) : gardées tant que la course et le donjon sont les mêmes.
                if (!ReferenceEquals(_heroicRules.Run, run) || !ReferenceEquals(_heroicRules.Dungeon, d))
                    _heroicRules = (run, d, Heroic.RulesOf(_dungeons!.Heroic!, d.Heroic!.Rule, run.Rule));
                return _heroicRules.Rules;
            }
        }

        /// <summary>La règle du genre <paramref name="kind"/> de la course en cours ici, ou null.</summary>
        public HeroicRule? HeroicRuleHere(HeroicRuleKind kind)
        {
            foreach (HeroicRule r in HeroicRulesHere)
                if (r.Kind == kind) return r;
            return null;
        }

        /// <summary>« Sans soins » vaut ici : ni potion, ni plat, ni repos hors combat.</summary>
        public bool HealingForbidden => HeroicRuleHere(HeroicRuleKind.NoHeal) != null;

        /// <summary>« Noir complet » vaut ici (l'affichage assombrit aussi l'écran).</summary>
        public bool HeroicDarkness => HeroicRuleHere(HeroicRuleKind.Darkness) != null;

        /// <summary>La règle de la semaine du monde en cours pour <paramref name="dungeon"/> (null : pas d'Héroïque).</summary>
        public string? HeroicWeekRule(Dungeon dungeon)
        {
            if (dungeon is null) throw new ArgumentNullException(nameof(dungeon));
            return _dungeons?.Heroic is HeroicRules rules && dungeon.Heroic is DungeonHeroic h ? Heroic.WeekRule(rules, Heroic.WeekOf(WorldDay), h.Rule) : null;
        }

        /// <summary>Distance d'attention du piège <paramref name="trap"/> maintenant (« Noir complet » la réduit).</summary>
        public Fixed TrapNotice(DungeonTrap trap)
        {
            if (trap is null) throw new ArgumentNullException(nameof(trap));
            return HeroicRuleHere(HeroicRuleKind.Darkness) is HeroicRule dark ? Fixed.FromRaw(checked(trap.Notice.Raw * dark.NoticePercent) / 100) : trap.Notice;
        }

        /// <summary>Force des pièges de cette session (pour cent) : celle de l'Érance, ou les dégâts de la course héroïque ici.</summary>
        private long TrapPercent => HeroicHere ? Heroic.Percents(_dungeons!.Heroic!, HeroicRulesHere).Damage : _erancePercent;

        /// <summary>La pierre de l'Héroïque du donjon de la zone, si elle est dans cette zone et à portée du personnage, ou null.</summary>
        public Dungeon? HeroicStoneInReach
        {
            get
            {
                if (!(Dungeon is Dungeon d) || !(d.Heroic is DungeonHeroic h) || _dungeons?.Heroic is null || Definition?.Id != d.SealZone || !(Standing() is GroundVector p))
                    return null;
                return Within(p, h.Stone, checked(DungeonReach + CharacterRadius)) ? d : null;
            }
        }

        /// <summary>La course héroïque peut-elle partir de la pierre maintenant ? Rien ne change.</summary>
        public DungeonRefusal CanStartHeroic()
        {
            if (!(Dungeon is Dungeon d) || _dungeons?.Heroic is null || d.Heroic is null || Definition?.Id != d.SealZone) return DungeonRefusal.Unknown;
            if (!(Standing() is GroundVector)) return DungeonRefusal.Unavailable;
            if (HeroicStoneInReach is null) return DungeonRefusal.OutOfReach;
            if (!ChiefBeaten(d)) return DungeonRefusal.ChiefStanding;
            if (EranceRankOf(d) > 0) return DungeonRefusal.OtherMode;
            if (HeroicRun?.Dungeon == d.Id) return DungeonRefusal.AlreadyAwake;
            if (Fighting) return DungeonRefusal.InCombat;
            return DungeonRefusal.None;
        }

        /// <summary>
        /// Lance la course héroïque du donjon (chrono à zéro, règle de la semaine tirée maintenant) ; une course en cours ailleurs est abandonnée,
        /// les pièges désarmés du donjon se réarment. Elle vaut pour les sessions qui s'ouvrent ensuite (l'aventure rouvre aussitôt celle-ci).
        /// </summary>
        public DungeonRefusal StartHeroic()
        {
            DungeonRefusal refusal = CanStartHeroic();
            if (refusal != DungeonRefusal.None) return refusal;
            Dungeon d = Dungeon!;
            if (HeroicRun is SavedHeroicRun old)
                _queuedDungeon.Add(new DungeonNotice(DungeonNoticeKind.HeroicAbandoned, old.Dungeon, _dungeons!.DungeonOf(old.Dungeon)?.Name, 0, HeroicTicks));
            string week = HeroicWeekRule(d)!;
            _character = _character.WithHeroic(_character.Heroic.WithRun(new SavedHeroicRun(d.Id, week, 0)));
            _heroicTicks = 0;
            foreach (DungeonTrap t in _dungeons!.Traps.Where(t => d.Zones.Contains(t.Zone)))
            {
                _disarmed.Remove(t.Id);
                _disarmedAt.Remove(t.Id);
            }
            TrapsChanged();
            _queuedDungeon.Add(new DungeonNotice(DungeonNoticeKind.HeroicStarted, d.Id, d.Name));
            return DungeonRefusal.None;
        }

        /// <summary>Abandonne à la pierre la course en cours dans ce donjon (rien de gardé) ; rien ne change sinon.</summary>
        public DungeonRefusal AbandonHeroic()
        {
            if (!(Dungeon is Dungeon d) || d.Heroic is null || _dungeons?.Heroic is null || Definition?.Id != d.SealZone) return DungeonRefusal.Unknown;
            if (!(Standing() is GroundVector)) return DungeonRefusal.Unavailable;
            if (HeroicStoneInReach is null) return DungeonRefusal.OutOfReach;
            if (HeroicRun?.Dungeon != d.Id) return DungeonRefusal.AlreadyAwake;
            if (Fighting) return DungeonRefusal.InCombat;
            long ticks = HeroicTicks;
            _character = _character.WithHeroic(_character.Heroic.WithRun(null));
            _heroicTicks = 0;
            _queuedDungeon.Add(new DungeonNotice(DungeonNoticeKind.HeroicAbandoned, d.Id, d.Name, 0, ticks));
            return DungeonRefusal.None;
        }

        /// <summary>
        /// À chaque tick (après la défaite, avant les donjons) : le chrono avance d'un tick tant qu'une course dure et que le personnage est
        /// debout ; une défaite arrête la course.
        /// </summary>
        internal void StepHeroic(bool defeated)
        {
            if (!(HeroicRun is SavedHeroicRun run)) return;
            if (defeated)
            {
                long ticks = HeroicTicks;
                _character = _character.WithHeroic(_character.Heroic.WithRun(null));
                _heroicTicks = 0;
                _queuedDungeon.Add(new DungeonNotice(DungeonNoticeKind.HeroicLost, run.Dungeon, _dungeons?.DungeonOf(run.Dungeon)?.Name, 0, ticks));
                return;
            }
            if (!_defeated && checked(run.Ticks + _heroicTicks) < SavedHeroic.MaxTicks) _heroicTicks++;
        }

        /// <summary>
        /// Des chefs de la zone viennent de tomber, le personnage présent : en course héroïque dans ce donjon, chacun apprend son fait (sa pièce
        /// d'apparence, une fois) ; le dernier chef du donjon finit la course.
        /// </summary>
        private void HeroicChiefsDown(List<StoryEvent> story)
        {
            if (!HeroicHere || !(Definition is ZoneDefinition zone)) return;
            Dungeon d = Dungeon!;
            foreach (string chief in _chiefsDown)
                if (zone.Bosses.Any(b => b.Id == chief) && LearnDungeonFact(d.HeroicChiefFact(chief), story))
                    _queuedDungeon.Add(new DungeonNotice(DungeonNoticeKind.HeroicChief, d.Id, d.Name));
            if (zone.Id != d.ChiefZone || !_chiefsDown.Contains(d.Chief)) return;
            DungeonHeroic h = d.Heroic!;
            long ticks = Math.Max(1, HeroicTicks);
            HeroicTier tier = h.TierOf(Heroic.Milliseconds(ticks, Zone.Engine.TickMilliseconds));
            SavedHeroicRecord? old = _character.Heroic.RecordOf(d.Id);
            bool record = old is null || ticks < old.Best;
            _character = _character.WithHeroic(_character.Heroic.RoomFor(d.Id) ? _character.Heroic.WithFinished(d.Id, ticks) : _character.Heroic.WithRun(null));
            _heroicTicks = 0;
            LearnDungeonFact(d.HeroicFact, story);
            for (HeroicTier t = HeroicTier.Bronze; t <= tier; t++) LearnDungeonFact(d.HeroicTierFact(t), story);
            _collectionsDirty = true;
            _queuedDungeon.Add(new DungeonNotice(DungeonNoticeKind.HeroicWon, d.Id, d.Name, (int)tier, ticks, record));
        }

        /// <summary>Apprend un fait des donjons (gardé pour la sauvegarde sans histoire chargée) ; vrai s'il est nouveau.</summary>
        private bool LearnDungeonFact(string fact, List<StoryEvent> story)
        {
            if (Narrative != null) return Narrative.Learn(fact, story);
            if (_pendingFacts.Contains(fact) || _character.Story.Facts.Contains(fact)) return false;
            _pendingFacts.Add(fact);
            return true;
        }

        /// <summary>« Pièges réveillés » : le piège désarmé <paramref name="t"/> se réarme après le délai de la règle (compté dans cette session).</summary>
        private void Rearm(DungeonTrap t, HeroicRule rule)
        {
            long now = Zone.Engine.CurrentTick;
            if (!_disarmedAt.TryGetValue(t.Id, out long since)) _disarmedAt[t.Id] = since = now;   // désarmé avant cette session : compté d'ici
            long delay = checked(rule.RearmSeconds * 1000L) / Zone.Engine.TickMilliseconds;
            if (checked(now - since) < delay) return;
            _disarmed.Remove(t.Id);
            _disarmedAt.Remove(t.Id);
            TrapsChanged();
            _queuedDungeon.Add(new DungeonNotice(DungeonNoticeKind.TrapRearmed, t.Id, t.Name));
        }

        /// <summary>Le personnage à sauvegarder, le chrono de cette session ajouté à la course en cours (rien ne change dans la session).</summary>
        private SavedCharacter WithHeroicTicks(SavedCharacter character) =>
            character.Heroic.Run is SavedHeroicRun run && _heroicTicks > 0
                ? character.WithHeroic(character.Heroic.WithRun(run.WithTicks(checked(run.Ticks + _heroicTicks))))
                : character;

        // --- Apparences héroïques portées ------------------------------------------------------------------------------------------

        /// <summary>Les apparences héroïques portées (au plus une par pièce : arme, bouclier, cape).</summary>
        public IReadOnlyList<string> HeroicWorn => _character.Heroic.Worn;

        /// <summary>
        /// Porte (ou ôte) l'apparence héroïque <paramref name="look"/> : gagnée dans les collections, elle remplace celle de la même pièce.
        /// Affichage seulement : jamais de statistiques.
        /// </summary>
        public DungeonRefusal WearHeroicLook(string look, bool wear)
        {
            if (!(Heroic.PieceOf(look) is string piece)) return DungeonRefusal.Unknown;
            if (!wear)
            {
                if (!_character.Heroic.Worn.Contains(look)) return DungeonRefusal.None;
                _character = _character.WithHeroic(_character.Heroic.WithWorn(_character.Heroic.Worn.Where(l => l != look)));
                return DungeonRefusal.None;
            }
            if (!CollectionLooks.Contains(look)) return DungeonRefusal.NotEarned;
            var worn = _character.Heroic.Worn.Where(l => Heroic.PieceOf(l) != piece).ToList();
            worn.Add(look);
            _character = _character.WithHeroic(_character.Heroic.WithWorn(worn));
            return DungeonRefusal.None;
        }
    }
}
