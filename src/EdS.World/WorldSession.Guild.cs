using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Guild;
using EdS.Data.Story;
using EdS.Domain.Numerics;
using EdS.Domain.Space;

namespace EdS.World
{
    /// <summary>
    /// Sous-lot V1.7 : la Guilde des aventuriers dans la partie. On s'inscrit, on prend les contrats du jour et on commence une épreuve de
    /// promotion auprès de la maîtresse de guilde (à <see cref="Narrative.TalkRange"/> d'elle, dans sa pièce) ; on abandonne un contrat et on
    /// choisit son titre affiché partout. Chaque opération est atomique : un refus rend son motif (<see cref="GuildRefusal"/>) et ne change rien.
    /// La carte, ses contrats et ses points vivent dans l'histoire (<see cref="Narrative"/>), gardés dans la sauvegarde.
    /// </summary>
    public sealed partial class WorldSession
    {
        /// <summary>La Guilde des aventuriers de la partie, ou null (sans guilde, ou sans histoire).</summary>
        public GuildBook? Guild => Narrative?.Guild;

        /// <summary>Jour du monde (tableau des contrats).</summary>
        public long Day => Zone.Time.Day;

        /// <summary>Relecture de la PR #81 : jour du monde du tick qui vient d'être simulé (avant le premier tick : <see cref="Day"/>).</summary>
        public long SimulatedDay => Zone.ElapsedTicks > 0 ? Zone.Clock.At(checked(Zone.WorldTick - 1)).Day : Day;

        /// <summary>
        /// La maîtresse de guilde est à portée : guilde chargée, personnage présent et vivant dans la zone de la maîtresse, à
        /// <see cref="Narrative.TalkRange"/> d'elle.
        /// </summary>
        public GuildRefusal CanUseGuild()
        {
            if (!(Guild is GuildBook guild) || Narrative is null) return GuildRefusal.NoGuild;
            Npc npc = Narrative.Book.Npc(guild.Npc);
            if (!(((INarrativeWorld)this).PlayerPositionIn(NpcZone(npc)) is GroundVector p) || ZonePopulations.Beyond(p, Fixed.Zero, NpcPosition(npc), Fixed.Zero, Narrative.TalkRange))
                return GuildRefusal.TooFar;
            return GuildRefusal.None;
        }

        /// <summary>
        /// On s'adresse à la maîtresse de guilde (son tableau) : à portée, ses objectifs « parler à » sont remplis comme en lui parlant ; les
        /// livraisons (quêtes et contrats) se font par la réponse « Voici : … » de son dialogue (réponses du 31 octobre 2026) ; rend le refus de
        /// <see cref="CanUseGuild"/>.
        /// </summary>
        public GuildRefusal VisitGuild()
        {
            GuildRefusal open = CanUseGuild();
            if (open == GuildRefusal.None) Narrative!.Visit(Guild!.Npc);
            return open;
        }

        /// <summary>S'inscrit à la guilde (carte au rang G et son titre), auprès de la maîtresse.</summary>
        public GuildRefusal JoinGuild(out IReadOnlyList<StoryEvent> events) => AtDesk(n => n.Join, out events);

        /// <summary>Contrats du tableau du jour pour le rang du personnage (ceux du rang G pour qui n'est pas inscrit) ; vide sans guilde.</summary>
        public IReadOnlyList<GuildContract> Board() =>
            Guild is GuildBook guild ? GuildBoard.Of(guild, Math.Max(0, Narrative!.GuildRankIndex), Day, Narrative.RareOffered) : Array.Empty<GuildContract>();

        /// <summary>Refus qu'aurait la prise du contrat <paramref name="contract"/> maintenant (rien ne change).</summary>
        public GuildRefusal CanTakeContract(string contract)
        {
            GuildRefusal open = CanUseGuild();
            if (open != GuildRefusal.None) return open;
            // Relecture de la PR #81 : la même vérification, à blanc, que la prise (contrats pressés d'un jour passé, liste du jour, limites).
            return Narrative!.CanTakeContract(contract, Day);
        }

        /// <summary>Prend un contrat du tableau du jour, auprès de la maîtresse.</summary>
        public GuildRefusal TakeContract(string contract, out IReadOnlyList<StoryEvent> events)
        {
            long day = Day;
            return AtDesk(n => list => n.TakeContract(contract, day, list), out events);
        }

        /// <summary>Abandonne un contrat en cours (où que l'on soit) ; il ne se reprend pas avant le lendemain.</summary>
        public GuildRefusal AbandonContract(string contract, out IReadOnlyList<StoryEvent> events)
        {
            var list = new List<StoryEvent>();
            GuildRefusal refusal = Narrative is null ? GuildRefusal.NoGuild : Narrative.AbandonContract(contract, Day, list);
            events = list;
            return refusal;
        }

        /// <summary>Refus qu'aurait l'épreuve du rang suivant maintenant (à portée de la maîtresse, assez de points…) ; rien ne change.</summary>
        public GuildRefusal CanStartTrial()
        {
            GuildRefusal open = CanUseGuild();
            return open != GuildRefusal.None ? open : Narrative!.CanStartTrial();
        }

        /// <summary>Commence l'épreuve de promotion du rang suivant (sa quête), auprès de la maîtresse.</summary>
        public GuildRefusal StartTrial(out IReadOnlyList<StoryEvent> events) => AtDesk(n => n.StartTrial, out events);

        /// <summary>
        /// Choisit le titre affiché (un titre gagné), ou plus aucun (null), où que l'on soit. Titre actif (sauvegarde v26, décision de Damien
        /// du 16 novembre 2026, vers 14 h) : un seul titre affiché, choisi parmi les titres de la guilde et « As des Trois Feux »
        /// (<see cref="CardMatch.AceTitle"/>, pour un As, membre de la guilde ou non) ; en choisir un retire l'autre. Refusé sans rien changer
        /// (titre non gagné, pas de carte de guilde pour un titre de guilde).
        /// </summary>
        public GuildRefusal ShowTitle(string? title, out IReadOnlyList<StoryEvent> events)
        {
            var list = new List<StoryEvent>();
            events = list;
            EdS.Data.Saves.SavedCards? cards = _character.Cards;
            // V3.17 (sauvegarde v34) : un titre des collections gagné (hauts faits, bestiaire, trophées) s'affiche à la place des autres.
            if (IsCollectionTitle(title))
                return ShowCollectionTitle(title!, list) == CollectionRefusal.None ? GuildRefusal.None : GuildRefusal.UnknownTitle;
            if (title is null && _character.Collections.Shown != null)
            {
                HideCollectionTitle();
                list.Add(new StoryEvent(StoryEventKind.TitleShown, string.Empty));
                return GuildRefusal.None;
            }
            // Les 12 fêtes d'Orsédia (sauvegarde v27) : un titre de fête gagné s'affiche à la place des autres.
            if (title != null && EdS.Data.Feasts.FeastValidator.IsTitle(title))
                return ShowFeastTitle(title, list) == FeastRefusal.None ? GuildRefusal.None : GuildRefusal.UnknownTitle;
            if (title is null && _character.Feasts.Shown != null)
            {
                HideFeastTitle();
                list.Add(new StoryEvent(StoryEventKind.TitleShown, string.Empty));
                return GuildRefusal.None;
            }
            if (title == CardMatch.AceTitle)
            {
                if (cards is null || !cards.IsAce) return GuildRefusal.UnknownTitle;
                if (cards.Shown) return GuildRefusal.None;
                if (Narrative?.ShownTitle != null) Narrative.ShowTitle(null, new List<StoryEvent>());   // le titre de guilde s'efface sans annonce
                HideFeastTitle();
                HideCollectionTitle();
                _character = _character.WithCards(cards.WithShown(true));
                list.Add(new StoryEvent(StoryEventKind.TitleShown, title));
                return GuildRefusal.None;
            }
            if (title is null && cards != null && cards.Shown)
            {
                _character = _character.WithCards(cards.WithShown(false));
                list.Add(new StoryEvent(StoryEventKind.TitleShown, string.Empty));
                return GuildRefusal.None;
            }
            GuildRefusal refusal = Narrative is null ? GuildRefusal.NoGuild : Narrative.ShowTitle(title, list);
            if (refusal == GuildRefusal.None && title != null && cards != null && cards.Shown) _character = _character.WithCards(cards.WithShown(false));
            if (refusal == GuildRefusal.None && title != null)
            {
                HideFeastTitle();
                HideCollectionTitle();
            }
            return refusal;
        }

        bool INarrativeWorld.OtherTitleShown => _character.Cards?.Shown == true || _character.Feasts.Shown != null || _character.Collections.Shown != null;

        /// <summary>Titre actif : identifiant du titre affiché sous le nom (« As des Trois Feux » ou un titre de la guilde), ou null.</summary>
        public string? ActiveTitle => _character.Collections.Shown ?? (_character.Cards?.Shown == true ? CardMatch.AceTitle : ShownFeastTitle ?? Narrative?.ShownTitle);

        /// <summary>
        /// Rang de la guilde requis pour passer la porte <paramref name="door"/> de la zone en cours (« accès à des lieux ») et que le personnage
        /// n'a pas, ou null (porte libre, ou rang atteint).
        /// </summary>
        public string? DoorNeedsRank(string door)
        {
            if (Definition is null || !(Guild is GuildBook guild) || !(guild.GateOf(Definition.Id, door) is string rank)) return null;
            return HasRank(rank) ? null : rank;
        }

        private GuildRefusal AtDesk(Func<Narrative, Func<List<StoryEvent>, GuildRefusal>> operation, out IReadOnlyList<StoryEvent> events)
        {
            var list = new List<StoryEvent>();
            events = list;
            GuildRefusal open = CanUseGuild();
            if (open != GuildRefusal.None) return open;
            return operation(Narrative!)(list);
        }
    }
}
