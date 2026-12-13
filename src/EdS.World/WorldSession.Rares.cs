using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Guild;
using EdS.Data.Rares;
using EdS.Data.Zones;

namespace EdS.World
{
    /// <summary>
    /// V3.22 : les créatures rares nommées dans une session, d'après leur catalogue (<see cref="UseRares"/>). Une rare nommée est une population
    /// marquée <c>rare</c> (zones en schéma 19) : absente au début d'une session, elle vient après son signe quand on la veut, comme une rare
    /// de la nuit. On la veut quand ses conditions tiennent (moment, temps, saison, faits, niveau) et que l'occasion du jour la tire (chance,
    /// <see cref="RareRules.Rolls"/>), ou, dans ses conditions, à coup sûr quand un avis de chasse de la guilde (ou une quête) en cours la
    /// demande ; vaincue, elle ne revient pas avant l'occasion suivante. Sa première victoire par le personnage apprend son fait. Aucun état
    /// propre à sauvegarder : la première victoire est gardée par la guilde (<c>story.hunted</c>) et par le fait ; l'occasion par le registre.
    /// </summary>
    public sealed partial class WorldSession
    {
        private RaresBook? _rares;
        private readonly List<RareNotice> _queuedRares = new List<RareNotice>();
        private static readonly IReadOnlyList<RareNotice> NoRareNotices = new RareNotice[0];

        /// <summary>V3.22 : le catalogue des rares nommées (null : aucun ; seule une quête ou un contrat les fait venir).</summary>
        public void UseRares(RaresBook? book)
        {
            _rares = book;
            if (Narrative != null) Narrative.RareOffered = book is null ? null : (Func<GuildContract, bool>)RareSignaled;
        }

        public RaresBook? RaresBook => _rares;

        /// <summary>V3.22 : annonces nées pendant le dernier tick (victoires sur une rare), publiées au tick suivant.</summary>
        public IReadOnlyList<RareNotice> RareNotices { get; private set; } = NoRareNotices;

        private void StepRares()
        {
            if (_queuedRares.Count == 0) { RareNotices = NoRareNotices; return; }
            RareNotices = _queuedRares.ToArray();
            _queuedRares.Clear();
        }

        /// <summary>La rare nommée de la population <paramref name="creature"/> de cette zone, ou null.</summary>
        public NamedRare? RareOf(string creature) => _rares != null && Definition is ZoneDefinition zone ? _rares.Of(zone.Id, creature) : null;

        /// <summary>Le personnage remplit la condition de la rare <paramref name="rare"/> (faits connus, niveau).</summary>
        public bool RareUnlocked(NamedRare rare) => RareRules.Unlocked((rare ?? throw new ArgumentNullException(nameof(rare))).When, KnowsRareFact, Level);

        /// <summary>A-t-il déjà vaincu la rare <paramref name="rare"/> (son fait est appris) ?</summary>
        public bool RareSlain(NamedRare rare) => KnowsRareFact((rare ?? throw new ArgumentNullException(nameof(rare))).Fact);

        private bool KnowsRareFact(string fact) => Narrative?.Knows(fact) ?? (_character.Story.Facts.Contains(fact) || _pendingFacts.Contains(fact));

        /// <summary>
        /// Avis de chasse au tableau : la rare qu'il vise peut venir en cette saison et le personnage en remplit la condition (un avis sur une
        /// rare d'hiver n'est affiché qu'en hiver). Un contrat sans rare au catalogue n'est pas affiché.
        /// </summary>
        private bool RareSignaled(GuildContract contract)
        {
            if (!(_rares?.ByContract(contract.Id) is NamedRare rare)) return false;
            return RareRules.InSeason(rare.When, SeasonIndex) && RareUnlocked(rare);
        }

        /// <summary>
        /// La rare nommée <paramref name="population"/> est-elle voulue dans la zone au tick <paramref name="tick"/> de la session ? Hors de ses
        /// conditions, jamais (même demandée) ; dans ses conditions, demandée par un avis de chasse ou une quête en cours (elle, précisément) :
        /// oui ; sinon, si l'occasion la tire et qu'elle n'y a pas encore été vaincue. Sans catalogue (ou hors catalogue) : seulement demandée.
        /// </summary>
        private bool RareWanted(Population population, long tick)
        {
            bool demanded = Narrative?.Hunts(population.Creature, string.Empty) == true;
            if (!(RareOf(population.Creature) is NamedRare rare)) return demanded;
            WorldTime time = Zone.Clock.At(checked(Zone.StartWorldTick + tick));
            if (!RareRules.Moment(rare.When, time.Phase, WeatherKindAt(time), SeasonIndex, Definition!.Sheltered) || !RareUnlocked(rare)) return false;
            long occasion = RareRules.Occasion(time);
            // Relecture indépendante de la PR #372 : une seule venue par occasion, avis de chasse ou non (vaincue, sa clé est au registre) ;
            // et aucune venue quand le registre ne pourrait plus garder la clé de l'occasion (sinon elle reviendrait à volonté).
            if (Registered(RareRules.Key(Zone.Id, occasion, population.Creature))) return false;
            if (RegistryRoom - 1 < DeathReserve) return false;
            if (demanded) return true;
            return RareRules.Rolls(Zone.Id, occasion, rare);
        }

        /// <summary>V3.22 : la rare vaincue (par qui que ce soit) garde la clé de son occasion : elle ne revient pas avant la suivante.</summary>
        private void RareFell(Population population, long worldTick)
        {
            if (!(RareOf(population.Creature) is NamedRare)) return;
            string key = RareRules.Key(Zone.Id, RareRules.Occasion(Zone.Clock.At(worldTick)), population.Creature);
            if (!Registered(key) && RegistryRoom - 1 >= DeathReserve) Zone.Consume(key);
        }

        /// <summary>V3.22 : victoire du personnage sur une population : la première sur une rare nommée apprend son fait.</summary>
        private void RareDefeated(string creature)
        {
            if (!(RareOf(creature) is NamedRare rare)) return;
            bool first = !KnowsRareFact(rare.Fact);
            if (first)
            {
                if (Narrative != null) Narrative.LearnQueued(rare.Fact);
                else _pendingFacts.Add(rare.Fact);
            }
            _queuedRares.Add(new RareNotice(first ? RareNoticeKind.FirstVictory : RareNoticeKind.Victory, rare.Id));
        }

        /// <summary>Rares nommées du catalogue dont le fait est appris (grandeur des hauts faits, carnet).</summary>
        public int RaresSlain()
        {
            if (!(_rares is RaresBook book)) return 0;
            int n = 0;
            foreach (NamedRare r in book.Rares) if (KnowsRareFact(r.Fact)) n++;
            return n;
        }
    }
}
