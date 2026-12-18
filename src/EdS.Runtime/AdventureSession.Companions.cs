using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EdS.Data.Allies;
using EdS.Domain.Space;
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

    /// <summary>
    /// V3.23.1 : un compagnon de la troupe qui attend au point de repli du boss du monde engagé (un seul combat à la fois : les autres
    /// attendent). Affichage seulement : il ne reçoit aucun ordre (il n'est pas un combattant), il ne figure pas dans <c>Companions()</c>.
    /// </summary>
    public sealed class WaitingCompanion
    {
        /// <summary>Identifiant de la troupe (« companion.hadrien »).</summary>
        public string Id { get; }

        /// <summary>Identifiant de combattant (« hadrien ») : le même modèle qu'au combat (<c>StyleRules.ForCombatant</c>).</summary>
        public string CombatantId { get; }

        public string Name { get; }

        /// <summary>Ligne du panneau : « Nom — attend au point de repli » (texte des données).</summary>
        public string Line { get; }

        /// <summary>Point de repli (mètres, plan du sol).</summary>
        public double X { get; }

        public double Z { get; }

        internal WaitingCompanion(string id, string name, string line, double x, double z)
        {
            Id = id;
            CombatantId = CompanionRules.CombatantId(id);
            Name = name;
            Line = line;
            X = x;
            Z = z;
        }
    }

    /// <summary>V3.23.1 : les compagnons qui attendent au point de repli, tels que Unity les montre (règle pure, sans état).</summary>
    public static class WaitingCompanions
    {
        /// <summary>
        /// Un <see cref="WaitingCompanion"/> par identifiant connu du catalogue, dans l'ordre de <paramref name="ids"/> (un inconnu est
        /// ignoré), tous posés au point de repli <paramref name="fallback"/> ; <paramref name="lineFormat"/> : « {0} — attend au point de repli ».
        /// </summary>
        public static IReadOnlyList<WaitingCompanion> Build(CompanionCatalog catalog, IReadOnlyList<string> ids, GroundVector fallback, string lineFormat)
        {
            if (catalog is null) throw new ArgumentNullException(nameof(catalog));
            if (ids is null) throw new ArgumentNullException(nameof(ids));
            var list = new List<WaitingCompanion>(ids.Count);
            foreach (string id in ids)
            {
                CompanionSheet? sheet = catalog.Companions.FirstOrDefault(c => c.Id == id);
                if (sheet is null) continue;
                list.Add(new WaitingCompanion(id, sheet.Name, string.Format(CultureInfo.InvariantCulture, lineFormat, sheet.Name), fallback.X.Raw / 10000.0, fallback.Z.Raw / 10000.0));
            }
            return list;
        }
    }

    public sealed partial class AdventureSession
    {
        private CompanionCatalog? _companionCatalog;

        /// <summary>V3.23.1 : lignes du panneau au plus (le panneau a la place de deux ; la liste <see cref="CompanionsWaiting"/>, elle, est entière).</summary>
        public const int MaxWaitingLines = 2;

        private static readonly IReadOnlyList<WaitingCompanion> NoWaiting = Array.Empty<WaitingCompanion>();
        private (WorldSession? World, string Key, IReadOnlyList<WaitingCompanion> List, string? Text) _waiting = (null, "", NoWaiting, null);

        /// <summary>
        /// V3.23.1 (décision de Damien du 14 décembre 2026) : les compagnons qui attendent au point de repli pendant le combat contre le
        /// Grand Solitaire (<see cref="WorldSession.CompanionsAtFallback"/> posés à <see cref="WorldSession.CompanionFallback"/>), dans
        /// l'ordre de la troupe ; vide hors de ce combat. La liste n'est refaite que si ce que dit le monde change (aucune allocation par image).
        /// </summary>
        public IReadOnlyList<WaitingCompanion> CompanionsWaiting()
        {
            IReadOnlyList<string> ids = World.CompanionsAtFallback;
            GroundVector? at = World.CompanionFallback;
            if (ids.Count == 0 || at is null || _companionCatalog is null)
            {
                if (_waiting.List.Count != 0 || _waiting.Key.Length != 0) _waiting = (World, "", NoWaiting, null);
                return NoWaiting;
            }
            GroundVector p = at.Value;
            bool same = ReferenceEquals(_waiting.World, World) && _waiting.List.Count == ids.Count && _waiting.Key.Length != 0
                && _waiting.List[0].X == p.X.Raw / 10000.0 && _waiting.List[0].Z == p.Z.Raw / 10000.0;
            for (int i = 0; same && i < ids.Count; i++) same = _waiting.List[i].Id == ids[i];
            if (same) return _waiting.List;
            IReadOnlyList<WaitingCompanion> list = WaitingCompanions.Build(_companionCatalog, ids, p, Text("text.ui.v323.companion.waiting"));
            _waiting = (World, list.Count == 0 ? "" : string.Join("|", list.Select(w => w.Id)), list, list.Count == 0 ? null : string.Join("\n", list.Take(MaxWaitingLines).Select(w => w.Line)));
            return list;
        }

        /// <summary>V3.23.1 : les lignes grisées du panneau des compagnons (« Nom — attend au point de repli », une par ligne), ou null.</summary>
        public string? CompanionsWaitingText
        {
            get
            {
                CompanionsWaiting();
                return _waiting.Text;
            }
        }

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
                    World.GuildMercenaries().Select(m => new MercenaryOffer(m.Sheet, m.Refusal, m.Refusal is null ? null : RefusalText(m.Refusal))).ToList());
            return _mercenaries.Offers;
        }

        private (WorldSession? World, long Tick, long Money, EdS.Data.Saves.SavedCompanions? Troop, IReadOnlyList<MercenaryOffer> Offers) _mercenaries =
            (null, -1, 0, null, Array.Empty<MercenaryOffer>());

        /// <summary>
        /// V3.23 : engager le mercenaire <paramref name="id"/> (sa paie est retirée) ; faux, avec un message, s'il est refusé. V3.23.21 : le
        /// message (accord ou refus) est aussi gardé dans <see cref="MercenaryNote"/>, que le tableau de la Guilde montre (les annonces du
        /// HUD passent sous les écrans ouverts).
        /// </summary>
        public bool HireMercenary(string id)
        {
            string? refusal = World.HireMercenary(id);
            CompanionSheet? sheet = _companionCatalog?.Companions.FirstOrDefault(c => c.Id == id);
            if (refusal != null)
            {
                MercenaryNote = RefusalText(refusal);
                SayText(MercenaryNote);
                return false;
            }
            _dirty = true;
            MercenaryNote = string.Format(CultureInfo.InvariantCulture, Text("text.ui.v323.companion.hired"), sheet?.Name ?? id,
                (sheet?.Recruit.Price ?? 0).ToString(CultureInfo.InvariantCulture));
            SayText(MercenaryNote);
            return true;
        }

        /// <summary>V3.23 : renvoyer le mercenaire <paramref name="id"/> ; faux, avec un message, s'il est refusé (V3.23.21 : gardé dans <see cref="MercenaryNote"/>).</summary>
        public bool DismissMercenary(string id)
        {
            string? refusal = World.DismissMercenary(id);
            CompanionSheet? sheet = _companionCatalog?.Companions.FirstOrDefault(c => c.Id == id);
            if (refusal != null)
            {
                MercenaryNote = RefusalText(refusal);
                SayText(MercenaryNote);
                return false;
            }
            _dirty = true;
            MercenaryNote = string.Format(CultureInfo.InvariantCulture, Text("text.ui.v323.companion.dismissed"), sheet?.Name ?? id);
            SayText(MercenaryNote);
            return true;
        }

        /// <summary>V3.23.21 : ce qu'a donné le dernier « Engager » ou « Renvoyer » (accord ou motif du refus), ou null.</summary>
        public string? MercenaryNote { get; private set; }

        /// <summary>
        /// V3.23.21 : texte d'un refus des compagnons ; « places prises » nomme les compagnons qui les tiennent (« Tes places de compagnon
        /// sont prises (Gaspard, Cendre) : … »).
        /// </summary>
        public string RefusalText(string reason)
        {
            if (reason != WorldSession.NoFreeSlot) return Text(RefusalKey(reason));
            IReadOnlyList<CompanionSheet?> active = World.Companions.Active.Select(a => _companionCatalog?.Companions.FirstOrDefault(c => c.Id == a)).ToList();
            IEnumerable<string> names = World.Companions.Active.Select((a, i) => active[i]?.Name ?? a);
            // Relecture indépendante de la PR #393 : « renvoie d'abord un mercenaire » seulement si un mercenaire actif peut l'être.
            string text = Text(NoFreeSlotKey(active.Any(c => c?.Kind == CompanionKind.Mercenary)));
            return string.Format(CultureInfo.InvariantCulture, text, string.Join(", ", names));
        }

        /// <summary>
        /// V3.23.21 (relecture indépendante de la PR #393) : texte du refus « places prises » : avec un mercenaire actif (qu'on peut renvoyer),
        /// il propose de le renvoyer ; sans (héros et bêtes ne se renvoient pas), il dit seulement qu'aucune place n'est libre.
        /// </summary>
        public static string NoFreeSlotKey(bool mercenaryActive) =>
            mercenaryActive ? "text.ui.v323.companion.refused.no_free_slot" : "text.ui.v323.companion.refused.no_free_slot_no_mercenary";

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
            // Lue à chaque image (disposition et panneau) : faite une fois par tick de la session.
            long tick = World.Zone.Engine.CurrentTick;
            if (!ReferenceEquals(_waitingNote.World, World) || _waitingNote.Tick != tick || _waitingNote.Troop != World.Companions)
                _waitingNote = (World, tick, World.Companions, BuildCompanionWaitingNote());
            return _waitingNote.Text;
        }

        private (WorldSession? World, long Tick, EdS.Data.Saves.SavedCompanions? Troop, string? Text) _waitingNote = (null, -1, null, null);

        private string? BuildCompanionWaitingNote()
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
