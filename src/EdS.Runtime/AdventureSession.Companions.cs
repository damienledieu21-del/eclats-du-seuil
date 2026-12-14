using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EdS.Data.Allies;
using EdS.World;

namespace EdS.Runtime
{
    /// <summary>V3.23 : un mercenaire de la Guilde tel que le tableau le montre (nom, rôle, prix, rang demandé, motif d'un refus).</summary>
    public sealed class MercenaryOffer
    {
        public string Id { get; }
        public string Name { get; }
        public string Role { get; }
        public string Summary { get; }
        public long Price { get; }
        public string Rank { get; }

        /// <summary>Texte du refus (déjà engagé, rang trop bas, bourse trop maigre), null : on peut l'engager.</summary>
        public string? Refusal { get; }

        /// <summary>Il est dans la troupe (on peut le renvoyer).</summary>
        public bool Hired { get; }

        internal MercenaryOffer(CompanionSheet s, string? refusal, string? refusalText)
        {
            Id = s.Id;
            Name = s.Name;
            Role = s.Role;
            Summary = s.Summary;
            Price = s.Recruit.Price;
            Rank = (s.Recruit.GuildRank ?? "").ToUpperInvariant();
            Hired = refusal == "alreadyRecruited";
            Refusal = refusalText;
        }
    }

    public sealed partial class AdventureSession
    {
        private CompanionCatalog? _companionCatalog;

        /// <summary>V3.23 : le catalogue des compagnons (null : données d'essai réduites, aucun compagnon ne combat).</summary>
        public CompanionCatalog? Companions => _companionCatalog;

        private void UseCompanionCatalog(CompanionCatalog catalog)
        {
            _companionCatalog = catalog;
            World?.UseCompanions(catalog);
        }

        /// <summary>V3.23 (chantier 29) : les mercenaires du tableau de la Guilde, dans l'ordre des données.</summary>
        public IReadOnlyList<MercenaryOffer> Mercenaries()
        {
            // Relecture indépendante de la PR #370 : lue à chaque image du tableau ; gardée pour le tick (et refaite après un engagement).
            long tick = World.Zone.Engine.CurrentTick;
            if (!ReferenceEquals(_mercenaries.World, World) || _mercenaries.Tick != tick || _mercenaries.Money != World.Money || _mercenaries.Troop != World.Companions)
                _mercenaries = (World, tick, World.Money, World.Companions,
                    World.GuildMercenaries().Select(m => new MercenaryOffer(m.Sheet, m.Refusal, m.Refusal is null ? null : Text(RefusalKey(m.Refusal)))).ToList());
            return _mercenaries.Offers;
        }

        private (WorldSession? World, long Tick, long Money, EdS.Data.Saves.SavedCompanions? Troop, IReadOnlyList<MercenaryOffer> Offers) _mercenaries =
            (null, -1, 0, null, Array.Empty<MercenaryOffer>());

        /// <summary>V3.23 : engager le mercenaire <paramref name="id"/> (sa paie est retirée) ; faux, avec un message, s'il est refusé.</summary>
        public bool HireMercenary(string id)
        {
            string? refusal = World.HireMercenary(id);
            CompanionSheet? sheet = _companionCatalog?.Companions.FirstOrDefault(c => c.Id == id);
            if (refusal != null)
            {
                Say(RefusalKey(refusal));
                return false;
            }
            _dirty = true;
            Say("text.ui.v323.companion.hired", sheet?.Name ?? id, (sheet?.Recruit.Price ?? 0).ToString(CultureInfo.InvariantCulture));
            return true;
        }

        /// <summary>V3.23 : renvoyer le mercenaire <paramref name="id"/> ; faux, avec un message, s'il est refusé.</summary>
        public bool DismissMercenary(string id)
        {
            string? refusal = World.DismissMercenary(id);
            CompanionSheet? sheet = _companionCatalog?.Companions.FirstOrDefault(c => c.Id == id);
            if (refusal != null)
            {
                Say(RefusalKey(refusal));
                return false;
            }
            _dirty = true;
            Say("text.ui.v323.companion.dismissed", sheet?.Name ?? id);
            return true;
        }

        /// <summary>V3.23 : clé du texte d'un refus des règles des compagnons (« guildRankTooLow » → « …refused.guild_rank_too_low »).</summary>
        public static string RefusalKey(string reason)
        {
            var b = new System.Text.StringBuilder("text.ui.v323.companion.refused.");
            foreach (char c in reason ?? "")
                if (char.IsUpper(c)) b.Append('_').Append(char.ToLowerInvariant(c));
                else b.Append(c);
            return b.ToString();
        }

        /// <summary>V3.23 : nom affiché du compagnon dont l'identifiant de combattant est <paramref name="combatant"/> (« aveline »), ou null.</summary>
        public string? CompanionName(string combatant) =>
            World.CompanionOfCombatant(combatant) is string id ? _companionCatalog?.Companions.FirstOrDefault(c => c.Id == id)?.Name : null;

        /// <summary>
        /// V3.23.3 : note du panneau des compagnons pour le premier compagnon actif et debout qui n'est pas là (dans l'ordre de la troupe) et
        /// qui ne trouve pas de place ou dont l'arrivée a été refusée (« Cendre cherche une place près de toi »), ou qui y a renoncé dans ce
        /// lieu (« Cendre ne peut pas venir ici ») ; null sinon.
        /// </summary>
        public string? CompanionWaitingNote()
        {
            if (_companionCatalog is null) return null;
            foreach (string id in World.Companions.Active)
            {
                EdS.World.CompanionArrival state = World.CompanionArrivalOf(id);
                if (state == EdS.World.CompanionArrival.Ready || World.CompanionsHere.Any(c => World.CompanionOfCombatant(c) == id)) continue;
                string name = _companionCatalog.Companions.FirstOrDefault(c => c.Id == id)?.Name ?? id;
                return string.Format(CultureInfo.InvariantCulture,
                    Text(state == EdS.World.CompanionArrival.GaveUp ? "text.ui.v3233.companion.stranded_short" : "text.ui.v3233.companion.waiting"), name);
            }
            return null;
        }

        /// <summary>V3.23 : genre du compagnon (héros, mercenaire, bête) dont l'identifiant de combattant est <paramref name="combatant"/>, ou null.</summary>
        public CompanionKind? CompanionKindOf(string combatant) =>
            World.CompanionOfCombatant(combatant) is string id ? _companionCatalog?.Companions.FirstOrDefault(c => c.Id == id)?.Kind : null;
    }
}
