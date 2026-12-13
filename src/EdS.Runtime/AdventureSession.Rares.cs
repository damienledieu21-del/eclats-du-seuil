using System.Collections.Generic;
using System.Linq;
using EdS.Data.Rares;
using EdS.World;

namespace EdS.Runtime
{
    /// <summary>V3.22 : une créature rare nommée, telle que le carnet des rares la montre (textes déjà traduits).</summary>
    public sealed class RareEntry
    {
        public string Id { get; }
        public string Name { get; }
        public string Epithet { get; }

        /// <summary>Ce que dit la guilde (où et quand) ; l'histoire seulement une fois vaincue.</summary>
        public string Text { get; }

        public bool Slain { get; }

        internal RareEntry(string id, string name, string epithet, string text, bool slain)
        {
            Id = id;
            Name = name;
            Epithet = epithet;
            Text = text;
            Slain = slain;
        }
    }

    public sealed partial class AdventureSession
    {
        private readonly RaresBook? _rares;   // V3.22 : créatures rares nommées (null : aucune)

        public RaresBook? Rares => _rares;

        /// <summary>V3.22 : le carnet des rares nommées : nom et surnom, indice de la guilde (vaincue : son histoire).</summary>
        public IReadOnlyList<RareEntry> RareEntries()
        {
            var key = ArenaCacheKey;   // relecture indépendante de la PR #372 : gardé tant que rien ne change (voir ArenaEntries)
            if (_rareEntries != null && ReferenceEquals(key.World, _rareEntriesKey.World) && key.Tick == _rareEntriesKey.Tick && key.Stamp == _rareEntriesKey.Stamp)
                return _rareEntries;
            _rareEntries = BuildRareEntries();
            _rareEntriesKey = key;
            return _rareEntries;
        }

        private IReadOnlyList<RareEntry> BuildRareEntries()
        {
            if (!(_rares is RaresBook book) || World is null) return new RareEntry[0];
            return book.Rares.Select(r =>
            {
                bool slain = World.RareSlain(r);
                return new RareEntry(r.Id, Text(r.Name), Text(r.Epithet), slain ? Text(r.Lore) : Text(r.Clue), slain);
            }).ToList().AsReadOnly();
        }

        /// <summary>V3.22 : nom traduit d'une rare nommée (identifiant au catalogue), ou l'identifiant.</summary>
        public string RareName(string id) => _rares?.ById(id) is NamedRare r ? Text(r.Name) : id;

        private void RareNoticeSaid(RareNotice n)
        {
            _dirty = true;
            if (n.Kind == RareNoticeKind.FirstVictory) Say("text.ui.v322.rare.first", RareName(n.Rare));
            else Say("text.ui.v322.rare.again", RareName(n.Rare));
        }
    }
}
