using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EdS.Data.Arena;
using EdS.Data.Saves;
using EdS.Data.Story;
using EdS.World;

namespace EdS.Runtime
{
    /// <summary>V3.22 : état d'une épreuve de l'arène pour le personnage.</summary>
    public enum ArenaEntryState
    {
        /// <summary>L'épreuve requise n'est pas réussie (ou l'arène n'ouvre pas encore).</summary>
        Locked = 0,

        /// <summary>Ouverte, jamais réussie.</summary>
        Open = 1,

        /// <summary>Réussie au moins une fois.</summary>
        Cleared = 2,
    }

    /// <summary>V3.22 : une épreuve de l'arène, telle que le panneau du maître la montre (textes déjà traduits).</summary>
    public sealed class ArenaEntry
    {
        public string Id { get; }
        public string Name { get; }
        public string Text { get; }

        /// <summary>Genre et niveau (« Vagues · niveau 16 », « Duel · niveau 20 »).</summary>
        public string Kind { get; }

        /// <summary>Droit d'entrée et temps imparti (« Entrée : 2 argent · 5 min »).</summary>
        public string Terms { get; }

        /// <summary>Récompense de la première victoire, puis des suivantes.</summary>
        public string Reward { get; }

        /// <summary>Classement personnel (« Meilleur temps : 1 min 32 s · 4 victoires »), ou vide.</summary>
        public string Record { get; }

        public ArenaEntryState State { get; }

        /// <summary>La récompense de la première victoire est due (sac ou bourse pleins à la victoire) : « Réclamer ».</summary>
        public bool Owed { get; }

        /// <summary>Peut commencer maintenant.</summary>
        public bool CanStart { get; }

        /// <summary>Pourquoi elle ne peut pas commencer (traduit), ou vide.</summary>
        public string Why { get; }

        /// <summary>
        /// V3.23.3 (essai en jeu du 14 décembre 2026 : « Entrer dans la Fosse » ne faisait rien, sans message) : la note de la ligne. Le
        /// bouton est grisé tant qu'elle ne peut pas commencer, et la note d'une épreuve déjà réussie montrait son classement à la place du
        /// motif : le motif est toujours dit (après le classement, s'il y en a un).
        /// </summary>
        public string Note => NoteOf(Record, Why);

        /// <summary>V3.23.3 : note d'une ligne : le classement <paramref name="record"/>, puis le motif <paramref name="why"/> s'il y en a un.</summary>
        public static string NoteOf(string record, string why)
        {
            record ??= string.Empty;
            why ??= string.Empty;
            return why.Length == 0 ? record : record.Length == 0 ? why : record + " · " + why;
        }

        internal ArenaEntry(string id, string name, string text, string kind, string terms, string reward, string record, ArenaEntryState state, bool owed, bool canStart, string why)
        {
            Id = id;
            Name = name;
            Text = text;
            Kind = kind;
            Terms = terms;
            Reward = reward;
            Record = record;
            State = state;
            Owed = owed;
            CanStart = canStart;
            Why = why;
        }
    }

    public sealed partial class AdventureSession
    {
        private readonly ArenaBook? _arena;   // V3.22 : arène du camp (null : aucune)

        public ArenaBook? Arena => _arena;

        /// <summary>V3.22 : le panneau du maître de l'arène est ouvert.</summary>
        public bool ArenaOpen { get; private set; }

        /// <summary>V3.22 : le PNJ <paramref name="npc"/> est le maître de l'arène.</summary>
        public bool IsArenaMaster(string npc) => npc != null && _arena != null && npc == _arena.Master;

        /// <summary>V3.22 : ouvre le panneau du maître (à portée) ; sinon le motif s'affiche et rien ne change.</summary>
        public bool OpenArena()
        {
            _arenaStamp++;
            ArenaRefusal refusal = World.CanUseArena();
            if (refusal != ArenaRefusal.None) return ArenaRefused(refusal) == ArenaRefusal.None;
            CloseDialogue();
            Shop = null;
            ArenaOpen = true;
            return true;
        }

        public void CloseArena() => ArenaOpen = false;

        /// <summary>Ferme le panneau et parle au maître (son dialogue de l'histoire) ; faux s'il n'a rien à dire.</summary>
        public bool TalkToArenaMaster()
        {
            _arenaStamp++;
            ArenaOpen = false;
            if (_arena is null) return false;
            DialogueRefusal refusal = World.Talk(_arena.Master, out _);
            if (refusal == DialogueRefusal.NothingToSay) Say("text.ui.nothing_to_say", Text(_story.Npc(_arena.Master).Name));
            else if (refusal == DialogueRefusal.TooFar) Say("text.ui.too_far");
            return refusal == DialogueRefusal.None;
        }

        /// <summary>V3.22 : commence l'épreuve <paramref name="challenge"/> (le panneau se ferme).</summary>
        public bool StartArena(string challenge)
        {
            _arenaStamp++;
            ArenaRefusal refusal = World.StartArena(challenge);
            if (refusal != ArenaRefusal.None) return ArenaRefused(refusal) == ArenaRefusal.None;
            ArenaNote = null;
            ArenaOpen = false;
            _dirty = true;
            return true;
        }

        /// <summary>V3.22 : abandonne la manche en cours.</summary>
        public bool AbandonArena()
        {
            _arenaStamp++;
            return ArenaRefused(World.AbandonArena()) == ArenaRefusal.None;
        }

        /// <summary>V3.22 : réclame la récompense due de la première victoire de <paramref name="challenge"/>.</summary>
        public bool ClaimArena(string challenge)
        {
            _arenaStamp++;
            ArenaRefusal refusal = World.ClaimArena(challenge);
            if (refusal == ArenaRefusal.None) _dirty = true;
            return ArenaRefused(refusal) == ArenaRefusal.None;
        }

        private ArenaRefusal ArenaRefused(ArenaRefusal refusal)
        {
            if (refusal == ArenaRefusal.None)
            {
                ArenaNote = null;
                return refusal;
            }
            string key = "text.ui.v322.arena.refusal." + refusal.ToString().ToLowerInvariant();
            ArenaNote = Text(key);
            Say(key);
            return refusal;
        }

        /// <summary>
        /// V3.23.24 (essai en jeu du 19 décembre 2026, 14 h 30 : « Entrer dans la Fosse » sans effet ni message) : le motif du dernier refus
        /// d'une action de la Fosse (entrer, réclamer, abandonner), déjà traduit, ou null si la dernière a réussi. Les annonces du HUD passent
        /// sous le livre ouvert : le panneau de l'arène l'écrit lui-même, quelques secondes.
        /// </summary>
        public string? ArenaNote { get; private set; }

        /// <summary>V3.22 : titre du panneau et ligne du carnet (épreuves réussies, victoires).</summary>
        public string ArenaTitle => _arena is null ? "" : Text(_arena.Name);

        public string ArenaSummary
        {
            get
            {
                if (_arena is null || World is null) return "";
                if (!World.ArenaUnlocked) return Text("text.ui.v322.arena.locked");
                return Format("text.ui.v322.arena.summary", World.ArenaCleared(), _arena.Challenges.Count, World.ArenaState.TotalWins);
            }
        }

        // Relecture indépendante de la PR #372 : le panneau et la ligne d'état sont redemandés à chaque image ; leurs textes sont gardés tant
        // que rien ne change (même monde, même tick, aucune action de l'arène ; pour la ligne d'état, même seconde de la manche).
        private int _arenaStamp;
        private (WorldSession? World, long Tick, int Stamp) _arenaEntriesKey = (null, -1, -1), _rareEntriesKey = (null, -1, -1);
        private IReadOnlyList<ArenaEntry>? _arenaEntries;
        private IReadOnlyList<RareEntry>? _rareEntries;
        private (string Challenge, int Wave, int Waves, int Remaining, long Second, long LimitMs, bool Pausing)? _arenaHudKey;
        private string? _arenaHud;

        /// <summary>Clé des textes gardés : le monde, son tick et le compteur des actions de l'arène.</summary>
        private (WorldSession? World, long Tick, int Stamp) ArenaCacheKey => (World, World?.Zone.Engine.CurrentTick ?? -1, _arenaStamp);

        /// <summary>V3.22 : les épreuves de l'arène pour le panneau du maître (gardées tant que rien ne change).</summary>
        public IReadOnlyList<ArenaEntry> ArenaEntries()
        {
            var key = ArenaCacheKey;
            if (_arenaEntries != null && ReferenceEquals(key.World, _arenaEntriesKey.World) && key.Tick == _arenaEntriesKey.Tick && key.Stamp == _arenaEntriesKey.Stamp)
                return _arenaEntries;
            _arenaEntries = BuildArenaEntries();
            _arenaEntriesKey = key;
            return _arenaEntries;
        }

        private IReadOnlyList<ArenaEntry> BuildArenaEntries()
        {
            if (!(_arena is ArenaBook book) || World is null) return new ArenaEntry[0];
            SavedArena state = World.ArenaState;
            var list = new List<ArenaEntry>();
            foreach (ArenaChallenge c in book.Challenges)
            {
                bool cleared = state.HasCleared(c.Id);
                bool opened = World.ArenaUnlocked && (c.Requires is null || state.HasCleared(c.Requires));
                ArenaRefusal can = World.CanStartArena(c.Id);
                // V3.23.6 : le niveau dit est celui des combattants (monté au niveau du personnage moins la facilité), pas celui de départ.
                string kind = Format(c.Kind == ChallengeKind.Duel ? "text.ui.v322.arena.kind.duel" : "text.ui.v322.arena.kind.waves", World.ArenaFighterLevel(c), c.Waves.Count);
                string terms = Format("text.ui.v322.arena.terms", Coins.Format(c.Fee), Duration(c.LimitMs));
                string reward = Format("text.ui.v322.arena.reward", RewardText(c.First)) + (c.Again.IsEmpty ? "" : " " + Format("text.ui.v322.arena.again", RewardText(c.Again)));
                string record = cleared ? Format("text.ui.v322.arena.record", Duration(state.BestOf(c.Id) ?? 0), state.WinsOf(c.Id)) : "";
                string why = can == ArenaRefusal.None ? "" : Text("text.ui.v322.arena.refusal." + can.ToString().ToLowerInvariant());
                list.Add(new ArenaEntry(c.Id, Text(c.Name), opened ? Text(c.Text) : Text("text.ui.v322.arena.sealed"), kind, terms, reward, record,
                    cleared ? ArenaEntryState.Cleared : opened ? ArenaEntryState.Open : ArenaEntryState.Locked, state.IsOwed(c.Id), can == ArenaRefusal.None, why));
            }
            return list.AsReadOnly();
        }

        /// <summary>V3.22 : ligne de la manche en cours pour l'écran (« Arène : vague 2 / 3 · 2 debout · 1 min 05 s / 5 min »), ou null.</summary>
        public string? ArenaHud
        {
            get
            {
                if (World?.ArenaNow is not ArenaRunView run) return null;
                var key = (run.Challenge, run.Wave, run.Waves, run.Remaining, run.ElapsedMs / 1000, run.LimitMs, run.Pausing);
                if (_arenaHud != null && _arenaHudKey.Equals(key)) return _arenaHud;   // même seconde, même état : le même texte
                string name = _arena?.Challenge(run.Challenge) is ArenaChallenge c ? Text(c.Name) : run.Challenge;
                _arenaHud = Format(run.Pausing ? "text.ui.v322.arena.hud.pause" : "text.ui.v322.arena.hud", name, run.Wave, run.Waves, run.Remaining,
                    Duration(run.ElapsedMs), Duration(run.LimitMs));
                _arenaHudKey = key;
                return _arenaHud;
            }
        }

        private string RewardText(ArenaReward r)
        {
            var parts = new List<string>();
            if (r.Money > 0) parts.Add(Coins.Format(r.Money));
            if (r.Xp > 0) parts.Add(Format("text.ui.v322.arena.xp", r.Xp));
            foreach ((string item, int count) in r.Items) parts.Add(count > 1 ? $"{ItemName(item)} × {count}" : ItemName(item));
            return parts.Count == 0 ? Text("text.ui.v322.arena.nothing") : string.Join(", ", parts);
        }

        /// <summary>Durée lisible (« 1 min 05 s », « 42 s »).</summary>
        public static string Duration(long ms)
        {
            long s = Math.Max(0, ms) / 1000;
            return s >= 60 ? string.Format(CultureInfo.InvariantCulture, "{0} min {1:00} s", s / 60, s % 60) : string.Format(CultureInfo.InvariantCulture, "{0} s", s);
        }

        private void ArenaNoticeSaid(ArenaNotice n)
        {
            _dirty = true;
            string name = _arena?.Challenge(n.Challenge) is ArenaChallenge c ? Text(c.Name) : n.Challenge;
            switch (n.Kind)
            {
                case ArenaNoticeKind.Started: Say("text.ui.v322.arena.started", name); break;
                case ArenaNoticeKind.WaveArrived: Say("text.ui.v322.arena.wave", n.Wave); break;
                case ArenaNoticeKind.WaveCleared: Say("text.ui.v322.arena.wave_cleared", n.Wave); break;
                case ArenaNoticeKind.Victory:
                    Say(n.First ? "text.ui.v322.arena.victory_first" : n.Record ? "text.ui.v322.arena.victory_record" : "text.ui.v322.arena.victory", name, Duration(n.Ms));
                    break;
                case ArenaNoticeKind.Defeat: Say("text.ui.v322.arena.defeat." + n.End.ToString().ToLowerInvariant(), name); break;
                case ArenaNoticeKind.RewardGiven: Say("text.ui.v322.arena.reward_given", name); break;
                case ArenaNoticeKind.RewardOwed: Say("text.ui.v322.arena.reward_owed", name); break;
                case ArenaNoticeKind.DailyReward: Say("text.ui.v322.arena.daily", name); break;
                case ArenaNoticeKind.DailyBlocked: Say("text.ui.v322.arena.daily_blocked", name); break;
            }
        }
    }
}
