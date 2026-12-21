using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EdS.Data.Dungeons;
using EdS.Data.Saves;
using EdS.World;

namespace EdS.Runtime
{
    /// <summary>V3.24.4 : état de la pierre de l'Héroïque d'un donjon, pour l'affichage.</summary>
    public enum HeroicStoneState
    {
        /// <summary>Le dernier chef n'a jamais été vaincu : la pierre dort.</summary>
        Sleeping = 0,

        /// <summary>Une course peut partir (touche d'action).</summary>
        Ready,

        /// <summary>Une course de ce donjon est en cours (la touche d'action l'abandonne).</summary>
        Running,

        /// <summary>L'Érance est éveillée dans ce donjon : les deux modes ne se cumulent pas.</summary>
        OtherMode,
    }

    /// <summary>V3.24.4 : la pierre de l'Héroïque de la zone de la partie, telle qu'elle est maintenant (textes déjà traduits).</summary>
    public sealed class HeroicStoneView
    {
        public string Dungeon { get; }

        /// <summary>Clé stable de sa marque (« heroic/&lt;donjon&gt; »), faite une fois.</summary>
        public string Key { get; }
        public string Name { get; }
        public double X { get; }
        public double Z { get; }
        public HeroicStoneState State { get; }

        /// <summary>Les règles de la course (en cours, ou celle qui partirait maintenant) : « Sans soins + Noir complet ».</summary>
        public string Rules { get; }

        /// <summary>Le record du donjon (« Record : 6 min 12 s, palier d'argent, 3 courses »), ou null.</summary>
        public string? Record { get; }

        public HeroicStoneView(string dungeon, string name, double x, double z, HeroicStoneState state, string rules, string? record)
        {
            Dungeon = dungeon;
            Key = "heroic/" + dungeon;
            Name = name;
            X = x;
            Z = z;
            State = state;
            Rules = rules;
            Record = record;
        }
    }

    /// <summary>
    /// Essai du 21 décembre 2026 : la course héroïque en cours, pour son panneau (textes déjà traduits) : <see cref="Title"/> « Héroïque ·
    /// 3 min 12 s », <see cref="Goal"/> « or avant 5 min 00 s », <see cref="Rules"/> « Un seul compagnon + Noir complet ».
    /// </summary>
    public sealed class HeroicRunView
    {
        public string Title { get; }
        public string Goal { get; }
        public string Rules { get; }

        /// <summary>La course en une ligne courte (téléphone) : « Héroïque · 3 min 12 s · or avant 5 min 00 s ».</summary>
        public string Line { get; }

        public HeroicRunView(string title, string goal, string rules)
        {
            Title = title;
            Goal = goal;
            Rules = rules;
            Line = title + AdventureSession.StateSeparator + goal;
        }
    }

    /// <summary>V3.24.4 : une apparence héroïque gagnée, pour le livre (nom traduit, pièce, portée ou non).</summary>
    public sealed class HeroicLookEntry
    {
        public string Id { get; }
        public string Name { get; }
        public string Piece { get; }
        public bool Worn { get; }

        public HeroicLookEntry(string id, string name, string piece, bool worn)
        {
            Id = id;
            Name = name;
            Piece = piece;
            Worn = worn;
        }
    }

    /// <summary>
    /// V3.24.4 (donjons héroïques) dans l'aventure : la pierre de l'Héroïque à côté du sceau (touche d'action : lancer ou abandonner une course),
    /// la course en cours à l'écran (chrono, palier visé, règles), les annonces, « Sans soins » au moment de boire, les apparences
    /// héroïques gagnées et portées (couleurs sur l'arme, le bouclier et la cape : affichage seulement).
    /// </summary>
    public sealed partial class AdventureSession
    {
        /// <summary>
        /// V3.24.4 : force d'une session de <paramref name="zone"/> d'après <paramref name="character"/> : PV et dégâts bruts en pour cent
        /// (100 et 100 : ni Érance ni course héroïque dans son donjon). L'Érance et l'Héroïque ne se cumulent pas (le monde refuse l'un pendant
        /// l'autre) ; si une sauvegarde portait les deux, l'Érance passe.
        /// </summary>
        public static (long Health, long Damage) DungeonPercents(DungeonBook? book, string zone, SavedCharacter? character)
        {
            int erance = ErancePercent(book, zone, character);
            if (erance > 100) return (erance, erance);
            if (book?.Heroic is HeroicRules rules && character?.Heroic.Run is SavedHeroicRun run && book.DungeonOfZone(zone) is Dungeon d && d.Id == run.Dungeon
                && d.Heroic is DungeonHeroic h)
                return Heroic.Percents(rules, Heroic.RulesOf(rules, h.Rule, run.Rule));
            return (100, 100);
        }

        /// <summary>Les règles traduites, jointes par « + ».</summary>
        private string RuleNames(IEnumerable<HeroicRule> rules) => string.Join(" + ", rules.Select(r => Text(r.Name)));

        /// <summary>Les règles d'une course qui partirait maintenant dans <paramref name="d"/> (règle propre, règle de la semaine).</summary>
        private IReadOnlyList<HeroicRule> RulesNow(Dungeon d) =>
            _dungeonBook?.Heroic is HeroicRules rules && d.Heroic is DungeonHeroic h && World.HeroicWeekRule(d) is string week
                ? Heroic.RulesOf(rules, h.Rule, week) : Array.Empty<HeroicRule>();

        /// <summary>
        /// La pierre de l'Héroïque de la zone, si elle y est, avec son état ; ou null. Lue à chaque image (indication, marques) : refaite
        /// seulement quand ce qui la décide change (relecture indépendante de la PR #407) : la session, l'état de l'Héroïque du personnage
        /// (course, records), son Érance, la règle de la semaine ; et, tant qu'elle dort, la victoire sur le dernier chef.
        /// </summary>
        public HeroicStoneView? HeroicStone
        {
            get
            {
                SavedCharacter c = World.Character;
                string? week = _dungeonBook?.Heroic != null && World.Dungeon is Dungeon d && d.Heroic != null ? World.HeroicWeekRule(d) : null;
                var s = _heroicStone;
                if (s.Built && ReferenceEquals(s.World, World) && ReferenceEquals(s.Heroic, c.Heroic) && ReferenceEquals(s.Erance, c.Erance)
                    && ReferenceEquals(s.Week, week) && (s.View is null || s.View.State != HeroicStoneState.Sleeping))
                    return s.View;
                HeroicStoneView? view = BuildHeroicStone();
                _heroicStone = (true, World, c.Heroic, c.Erance, week, view);
                return view;
            }
        }

        private (bool Built, WorldSession? World, SavedHeroic? Heroic, SavedErance? Erance, string? Week, HeroicStoneView? View) _heroicStone;

        private HeroicStoneView? BuildHeroicStone()
        {
            if (_dungeonBook?.Heroic is null || !(World.Dungeon is Dungeon d) || !(d.Heroic is DungeonHeroic h) || World.Definition?.Id != d.SealZone) return null;
            bool running = World.HeroicRun?.Dungeon == d.Id;
            HeroicStoneState state = !World.ChiefBeaten(d) ? HeroicStoneState.Sleeping
                : running ? HeroicStoneState.Running
                : World.EranceRankOf(d) > 0 ? HeroicStoneState.OtherMode : HeroicStoneState.Ready;
            string rules = RuleNames(running ? World.HeroicRulesHere : RulesNow(d));
            return new HeroicStoneView(d.Id, Text(d.Name), h.Stone.X.Raw / 10000.0, h.Stone.Z.Raw / 10000.0, state, rules, HeroicRecordText(d));
        }

        /// <summary>Le record de <paramref name="d"/> en mots, ou null (aucune course finie).</summary>
        public string? HeroicRecordText(Dungeon d)
        {
            if (!(d?.Heroic is DungeonHeroic h) || !(World.Character.Heroic.RecordOf(d.Id) is SavedHeroicRecord r)) return null;
            long ms = Heroic.Milliseconds(r.Best, World.Zone.Engine.TickMilliseconds);
            return Format("text.ui.v3244.heroic.record", Duration(ms), Text("text.ui.v3244.heroic.tier." + (int)h.TierOf(ms)), r.Wins);   // « Record : 4 min 12 s · palier d'or · 3 course(s) finie(s) »
        }

        /// <summary>
        /// La course en cours, pour son panneau (essai du 21 décembre 2026 : la ligne unique, avec le lieu et les règles, était minuscule et
        /// collée aux noms des ennemis) ; null sans course. Le lieu est déjà sous la petite carte. Refaite une fois par seconde du chrono au plus.
        /// </summary>
        public HeroicRunView? HeroicRunNow
        {
            get
            {
                if (World?.HeroicRun is not SavedHeroicRun run || _dungeonBook?.DungeonOf(run.Dungeon) is not Dungeon d || !(d.Heroic is DungeonHeroic h)
                    || _dungeonBook.Heroic is not HeroicRules rules)
                    return null;
                long ms = World.HeroicMs, second = ms / 1000;
                if (_heroicRun.View != null && ReferenceEquals(_heroicRun.Run, run) && _heroicRun.Second == second) return _heroicRun.View;
                string next = Text("text.ui.v3244.heroic.next.none");
                for (HeroicTier t = HeroicTier.Gold; t >= HeroicTier.Bronze; t--)
                    if (ms <= h.TierMs(t))
                    {
                        next = Format("text.ui.v3244.heroic.next." + (int)t, Duration(h.TierMs(t)));
                        break;
                    }
                var view = new HeroicRunView(Format("text.ui.v3244.heroic.line", Duration(ms)), next, RuleNames(Heroic.RulesOf(rules, h.Rule, run.Rule)));
                _heroicRun = (run, second, view);
                return view;
            }
        }

        private (SavedHeroicRun? Run, long Second, HeroicRunView? View) _heroicRun;

        /// <summary>La course en cours en une ligne courte, ou null (<see cref="HeroicRunView.Line"/>).</summary>
        public string? HeroicLine => HeroicRunNow?.Line;

        /// <summary>« Noir complet » vaut ici : l'affichage assombrit le donjon.</summary>
        public bool HeroicDarkness => World != null && World.HeroicDarkness;

        /// <summary>Indication de la touche d'action devant la pierre de l'Héroïque, ou null.</summary>
        private string? HeroicHint
        {
            get
            {
                if (World.HeroicStoneInReach is null || !(HeroicStone is HeroicStoneView s)) return null;
                return s.State switch
                {
                    HeroicStoneState.Ready => Format("text.ui.v3244.heroic.ready_hint", s.Rules),
                    HeroicStoneState.Running => Format("text.ui.v3244.heroic.running_hint", Duration(World.HeroicMs)),
                    HeroicStoneState.OtherMode => Text("text.ui.v3244.heroic.other_hint"),
                    _ => Text("text.ui.v3244.heroic.sleeping_hint"),
                };
            }
        }

        /// <summary>La touche d'action à la pierre de l'Héroïque : lancer une course, ou abandonner celle de ce donjon.</summary>
        private bool InteractHeroic(Dungeon d)
        {
            if (World.HeroicRun?.Dungeon == d.Id)
            {
                DungeonRefusal abandon = World.AbandonHeroic();
                if (abandon == DungeonRefusal.InCombat) Say("text.ui.v3244.heroic.in_combat");
                else if (abandon != DungeonRefusal.None) Say("text.ui.v3244.heroic.cannot");
                if (abandon != DungeonRefusal.None) return false;
                ReopenRenewed("text.ui.v3244.heroic.abandoned", Text(d.Name));
                return true;
            }
            DungeonRefusal start = World.StartHeroic();
            switch (start)
            {
                case DungeonRefusal.None:
                    ReopenRenewed("text.ui.v3244.heroic.started", Text(d.Name), RuleNames(World.HeroicRulesHere.Count > 0 ? World.HeroicRulesHere : RulesNow(d)));
                    return true;
                case DungeonRefusal.ChiefStanding: Say("text.ui.v3244.heroic.sleeping", Text(d.Name)); break;
                case DungeonRefusal.OtherMode: Say("text.ui.v3244.heroic.other_mode", Text(d.Name)); break;
                case DungeonRefusal.InCombat: Say("text.ui.v3244.heroic.in_combat"); break;
                default: Say("text.ui.v3244.heroic.cannot"); break;
            }
            return false;
        }

        /// <summary>Annonce de l'Héroïque (au tick où la session la publie) ; faux si ce n'en est pas une.</summary>
        private bool HeroicNoticeSaid(DungeonNotice n)
        {
            string name = n.Text is string t ? Text(t) : n.Id;
            switch (n.Kind)
            {
                case DungeonNoticeKind.HeroicStarted: return true;   // annoncée par la touche d'action (la session est rouverte aussitôt)
                case DungeonNoticeKind.HeroicAbandoned:
                    Say("text.ui.v3244.heroic.abandoned", name);
                    return true;
                case DungeonNoticeKind.HeroicLost:
                    Say("text.ui.v3244.heroic.lost", name, Duration(Heroic.Milliseconds(n.Ticks, World.Zone.Engine.TickMilliseconds)));
                    return true;
                case DungeonNoticeKind.HeroicChief:
                    Say("text.ui.v3244.heroic.chief", name);
                    return true;
                case DungeonNoticeKind.HeroicWon:
                    _dirty = true;
                    Say("text.ui.v3244.heroic.won", name, Duration(Heroic.Milliseconds(n.Ticks, World.Zone.Engine.TickMilliseconds)),
                        Text("text.ui.v3244.heroic.tier." + n.Rank), n.Record ? " " + Text("text.ui.v3244.heroic.new_record") : "");
                    return true;
                case DungeonNoticeKind.TrapRearmed:
                    Say("text.ui.v3244.trap.rearmed", name);
                    return true;
                default: return false;
            }
        }

        // --- Apparences héroïques ---------------------------------------------------------------------------------------------------

        /// <summary>Les apparences héroïques gagnées (collections), dans l'ordre du catalogue, avec celles qui sont portées.</summary>
        public IReadOnlyList<HeroicLookEntry> HeroicLookEntries()
        {
            if (World is null || !(_collectionsBook is EdS.Data.Collections.CollectionsBook book)) return Array.Empty<HeroicLookEntry>();
            IReadOnlyList<string> earned = World.CollectionLooks, worn = World.HeroicWorn;
            var list = new List<HeroicLookEntry>();
            foreach (EdS.Data.Collections.CollectionName look in book.Looks)
                if (Heroic.PieceOf(look.Id) is string piece && earned.Contains(look.Id))
                    list.Add(new HeroicLookEntry(look.Id, Text(look.Name), piece, worn.Contains(look.Id)));
            return list;
        }

        /// <summary>Porte ou ôte une apparence héroïque gagnée (affichage seulement) ; la partie est à écrire.</summary>
        public bool WearHeroicLook(string look, bool wear)
        {
            DungeonRefusal r = World.WearHeroicLook(look, wear);
            if (r != DungeonRefusal.None)
            {
                Say("text.ui.v3244.looks.cannot");
                return false;
            }
            _dirty = true;
            return true;
        }

        /// <summary>
        /// Teintes des apparences héroïques portées, par pièce (null : la teinte de la rareté), pour l'arme, le bouclier et la cape. Lu à chaque
        /// image : refait seulement quand la liste portée change.
        /// </summary>
        public HeroicTints HeroicTints
        {
            get
            {
                IReadOnlyList<string>? worn = World?.HeroicWorn;
                if (!ReferenceEquals(worn, _heroicTints.Worn)) _heroicTints = (worn, HeroicLooks.Tints(worn));
                return _heroicTints.Tints;
            }
        }

        private (IReadOnlyList<string>? Worn, HeroicTints Tints) _heroicTints = (null, HeroicTints.None);
    }
}
