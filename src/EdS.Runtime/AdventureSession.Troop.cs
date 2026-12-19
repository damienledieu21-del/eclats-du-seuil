using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EdS.Data.Allies;
using EdS.Data.Saves;
using EdS.World;

namespace EdS.Runtime
{
    /// <summary>V3.23.22 : état d'un compagnon de la troupe tel que l'écran « Troupe » le montre.</summary>
    public enum TroopState
    {
        /// <summary>Il suit le héros (il tient une place).</summary>
        Follows = 0,

        /// <summary>Il attend (dans la troupe, sans place).</summary>
        Waits = 1,

        /// <summary>À terre, hors combat jusqu'à la prochaine halte au feu de camp (qu'il tienne une place ou non).</summary>
        Down = 2,
    }

    /// <summary>V3.23.22 : une ligne de l'écran « Troupe » : un compagnon recruté (héros, bête) ou un mercenaire engagé.</summary>
    public sealed class TroopMember
    {
        /// <summary>Identifiant de la troupe (« companion.gaspard »).</summary>
        public string Id { get; }

        public string Name { get; }

        /// <summary>Genre et rôle : « Héros · contrôle de passage ».</summary>
        public string Kind { get; }

        /// <summary>Description du catalogue (deux lignes au plus dans sa carte).</summary>
        public string Summary { get; }

        public TroopState State { get; }

        /// <summary>Il tient une place (actif dans la troupe), à terre ou non.</summary>
        public bool Following { get; }

        /// <summary>« Te suit », « Attend », « À terre jusqu'à la halte ».</summary>
        public string StateText { get; }

        /// <summary>Libellé du bouton : « Attendre » s'il tient une place, « Suivre » sinon.</summary>
        public string Action { get; }

        /// <summary>Le bouton agit (sinon grisé, avec <see cref="Refusal"/>).</summary>
        public bool CanAct => Refusal is null;

        /// <summary>Pourquoi le bouton est grisé (places prises, à terre, combat en cours), ou null.</summary>
        public string? Refusal { get; }

        internal TroopMember(string id, string name, string kind, string summary, TroopState state, bool following, string stateText, string action, string? refusal)
        {
            Id = id;
            Name = name;
            Kind = kind;
            Summary = summary;
            State = state;
            Following = following;
            StateText = stateText;
            Action = action;
            Refusal = refusal;
        }
    }

    /// <summary>
    /// V3.23.22 (décision de Damien du 19 décembre 2026, 0 h 45) : les lignes de l'écran « Troupe », règle pure sans état : un
    /// <see cref="TroopMember"/> par compagnon recruté. Les refus prévus sont ceux de <see cref="CompanionRules.Follow"/> et
    /// <see cref="CompanionRules.Wait"/>, plus le combat en cours (<see cref="WorldSession.TroopInCombat"/>).
    /// <para>V3.23.23 (essai en jeu du 19 décembre 2026, 11 h 10 : « Attendre » sur Gaspard retriait la liste, ceux qui suivent d'abord, et le
    /// « Suivre » visé sur Aveline Dorne, deux secondes plus tard, touchait Brisecanne passée à sa ligne) : l'ordre des lignes ne dépend plus
    /// de qui suit, attend ou est à terre, ni du combat : c'est celui de la troupe sauvegardée (<see cref="SavedCompanions.Recruited"/>,
    /// rangée par identifiant), qui ne change qu'en recrutant ou en renvoyant quelqu'un. Un clic touche toujours la ligne visée. La place
    /// de ceux qui suivent (qui combat seul le Grand Solitaire) se lit dans leur état : « Te suit · place 1 ».</para>
    /// </summary>
    public static class TroopRoster
    {
        public static IReadOnlyList<TroopMember> Build(CompanionCatalog catalog, SavedCompanions roster, bool inCombat, Func<string, string> text)
        {
            if (catalog is null) throw new ArgumentNullException(nameof(catalog));
            if (roster is null) throw new ArgumentNullException(nameof(roster));
            if (text is null) throw new ArgumentNullException(nameof(text));
            var list = new List<TroopMember>(roster.Recruited.Count);
            bool full = roster.Active.Count >= roster.Slots;
            foreach (SavedCompanion c in roster.Recruited)   // V3.23.23 : ordre stable, quoi qu'il arrive à l'écran
            {
                CompanionSheet? sheet = catalog.Companions.FirstOrDefault(s => s.Id == c.Id);
                string name = sheet?.Name ?? c.Id;
                string kind = sheet is null ? "" : string.Format(CultureInfo.InvariantCulture, text("text.ui.v32322.troop.kind"),
                    text(KindKey(sheet.Kind)), sheet.Role);
                bool following = roster.Active.Contains(c.Id);
                TroopState state = c.Down ? TroopState.Down : following ? TroopState.Follows : TroopState.Waits;
                string stateText = state == TroopState.Follows && roster.Slots > 1
                    ? string.Format(CultureInfo.InvariantCulture, text("text.ui.v32323.troop.follows_slot"), SlotOf(roster, c.Id))
                    : text(state == TroopState.Down ? "text.ui.v32322.troop.down" : following ? "text.ui.v32322.troop.follows" : "text.ui.v32322.troop.waits");
                string? refusal = inCombat ? text(AdventureSession.RefusalKey(WorldSession.TroopInCombat))
                    : following ? null
                    : c.Down ? text(AdventureSession.RefusalKey(CompanionRules.CompanionDown))
                    : full ? text("text.ui.v32322.troop.no_free_slot")
                    : null;
                list.Add(new TroopMember(c.Id, name, kind, sheet?.Summary ?? "", state, following, stateText,
                    text(following ? "text.ui.v32322.troop.wait" : "text.ui.v32322.troop.follow"), refusal));
            }
            return list;
        }

        /// <summary>V3.23.23 : place (1, 2) de <paramref name="id"/> parmi ceux qui suivent, ou 0 s'il attend.</summary>
        public static int SlotOf(SavedCompanions roster, string id)
        {
            if (roster is null) throw new ArgumentNullException(nameof(roster));
            for (int i = 0; i < roster.Active.Count; i++)
                if (roster.Active[i] == id) return i + 1;
            return 0;
        }

        /// <summary>Clé du genre d'un compagnon : héros, mercenaire, bête.</summary>
        public static string KindKey(CompanionKind kind) =>
            kind == CompanionKind.Hero ? "text.ui.v32322.troop.hero" : kind == CompanionKind.Mercenary ? "text.ui.v32322.troop.mercenary" : "text.ui.v32322.troop.beast";
    }

    public sealed partial class AdventureSession
    {
        private (WorldSession? World, SavedCompanions? Troop, bool InCombat, CompanionCatalog? Catalog, EdS.Data.Story.TextCatalog? Texts, IReadOnlyList<TroopMember> List) _troop =
            (null, null, false, null, null, Array.Empty<TroopMember>());

        /// <summary>
        /// V3.23.22 : les lignes de l'écran « Troupe » (compagnons recrutés et mercenaires engagés, état, bouton). Lue à chaque image de
        /// l'écran : refaite seulement quand la troupe, le combat, le catalogue ou les textes changent (aucune liste neuve par image). Vide
        /// sans catalogue.
        /// </summary>
        public IReadOnlyList<TroopMember> Troop()
        {
            if (_companionCatalog is null) return Array.Empty<TroopMember>();
            bool fight = World.InCombat;
            // Relecture indépendante de la PR #394 : refaite aussi quand le catalogue des compagnons ou celui des textes (langue) change.
            if (!ReferenceEquals(_troop.World, World) || !ReferenceEquals(_troop.Troop, World.Companions) || _troop.InCombat != fight
                || !ReferenceEquals(_troop.Catalog, _companionCatalog) || !ReferenceEquals(_troop.Texts, Texts))
                _troop = (World, World.Companions, fight, _companionCatalog, Texts, TroopRoster.Build(_companionCatalog, World.Companions, fight, Text));
            return _troop.List;
        }

        /// <summary>V3.23.22 : places de la troupe : « Places : 2/2 » (prises sur ouvertes).</summary>
        public string TroopSlotsText => string.Format(CultureInfo.InvariantCulture, Text("text.ui.v32322.troop.slots"),
            World.Companions.Active.Count, World.Companions.Slots);

        /// <summary>V3.23.22 : ce qu'a donné le dernier « Suivre » ou « Attendre » (accord ou motif du refus), ou null.</summary>
        public string? TroopNote { get; private set; }

        /// <summary>V3.23.22 : le compagnon <paramref name="id"/> suit le héros ; faux, avec un message, s'il est refusé (rien ne change alors).</summary>
        public bool FollowCompanion(string id) => TroopChange(id, World.FollowCompanion(id), "text.ui.v32322.troop.followed");

        /// <summary>V3.23.22 : le compagnon <paramref name="id"/> attend (sa place se libère) ; faux, avec un message, s'il est refusé.</summary>
        public bool WaitCompanion(string id) => TroopChange(id, World.WaitCompanion(id), "text.ui.v32322.troop.waited");

        private bool TroopChange(string id, string? refusal, string done)
        {
            CompanionSheet? sheet = _companionCatalog?.Companions.FirstOrDefault(c => c.Id == id);
            if (refusal != null)
            {
                TroopNote = refusal == WorldSession.NoFreeSlot ? Text("text.ui.v32322.troop.no_free_slot") : Text(RefusalKey(refusal));
                SayText(TroopNote);
                return false;
            }
            _dirty = true;
            TroopNote = string.Format(CultureInfo.InvariantCulture, Text(done), sheet?.Name ?? id);
            SayText(TroopNote);
            return true;
        }
    }
}
