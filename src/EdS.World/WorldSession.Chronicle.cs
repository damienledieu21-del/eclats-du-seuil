using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Chronicle;
using EdS.Data.Saves;
using EdS.Domain.Space;
using EdS.Simulation.Engine;

namespace EdS.World
{
    /// <summary>
    /// V3.24.2 (sauvegarde v43, décision de Damien du 19 décembre 2026) : la chronique du Bourg en jeu. À chaque tick où l'histoire ou le nombre de hauts faits a changé
    /// (après les quêtes et les collections), les exploits réglés sont écrits avec le jour du monde (<see cref="ChronicleRules.Write"/>) ; au
    /// premier tick d'une partie dont la chronique n'est pas tenue (partie d'avant la V3.24.2), elle est rebâtie, sans jours. Rien ne bloque :
    /// la chronique ne fait que lire les faits, les quêtes et les hauts faits.
    /// </summary>
    public sealed partial class WorldSession
    {
        private ChronicleBook? _chronicle;
        private long _chronicleRevision = -1;
        private int _chronicleExploits = -1;   // un haut fait obtenu ne change pas l'histoire : relu quand leur nombre change
        private readonly List<ChronicleEntry> _chronicleWritten = new List<ChronicleEntry>();

        /// <summary>Le catalogue de la chronique en jeu, ou null.</summary>
        public ChronicleBook? ChronicleBook => _chronicle;

        /// <summary>La chronique du personnage.</summary>
        public SavedChronicle ChronicleState => _character.Chronicle;

        /// <summary>Met le catalogue de la chronique en jeu (null : aucun). La chronique est mise à jour au prochain tick.</summary>
        public void UseChronicle(ChronicleBook? book)
        {
            _chronicle = book;
            _chronicleRevision = -1;
            _chronicleExploits = -1;
        }

        /// <summary>Entrées écrites depuis le dernier appel, dans l'ordre ; la file est vidée (rebâties sans jour : jamais annoncées).</summary>
        public IReadOnlyList<ChronicleEntry> DrainChronicleEntries()
        {
            if (_chronicleWritten.Count == 0) return Array.Empty<ChronicleEntry>();
            ChronicleEntry[] drained = _chronicleWritten.ToArray();
            _chronicleWritten.Clear();
            return drained;
        }

        /// <summary>Met la chronique à jour tout de suite (après une action hors du tick, par exemple un dialogue) ; sans effet sans changement.</summary>
        public void CheckChronicleNow() => StepChronicle(force: true);

        /// <summary>Les traces de tes choix visibles dans cette zone (décor seulement), dans l'ordre du catalogue.</summary>
        public IReadOnlyList<ChronicleMark> ChronicleMarksHere()
        {
            if (!(_chronicle is ChronicleBook book) || Definition is null || Narrative is null) return Array.Empty<ChronicleMark>();
            return ChronicleRules.MarksShown(book, Definition.Id, Narrative.Knows, Narrative.IsDone, Festival?.Id);
        }

        /// <summary>Le personnage, présent et vivant, est à portée de lecture du panneau de la chronique (dans sa zone).</summary>
        public bool ChronicleBoardInReach()
        {
            if (!(_chronicle is ChronicleBook book) || Definition is null || book.Board.Zone != Definition.Id) return false;
            CombatantView me = Zone.Engine.View(CombatantId);
            if (!me.IsPresent || me.IsDead || !(me.Position is GroundVector p)) return false;
            return !ZonePopulations.Beyond(p, EdS.Domain.Numerics.Fixed.Zero, book.Board.At, EdS.Domain.Numerics.Fixed.Zero, ChronicleValidator.ReadRange);
        }

        private void StepChronicle(bool force = false)
        {
            if (!(_chronicle is ChronicleBook book) || Narrative is null) return;
            IReadOnlyList<string> exploits = _character.Collections.Exploits;
            if (!force && Narrative.Revision == _chronicleRevision && exploits.Count == _chronicleExploits && _character.Chronicle.Since != null) return;
            _chronicleRevision = Narrative.Revision;
            _chronicleExploits = exploits.Count;
            SavedChronicle before = _character.Chronicle;
            bool backfill = before.Since is null;
            SavedChronicle next = ChronicleRules.Write(before, book, WorldDay, Narrative.Knows, Narrative.IsDone, out IReadOnlyList<ChronicleEntry> written,
                id => exploits.Contains(id));
            if (ReferenceEquals(next, before)) return;
            _character = _character.WithChronicle(next);
            if (!backfill) _chronicleWritten.AddRange(written);
        }
    }
}
