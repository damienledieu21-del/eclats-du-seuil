using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EdS.Data.Exploration;
using EdS.Data.Zones;
using EdS.Domain.Space;
using EdS.World;

namespace EdS.Runtime
{
    /// <summary>V3.19 : une carte au trésor du sac, pour le carnet de l'explorateur (son énigme, son dessin).</summary>
    public sealed class MapNote
    {
        public string Id { get; }

        /// <summary>Nom de l'objet (« Carte du vieux saule »).</summary>
        public string Name { get; }

        public string Riddle { get; }

        /// <summary>La carte montre un dessin du lieu : un morceau de la carte peinte autour de (<see cref="X"/>, <see cref="Z"/>), sans nom.</summary>
        public bool Drawing { get; }

        public double X { get; }
        public double Z { get; }

        /// <summary>Le trésor est dans la zone où l'on est.</summary>
        public bool Here { get; }

        public MapNote(string id, string name, string riddle, bool drawing, double x, double z, bool here)
        {
            Id = id;
            Name = name;
            Riddle = riddle;
            Drawing = drawing;
            X = x;
            Z = z;
            Here = here;
        }
    }

    /// <summary>V3.19 : le carnet de l'explorateur (rang, découvertes faites par genre, cartes, savoir des pierres, pistes en cours).</summary>
    public sealed class ExplorerJournal
    {
        public string Rank { get; }
        public string? NextRank { get; }
        public int NextRankAt { get; }
        public int Done { get; }
        public int Total { get; }

        /// <summary>Par genre : faites, au catalogue (trésors, pierres, cartes, énigmes, chasses).</summary>
        public IReadOnlyList<(string Label, int Done, int Total)> Kinds { get; }

        public IReadOnlyList<MapNote> Maps { get; }

        /// <summary>Le savoir des pierres lues : nom et texte, dans l'ordre du catalogue.</summary>
        public IReadOnlyList<(string Name, string Text)> Lore { get; }

        /// <summary>Pistes en cours : nom de la chasse et ce qu'il faut faire ensuite.</summary>
        public IReadOnlyList<(string Name, string Next)> Hunts { get; }

        /// <summary>
        /// V3.24.8 : le livre des Échos : une entrée par page de scène des Échos-souvenirs regardés, dans l'ordre du récit (« Le gué des âmes ·
        /// 1/5 », et le texte de la page ; la première page d'un Écho dit son témoin) ; vide sans Écho regardé.
        /// </summary>
        public IReadOnlyList<(string Name, string Text)> Echoes { get; }

        /// <summary>V3.24.8 : Échos regardés et Échos du catalogue (« Échos retrouvés : 7 sur 13 »).</summary>
        public int EchoesSeen { get; }
        public int EchoesTotal { get; }

        public ExplorerJournal(string rank, string? nextRank, int nextRankAt, int done, int total, IReadOnlyList<(string, int, int)> kinds, IReadOnlyList<MapNote> maps,
            IReadOnlyList<(string, string)> lore, IReadOnlyList<(string, string)> hunts, IReadOnlyList<(string, string)>? echoes = null, int echoesSeen = 0, int echoesTotal = 0)
        {
            Echoes = echoes ?? Array.Empty<(string, string)>();
            EchoesSeen = echoesSeen;
            EchoesTotal = echoesTotal;
            Rank = rank;
            NextRank = nextRank;
            NextRankAt = nextRankAt;
            Done = done;
            Total = total;
            Kinds = kinds;
            Maps = maps;
            Lore = lore;
            Hunts = hunts;
        }
    }

    /// <summary>
    /// V3.24.8 : la scène d'un Écho-souvenir à montrer (regardé à l'instant, ou revu) : son nom, son témoin, ses pages déjà traduites, sa place
    /// au livre ; l'affichage la montre page par page et la referme (<see cref="AdventureSession.CloseEchoScene"/>).
    /// </summary>
    public sealed class EchoScene
    {
        public string Id { get; }
        public string Name { get; }
        public string Witness { get; }
        public IReadOnlyList<string> Pages { get; }

        /// <summary>Silhouette de l'Écho (« passeur », « reine »…).</summary>
        public string Look { get; }

        /// <summary>Première fois (faux : revu sur place).</summary>
        public bool First { get; }

        public EchoScene(string id, string name, string witness, IReadOnlyList<string> pages, string look, bool first)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Name = name ?? string.Empty;
            Witness = witness ?? string.Empty;
            Pages = pages ?? throw new ArgumentNullException(nameof(pages));
            Look = look ?? string.Empty;
            First = first;
        }
    }

    public sealed partial class AdventureSession
    {
        private readonly ExplorationBook? _exploration;   // V3.19 : exploration récompensée (null : aucune)
        private readonly HashSet<string> _puzzleIntros = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>V3.19 : le catalogue de l'exploration récompensée, ou null.</summary>
        public ExplorationBook? Exploration => _exploration;

        /// <summary>V3.19 : quelque chose de l'exploration à portée de la touche d'action (trésor, pierre, élément d'énigme, trace).</summary>
        public bool DiscoveryInReach => !World.IsDefeated && (World.TreasureInReach != null || World.StoneInReach != null || World.PuzzleElementInReach != null
            || World.TraceInReach != null || World.BellInReach != null || World.EchoInReach != null);   // V3.24.8 : un Écho-souvenir

        /// <summary>V3.24.1 : coups de cloche sonnés dans la session (le son : l'affichage joue <see cref="LastBellTone"/> quand il change).</summary>
        public int BellStrikes { get; private set; }

        /// <summary>V3.24.1 : note de la dernière cloche sonnée (0 à 6), et sa place.</summary>
        public int LastBellTone { get; private set; }

        public double LastBellX { get; private set; }
        public double LastBellZ { get; private set; }

        /// <summary>V3.19 : indication et ligne d'état gardées pour un tick de la session (l'affichage les lit à chaque image).</summary>
        private (WorldSession? World, long Tick, string? Hint, string? Status) _explorationLines;

        private (string? Hint, string? Status) ExplorationLines()
        {
            long tick = World.Zone.Engine.CurrentTick;
            if (!ReferenceEquals(_explorationLines.World, World) || _explorationLines.Tick != tick)
                _explorationLines = (World, tick, ComputeExplorationHint(), ComputeExplorationStatus());
            return (_explorationLines.Hint, _explorationLines.Status);
        }

        /// <summary>V3.19 : l'indication devant ce que fait la touche d'action pour l'exploration (« F : ouvrir (Coffre du saule) »), ou null.</summary>
        public string? ExplorationHint => _exploration is null ? null : ExplorationLines().Hint;

        /// <summary>
        /// V3.19 : la ligne d'état de l'exploration près du personnage (affichée quand la touche d'action n'a rien d'autre à dire) : l'énigme en
        /// cours tout près (« Leviers : 2 sur 4 »), sinon l'indice d'un trésor caché, sinon rien.
        /// </summary>
        public string? ExplorationStatus => _exploration is null ? null : ExplorationLines().Status;

        private string? ComputeExplorationHint()
        {
            if (World.IsDefeated) return null;
            if (World.TreasureInReach is Treasure t) return string.Format(CultureInfo.InvariantCulture, Text("text.ui.v319.treasure.open_hint"), Text(t.Name));
            if (World.StoneInReach is EngravedStone s) return string.Format(CultureInfo.InvariantCulture, Text("text.ui.v319.stone.read_hint"), Text(s.Name));
            if (World.PuzzleElementInReach is (Puzzle z, PuzzleElement e))
                return string.Format(CultureInfo.InvariantCulture, Text("text.ui.v319.puzzle.verb." + z.Look), Text(e.Name));
            if (World.TraceInReach is (Hunt h, int stage, HuntStep _))
                return Text(stage < h.Traces ? "text.ui.v319.hunt.examine_hint" : stage == h.BeastSlain || h.Beast is null && stage == h.Traces ? "text.ui.v319.hunt.den_search_hint" : "text.ui.v319.hunt.den_hint");
            if (World.BellInReach is Bell b)   // V3.24.1
                return string.Format(CultureInfo.InvariantCulture, Text(World.Discovered(b.Key) ? "text.ui.v3241.bell.again_hint" : "text.ui.v3241.bell.ring_hint"), Text(b.Name));
            if (World.EchoInReach is EchoMemory echo)   // V3.24.8
                return string.Format(CultureInfo.InvariantCulture, Text(World.Discovered(echo.Key) ? "text.ui.v3248.echo.again_hint" : "text.ui.v3248.echo.watch_hint"), Text(echo.Name));
            return null;
        }

        private string? ComputeExplorationStatus()
        {
            if (World.IsDefeated || !(Me is GroundVector p)) return null;
            // L'énigme dont un élément est à moins de 8 m (on la voit en entier), si on y a déjà touché dans la session.
            foreach (Puzzle z in World.PuzzlesHere())
                if (z.Elements.Any(e => !ExplorationValidator.Beyond(p, e.Position, 8)) && World.PuzzleStateOf(z.Id) is PuzzleState s
                    && (s.Moves > 0 || _puzzleIntros.Contains(z.Id)))
                    return ExplorationLooks.Status(z, s, Text, e => Text(e.Name));
            if (World.ClueNearby is string clue) return Text(clue);
            if (World.BellClueNearby is string bellClue) return Text(bellClue);   // V3.24.1 : le tintement d'une cloche pas encore sonnée
            return World.EchoClueNearby is string echoClue ? Text(echoClue) : null;   // V3.24.8 : l'indice d'un Écho pas encore regardé
        }

        /// <summary>V3.19 : la touche d'action sur l'exploration à portée : ouvrir, lire, actionner, examiner. Faux si refusé (avec un message).</summary>
        public bool InteractDiscovery()
        {
            if (Dialogue != null || World.IsDefeated) return false;
            _explorationLines = default;   // l'indication et la ligne d'état changent avec le coup joué
            if (World.TreasureInReach is Treasure t) return OpenTreasure(t);
            if (World.StoneInReach is EngravedStone s) return ReadStone(s);
            if (World.PuzzleElementInReach is (Puzzle z, PuzzleElement e)) return UsePuzzle(z, e);
            if (World.TraceInReach is (Hunt h, int _, HuntStep _)) return ExamineTrace(h);
            if (World.BellInReach is Bell b) return RingBell(b);   // V3.24.1
            if (World.EchoInReach is EchoMemory echo) return WatchEcho(echo);   // V3.24.8
            return false;
        }

        /// <summary>V3.24.8 : la scène d'Écho-souvenir ouverte (l'affichage la montre page par page), ou null.</summary>
        public EchoScene? EchoScene { get; private set; }

        /// <summary>V3.24.8 : referme la scène d'Écho (rien d'autre ne change : l'Écho est déjà compté).</summary>
        public void CloseEchoScene()
        {
            if (EchoScene is null) return;
            EchoScene = null;
            _dirty = true;
        }

        /// <summary>V3.24.8 : la scène d'un Écho, ses textes pris dans la langue du jeu.</summary>
        public EchoScene SceneOf(EchoMemory e, bool first) =>
            new EchoScene(e.Id, Text(e.Name), Text(e.Witness), e.Lines.Select(Text).ToList(), e.Look, first);

        /// <summary>
        /// V3.24.8 : regarde l'Écho à portée : la scène s'ouvre (la première fois : l'Écho compte, « Écho retrouvé : … 7 sur 13 », ses
        /// récompenses) ; hors de son moment, l'indice de l'heure ; un refus, son motif.
        /// </summary>
        private bool WatchEcho(EchoMemory e)
        {
            int level = World.Level;
            DiscoveryRefusal r = World.WatchEcho(e.Id, out DiscoveryNotice? n);
            if (r == DiscoveryRefusal.Hidden) { Say("text.ui.v3248.echo.hidden", WhenHint(e.Conditions)); return false; }
            if (r != DiscoveryRefusal.None) return Refused(r);
            bool first = n!.Kind == DiscoveryNoticeKind.EchoWatched;
            EchoScene = SceneOf(e, first);
            if (first)
            {
                Say("text.ui.v3248.echo.found", Text(e.Name), World.EchoesSeen, World.EchoesTotal);
                SayRewards(n, level);
            }
            _dirty = true;
            return true;
        }

        /// <summary>V3.24.1 : sonne la cloche à portée : son texte la première fois, sa couronne et le compte ; muette ou gardée, le motif.</summary>
        private bool RingBell(Bell b)
        {
            int level = World.Level;
            DiscoveryRefusal r = World.RingBell(b.Id, out DiscoveryNotice? n);
            if (r == DiscoveryRefusal.Silent) { Say("text.ui.v3241.bell.silent", Text(b.Name)); return false; }
            if (r == DiscoveryRefusal.GuardianNear) { Say("text.ui.v3241.bell.guarded", Text(b.Name), DisplayNames.Of(b.Guardian!)); return false; }
            if (r == DiscoveryRefusal.Hidden) { Say("text.ui.v3241.bell.hidden", WhenHint(b.Conditions)); return false; }
            if (r != DiscoveryRefusal.None) return Refused(r);
            BellStrikes++;
            LastBellTone = b.Tone;
            LastBellX = b.Position.X.Raw / 10000.0;
            LastBellZ = b.Position.Z.Raw / 10000.0;
            if (n!.Kind == DiscoveryNoticeKind.BellRerung) { Say("text.ui.v3241.bell.again", Text(b.Name)); return true; }
            Say(n.Text!);
            int total = _exploration?.Bells.Count ?? 0;
            Say("text.ui.v3241.bell.rung", Text(b.Crown), World.BellsRung, total);
            SayRewards(n, level);
            return true;
        }

        /// <summary>V3.24.1 : le nom de la monture appelée (le cheval, le Cerf d'Aube), pour les annonces ; « ton cheval » sans monture choisie.</summary>
        public string MountName => Text(World.MountId == EdS.Data.Saves.SaveValidator.StagMount ? "text.ui.v3241.mount.stag" : "text.ui.v3241.mount.horse");

        /// <summary>
        /// V3.24.1 : appelle désormais l'autre monture (le cheval ou le Cerf d'Aube), hors combat ; faux (avec un message) si refusé. Les deux
        /// vont au même pas : seule celle qui répond au sifflet change.
        /// </summary>
        public bool SwitchMount()
        {
            string other = World.MountId == EdS.Data.Saves.SaveValidator.StagMount ? PlayerCharacters.Horse : EdS.Data.Saves.SaveValidator.StagMount;
            MountChoice c = World.ChooseMount(other);
            switch (c)
            {
                case MountChoice.None:
                    Say("text.ui.v3241.mount.chosen", MountName);
                    _dirty = true;
                    return true;
                case MountChoice.InCombat: Say("text.ui.secret.in_combat"); return false;
                default: Say("text.ui.v3241.mount.not_owned"); return false;
            }
        }

        private void SayRewards(DiscoveryNotice n, int levelBefore)
        {
            foreach ((string item, int count) in n.Items) Say("text.ui.item_given", ItemName(item), count);
            if (n.Money > 0) Say("text.ui.money_given", MoneyText(n.Money));
            if (n.Xp > 0) Say("text.ui.xp", n.Xp);
            if (World.Level > levelBefore) Say("text.ui.level", World.Level);
            _dirty = true;
        }

        /// <summary>Un refus commun de l'exploration, dit à l'écran.</summary>
        private bool Refused(DiscoveryRefusal refusal)
        {
            switch (refusal)
            {
                case DiscoveryRefusal.InCombat: Say("text.ui.secret.in_combat"); break;
                case DiscoveryRefusal.BagFull: Say("text.ui.secret.bag_full"); break;
                case DiscoveryRefusal.PurseFull: Say("text.ui.v319.purse_full"); break;
                case DiscoveryRefusal.RegistryFull: Say("text.ui.v319.registry_full"); break;
                case DiscoveryRefusal.None: return true;
                default: Say("text.ui.secret.unavailable"); break;
            }
            return false;
        }

        /// <summary>Indice du moment, du temps ou de la saison d'une découverte (« Peut-être à l'aube… »), ou une phrase vague.</summary>
        public string WhenHint(DiscoveryConditions c)
        {
            if (c is null) throw new ArgumentNullException(nameof(c));
            if (c.Phases.Count > 0) return Text("text.ui.v319.when." + c.Phases[0]);
            if (c.Weather.Count > 0) return Text("text.ui.v319.when." + c.Weather[0]);
            if (c.Seasons.Count > 0) return Text("text.ui.v319.when." + c.Seasons[0]);
            return Text("text.ui.v319.when.later");
        }

        private bool OpenTreasure(Treasure t)
        {
            int level = World.Level;
            DiscoveryRefusal r = World.OpenTreasure(t.Id, out DiscoveryNotice? n);
            if (r == DiscoveryRefusal.AlreadyDone) { Say("text.ui.v319.treasure.empty", Text(t.Name)); return false; }
            if (r != DiscoveryRefusal.None) return Refused(r);
            ChestsOpened++;   // V2.54 : le bruit du coffre
            Say(n!.Text!);
            SayRewards(n, level);
            return true;
        }

        private bool ReadStone(EngravedStone s)
        {
            int level = World.Level;
            DiscoveryRefusal r = World.ReadStone(s.Id, out DiscoveryNotice? n);
            if (r == DiscoveryRefusal.Hidden) { Say("text.ui.v319.stone.worn", WhenHint(s.Conditions)); return false; }
            if (r != DiscoveryRefusal.None) return Refused(r);
            Say(n!.Text!);
            if (n.Kind == DiscoveryNoticeKind.StoneRead)
            {
                Say("text.ui.v319.stone.learned", World.ExplorationState.CountOf(DiscoveryKind.Stone));
                SayRewards(n, level);
            }
            return true;
        }

        private bool UsePuzzle(Puzzle z, PuzzleElement e)
        {
            int level = World.Level;
            if (_puzzleIntros.Add(z.Id)) Say(z.Text);   // la première fois de la session : ce que dit l'énigme
            DiscoveryRefusal r = World.UsePuzzle(z.Id, e.Id, out PuzzleMove move, out DiscoveryNotice? n);
            if (r == DiscoveryRefusal.AlreadyDone) { Say("text.ui.v319.puzzle.already"); return false; }
            if (r == DiscoveryRefusal.Hidden) { Say("text.ui.v319.puzzle.asleep", WhenHint(z.Conditions)); return false; }
            if (r != DiscoveryRefusal.None) return Refused(r);
            if (move == PuzzleMove.Wrong) Say("text.ui.v319.puzzle.wrong");
            else if (move == PuzzleMove.Mismatched) Say("text.ui.v319.puzzle.mismatch");
            else if (move == PuzzleMove.Matched) Say("text.ui.v319.puzzle.matched");
            else if (move == PuzzleMove.Solved)
            {
                Say(n!.Text!);
                SayRewards(n, level);
            }
            return true;
        }

        private bool ExamineTrace(Hunt h)
        {
            int level = World.Level;
            DiscoveryRefusal r = World.ExamineTrace(h.Id, out DiscoveryNotice? n);
            if (r == DiscoveryRefusal.BeastAlive) { Say("text.ui.v319.hunt.beast_alive", DisplayNames.Of(h.Beast!)); return false; }
            if (r == DiscoveryRefusal.Hidden) { Say("text.ui.v319.hunt.faded", WhenHint(h.Conditions)); return false; }
            if (r != DiscoveryRefusal.None) return Refused(r);
            _dirty = true;
            switch (n!.Kind)
            {
                case DiscoveryNoticeKind.TraceFound:
                    Say(n.Text!);
                    Say("text.ui.v319.hunt.trace", Text(h.Name), World.HuntStage(h), h.Traces);
                    break;
                case DiscoveryNoticeKind.DenFound:
                    Say(n.Text!);
                    Say("text.ui.v319.hunt.den_found", DisplayNames.Of(h.Beast!));
                    break;
                default:
                    if (n.Text != null) Say(n.Text);
                    Say("text.ui.v319.hunt.done", Text(h.Name));
                    SayRewards(n, level);
                    break;
            }
            return true;
        }

        /// <summary>
        /// V3.19 : la touche d'action sans rien à portée : on fouille les environs (un trésor caché par la fouille, tout près, se montre) ; sans
        /// rien trouver, avec une carte au trésor de cette zone dans le sac, on creuse. Vrai si l'un ou l'autre a donné quelque chose.
        /// </summary>
        public bool SearchOrDig(out bool tried)
        {
            tried = false;
            if (World.IsDefeated || _exploration is null) return false;
            _explorationLines = default;
            IReadOnlyList<Treasure> found = World.Search();
            if (found.Count > 0)
            {
                tried = true;
                foreach (Treasure t in found) Say("text.ui.v319.search.found", Text(t.Name));
                return true;
            }
            if (!World.MapHeldHere) return false;
            tried = true;
            int level = World.Level;
            DiscoveryRefusal r = World.Dig(out TreasureMap? map, out DigHint hint, out DiscoveryNotice? n);
            if (r == DiscoveryRefusal.WrongPlace)
            {
                Say(hint == DigHint.VeryNear ? "text.ui.v319.dig.very_near" : hint == DigHint.Near ? "text.ui.v319.dig.near" : "text.ui.v319.dig.far", ItemName(map!.Item));
                return false;
            }
            if (r == DiscoveryRefusal.Hidden) { Say("text.ui.v319.dig.hard", WhenHint(map!.Conditions)); return false; }
            if (r != DiscoveryRefusal.None) return Refused(r);
            Say(n!.Text!);
            Say("text.ui.v319.dig.crumbles", ItemName(map!.Item));
            SayRewards(n, level);
            return true;
        }

        /// <summary>V3.19 : annonce d'une nouvelle de l'exploration née pendant un tick (bête d'une chasse vaincue, rang atteint).</summary>
        private void DiscoveryNoticeSaid(DiscoveryNotice n)
        {
            _dirty = true;
            if (n.Kind == DiscoveryNoticeKind.BeastSlain && _exploration?.Of(n.Key) is Hunt h) Say("text.ui.v319.hunt.slain", Text(h.Name));
            else if (n.Kind == DiscoveryNoticeKind.RankReached) Say("text.ui.v319.rank", Text(n.Key));
            else if (n.Kind == DiscoveryNoticeKind.CrownsAwakened)   // V3.24.1 : la septième cloche
            {
                if (n.Text != null) Say(n.Text);
                Say("text.ui.v3241.crowns.awake");
            }
            else if (n.Kind == DiscoveryNoticeKind.StagTamed) Say("text.ui.v3241.stag.tamed");
            else if (n.Kind == DiscoveryNoticeKind.EchoesGathered) Say("text.ui.v3248.echo.gathered");   // V3.24.8 : le treizième se montre
            else if (n.Kind == DiscoveryNoticeKind.EchoesComplete) Say("text.ui.v3248.echo.complete");   // V3.24.8 : la quête secrète s'ouvre
        }

        /// <summary>
        /// V3.19 : les marques de l'exploration à dessiner autour de (<paramref name="x"/>, <paramref name="z"/>) : trésors visibles (ouverts
        /// compris), pierres gravées, éléments des énigmes là maintenant (leur état), traces visibles et tanières. Affichage seulement.
        /// </summary>
        public IReadOnlyList<ExplorationMark> ExplorationMarks(double x, double z)
        {
            var marks = new List<ExplorationMark>();
            if (_exploration is null || World.IsDefeated) return marks;
            bool Near(GroundVector p) { double dx = p.X.Raw / 10000.0 - x, dz = p.Z.Raw / 10000.0 - z; return dx * dx + dz * dz <= ExplorationLooks.ShowRange * ExplorationLooks.ShowRange; }
            double X(GroundVector p) => p.X.Raw / 10000.0;
            double Z(GroundVector p) => p.Z.Raw / 10000.0;
            // V3.23.26 : un trésor d'hiver (le coffre des bergers) se montre enfoui sous la neige l'hiver, dehors ; dégagé une fois ouvert.
            bool outside = !(World.Definition?.Sheltered ?? false);
            foreach (Treasure t in World.TreasuresShown)
                if (Near(t.Position))
                {
                    bool opened = World.Discovered(t.Key);
                    marks.Add(new ExplorationMark("treasure/" + t.Id, opened ? ExplorationMarkKind.TreasureOpened : ExplorationMarkKind.Treasure, X(t.Position), Z(t.Position), t.Look,
                        snow: ExplorationLooks.SnowOf(t.Conditions, opened, World.SeasonIndex, outside)));
                }
            foreach (EngravedStone s in World.StonesHere)
                if (Near(s.Position))
                    marks.Add(new ExplorationMark("stone/" + s.Id, World.Discovered(s.Key) ? ExplorationMarkKind.StoneRead : ExplorationMarkKind.Stone, X(s.Position), Z(s.Position), s.Era));
            foreach (Puzzle p in World.PuzzlesHere(solved: true))
            {
                if (!Near(p.Position)) continue;
                bool solved = World.Discovered(p.Key);
                PuzzleState state = solved ? null! : World.PuzzleStateOf(p.Id)!;
                foreach (PuzzleElement e in p.Elements)
                {
                    int value = solved ? (p.PuzzleKind == PuzzleKind.Sequence || p.PuzzleKind == PuzzleKind.Pairs ? 1 : e.Target) : state[e.Index];
                    bool active = !solved && p.PuzzleKind == PuzzleKind.Pairs && state.Cursor == e.Index;
                    marks.Add(new ExplorationMark($"puzzle/{p.Id}/{e.Id}", ExplorationMarkKind.PuzzleElement, X(e.Position), Z(e.Position), p.Look, value,
                        p.PuzzleKind == PuzzleKind.Rotate ? e.Faces : p.PuzzleKind == PuzzleKind.Toggle ? 2 : 0, active));
                }
            }
            foreach ((Hunt h, int stage, HuntStep step) in World.TracesInSight)
                marks.Add(new ExplorationMark($"hunt/{h.Id}/{stage}", stage < h.Traces ? ExplorationMarkKind.Trace : ExplorationMarkKind.Den, X(step.Position), Z(step.Position),
                    step.Kind, stage, 0, true));
            // V3.24.1 : cloches visibles (sonnées : dorées), puis, les sept sonnées, la salle cachée et le Cerf d'Aube qui attend.
            foreach (Bell b in World.BellsShown)
                if (Near(b.Position))
                    marks.Add(new ExplorationMark("bell/" + b.Id, World.Discovered(b.Key) ? ExplorationMarkKind.BellRung : ExplorationMarkKind.Bell, X(b.Position), Z(b.Position),
                        "cloche", b.Tone, height: b.Perch.Raw / 10000.0));
            // V3.24.8 : les Échos-souvenirs visibles (pâles ; déjà regardés : plus pâles encore), tournés vers le héros qui arrive.
            foreach (EchoMemory e in World.EchoesShown)
                if (Near(e.Position))
                    marks.Add(new ExplorationMark("echo/" + e.Id, World.Discovered(e.Key) ? ExplorationMarkKind.EchoSeen : ExplorationMarkKind.Echo, X(e.Position), Z(e.Position),
                        e.Look, e.Order));
            if (_exploration.Crowns is CrownsHall crowns && crowns.Hall.Zone == World.Definition?.Id && World.CrownsAwake)
            {
                bool opened = World.HallOpened;
                if (Near(crowns.Hall.Position))
                    marks.Add(new ExplorationMark("crowns/hall", ExplorationMarkKind.Hall, X(crowns.Hall.Position), Z(crowns.Hall.Position), "salle", opened ? 1 : 0, yaw: 0));
                if (!opened && Near(crowns.Stag))
                    marks.Add(new ExplorationMark("crowns/stag", ExplorationMarkKind.Stag, X(crowns.Stag), Z(crowns.Stag), "cerf",
                        yaw: ExplorationLooks.FacingYaw(X(crowns.Stag), Z(crowns.Stag), X(crowns.Hall.Position), Z(crowns.Hall.Position))));
            }
            return marks;
        }

        /// <summary>V3.19 : le carnet gardé pour un tick de la session (l'affichage le lit à chaque image tant qu'il est ouvert).</summary>
        private (WorldSession? World, long Tick, ExplorerJournal? Journal) _explorerNotes;

        /// <summary>
        /// V3.19 : le carnet de l'explorateur calculé au plus une fois par tick et par zone (même objet tant que le tick ne change pas), ou null sans
        /// catalogue. Pour l'affichage : il ne le demande que carnet ouvert, et ne repeint que si l'objet change.
        /// </summary>
        public ExplorerJournal? ExplorerNotesThisTick
        {
            get
            {
                if (_exploration is null) return null;
                long tick = World.Zone.Engine.CurrentTick;
                if (!ReferenceEquals(_explorerNotes.World, World) || _explorerNotes.Tick != tick || _explorerNotes.Journal is null)
                    _explorerNotes = (World, tick, ExplorerNotes());
                return _explorerNotes.Journal;
            }
        }

        /// <summary>V3.19 : le carnet de l'explorateur, recalculé à chaque appel, ou null sans catalogue.</summary>
        public ExplorerJournal? ExplorerNotes()
        {
            if (!(_exploration is ExplorationBook book)) return null;
            int done = World.DiscoveriesDone;
            ExplorerRank? rank = book.RankAt(done), next = book.NextRank(done);
            int Count<T>(IReadOnlyList<T> list) where T : Discovery => list.Count(d => World.Discovered(d.Key));
            var kinds = new List<(string, int, int)>
            {
                (Text("text.ui.v319.journal.treasures"), Count(book.Treasures), book.Treasures.Count),
                (Text("text.ui.v319.journal.stones"), Count(book.Stones), book.Stones.Count),
                (Text("text.ui.v319.journal.maps"), Count(book.Maps), book.Maps.Count),
                (Text("text.ui.v319.journal.puzzles"), Count(book.Puzzles), book.Puzzles.Count),
                (Text("text.ui.v319.journal.hunts"), Count(book.Hunts), book.Hunts.Count),
            };
            if (book.Bells.Count > 0) kinds.Add((Text("text.ui.v3241.journal.bells"), Count(book.Bells), book.Bells.Count));   // V3.24.1 : « Cloches des Couronnes : 4 / 7 »
            if (book.Echoes.Count > 0) kinds.Add((Text("text.ui.v3248.journal.echoes"), Count(book.Echoes), book.Echoes.Count));   // V3.24.8 : « Échos retrouvés : 7 / 13 »
            // V3.24.8 : le livre des Échos : les scènes regardées, dans l'ordre du récit, relues à volonté.
            // Une page du livre par page de scène : « Le gué des âmes · 1/5 » ; la première dit le témoin.
            var echoes = new List<(string, string)>();
            foreach (EchoMemory e in book.Echoes.Where(e => World.Discovered(e.Key)))
                for (int k = 0; k < e.Lines.Count; k++)
                    echoes.Add((string.Format(CultureInfo.InvariantCulture, "{0} · {1}/{2}", Text(e.Name), k + 1, e.Lines.Count),
                        k == 0 ? string.Format(CultureInfo.InvariantCulture, Text("text.ui.v3248.echo.witness"), Text(e.Witness)) + "\n" + Text(e.Lines[k]) : Text(e.Lines[k])));
            var maps = World.MapsHeld.Select(m => new MapNote(m.Id, ItemName(m.Item), Text(m.Riddle), m.Drawing, m.Position.X.Raw / 10000.0, m.Position.Z.Raw / 10000.0,
                m.Zone == World.Definition?.Id)).ToList();
            var lore = book.Stones.Where(s => World.Discovered(s.Key)).Select(s => (Text(s.Name), Text(s.Text))).ToList();
            var hunts = new List<(string, string)>();
            foreach (Hunt h in book.Hunts)
            {
                int stage = World.HuntStage(h);
                if (stage <= 0) continue;
                string next2 = stage < h.Traces ? string.Format(CultureInfo.InvariantCulture, Text("text.ui.v319.journal.hunt_trace"), stage, h.Traces)
                    : stage == h.DenFound ? string.Format(CultureInfo.InvariantCulture, Text("text.ui.v319.journal.hunt_beast"), DisplayNames.Of(h.Beast ?? ""))
                    : Text("text.ui.v319.journal.hunt_den");
                hunts.Add((Text(h.Name), next2));
            }
            return new ExplorerJournal(rank is null ? "" : Text(rank.Name), next is null ? null : Text(next.Name), next?.At ?? 0, done, book.All.Count, kinds, maps, lore, hunts,
                echoes, World.EchoesSeen, World.EchoesTotal);
        }
    }
}
