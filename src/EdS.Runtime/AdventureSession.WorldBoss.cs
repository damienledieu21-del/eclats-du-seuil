using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EdS.Data.WorldBosses;
using EdS.Domain.Space;
using EdS.World;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.23 : ce que l'affichage montre d'un boss du monde présent (Grand Solitaire) : sa place et son allure hors du combat (sa forme dans
    /// le moteur est un combattant comme les autres), son étape, sa vie, le temps avant l'assaut, sa cible, ses points faibles ouverts.
    /// Mètres ; affichage seulement.
    /// </summary>
    public sealed class WorldBossShown
    {
        public string Boss { get; }
        public double X { get; }
        public double Z { get; }

        /// <summary>Rayon d'emprise (m) : la taille du corps dessiné.</summary>
        public double Radius { get; }

        /// <summary>Identifiant de sa forme dans le moteur (null : hors du combat, il marche ; le corps est dessiné par la vue du boss).</summary>
        public string? Form { get; }

        public WorldBossStage Stage { get; }
        public int Phase { get; }
        public double Health { get; }
        public long RemainingMs { get; }

        /// <summary>Points du chemin qui restent (m), pour orienter le corps qui marche.</summary>
        public (double X, double Z)? Heading { get; }

        /// <summary>Points faibles ouverts : identifiant et côté à frapper.</summary>
        public IReadOnlyList<(string Id, WeakPointArc Arc)> WeakOpen { get; }

        internal WorldBossShown(string boss, double x, double z, double radius, string? form, WorldBossStage stage, int phase, double health, long remainingMs,
            (double X, double Z)? heading, IReadOnlyList<(string Id, WeakPointArc Arc)> weakOpen)
        {
            Boss = boss;
            X = x;
            Z = z;
            Radius = radius;
            Form = form;
            Stage = stage;
            Phase = phase;
            Health = health;
            RemainingMs = remainingMs;
            Heading = heading;
            WeakOpen = weakOpen;
        }
    }

    public sealed partial class AdventureSession
    {
        /// <summary>V3.23 : boss du monde présents dans la zone (vides sans boss du monde en jeu).</summary>
        public IReadOnlyList<WorldBossShown> WorldBossesShown()
        {
            // Relecture indépendante de la PR #370 : lue plusieurs fois par image ; calculée une fois par tick de la session.
            long tick = World.Zone.Engine.CurrentTick;
            if (ReferenceEquals(_bossesShown.World, World) && _bossesShown.Tick == tick) return _bossesShown.Shown;
            IReadOnlyList<WorldBossShown> computed = ComputeWorldBossesShown();
            _bossesShown = (World, tick, computed);
            return computed;
        }

        private (WorldSession? World, long Tick, IReadOnlyList<WorldBossShown> Shown) _bossesShown = (null, -1, Array.Empty<WorldBossShown>());

        private IReadOnlyList<WorldBossShown> ComputeWorldBossesShown()
        {
            var shown = new List<WorldBossShown>();
            if (World.WorldBosses is null) return shown;
            foreach (WorldBossDefinition b in World.WorldBosses.Bosses)
            {
                if (!(World.WorldBossNow(b.Id) is WorldBossEvent e) || !e.IsPresent) continue;
                (double, double)? heading = null;
                IReadOnlyList<(GroundVector At, bool Objective)> ahead = e.AssaultAhead();
                if (ahead.Count > 0) heading = (ahead[0].At.X.Raw / 10000.0, ahead[0].At.Z.Raw / 10000.0);
                double health = e.MaxHealth > 0 ? (double)e.Health / e.MaxHealth : 1;
                var weak = World.WorldBossWeakOpen(b.Id).Select(w => (w.Id, w.Arc)).ToList();
                shown.Add(new WorldBossShown(b.Id, e.Position.X.Raw / 10000.0, e.Position.Z.Raw / 10000.0, b.Radius.Raw / 10000.0, e.Engaged ? World.WorldBossForm(b.Id) : null,
                    e.Stage, e.Phase, health, e.RemainingMs, heading, weak));
            }
            return shown;
        }

        /// <summary>
        /// V3.23 : la ligne d'état du boss du monde (« Grand Solitaire : assaut sur le Bourg d'Aube dans 12 min »), ou null : rien en cours.
        /// </summary>
        public string? WorldBossStatus
        {
            get
            {
                if (World.WorldBosses is null) return null;
                for (int i = 0; i < World.WorldBosses.Bosses.Count; i++)
                {
                    WorldBossDefinition b = World.WorldBosses.Bosses[i];
                    if (!(World.WorldBossNow(b.Id) is WorldBossEvent e))
                    {
                        // V3.23.12 (essai en jeu du 15 décembre 2026 : Gaspard l'avait abattu pendant que le jeu n'était pas au premier plan ;
                        // au retour, plus rien ne disait l'issue) : une victoire reste écrite dans la ligne d'état pendant 10 min de temps serveur.
                        if (World.WorldBossEvents[i] is WorldBossEvent done && done.Stage == WorldBossStage.Defeated && done.Outcome == WorldBossOutcome.PlayersWon
                            && World.ServerMs is long now && now >= done.NowMs && now - done.NowMs < VictoryStatusMs)
                        {
                            long ago = (now - done.NowMs) / 60_000;
                            return ago < 1 ? Format("text.ui.worldboss.status.defeated_now", Text(b.Name))
                                : Format("text.ui.worldboss.status.defeated", Text(b.Name), ago.ToString(CultureInfo.InvariantCulture));
                        }
                        continue;
                    }
                    // V3.23.5 (essai en jeu du 14 décembre 2026 : rien à l'écran pendant les signes) : la ligne d'état dit aussi les signes,
                    // leur direction et le temps avant l'apparition.
                    if (e.Stage == WorldBossStage.Signs)
                    {
                        // Relecture indépendante de la PR #377 : lue à chaque image ; le texte n'est refait que si le signe, la direction ou
                        // les minutes changent.
                        string toward = TowardKeyOf(e.Site.Position);
                        long left = Math.Max(1, (e.AppearMs - e.NowMs + 59_999) / 60_000);
                        if (_signStatus.Text is null || _signStatus.Sign != e.Sign || !ReferenceEquals(_signStatus.Toward, toward) || _signStatus.Minutes != left)
                            _signStatus = (e.Sign, toward, left, Format("text.ui.worldboss.status.signs", Text(SignNameKeys[(int)e.Sign]),
                                Text(TowardKeys[toward]), left.ToString(CultureInfo.InvariantCulture)));
                        return _signStatus.Text;
                    }
                    if (!e.IsPresent) continue;
                    string minutes = Math.Max(1, (e.RemainingMs + 59_999) / 60_000).ToString(CultureInfo.InvariantCulture);
                    string target = e.Target is null ? "" : Text("text.worldboss.target." + e.Target.Id);
                    switch (e.Stage)
                    {
                        case WorldBossStage.Roaming: return Format("text.ui.worldboss.status.roaming", minutes);
                        case WorldBossStage.Announced: return Format("text.ui.worldboss.status.announced", target, minutes);
                        case WorldBossStage.Assault:
                            return Format("text.ui.worldboss.status.assault", target, e.ObjectivesDestroyed.ToString(CultureInfo.InvariantCulture),
                                e.Target!.Objectives.Count.ToString(CultureInfo.InvariantCulture));
                    }
                }
                return null;
            }
        }

        /// <summary>
        /// V3.23.14 (essai en jeu du 17 décembre 2026 : rien à l'écran pendant les signes, le héros à la place du village) : la ligne de l'état
        /// du monde, en haut de l'écran (Unity : <c>HudView.Clock</c>), toujours montrée quand il y a quelque chose à dire. Avant, la ligne du
        /// boss n'était qu'une indication du bas de l'écran, la dernière de la liste : à un point sûr, « F : faire halte » passait devant, et
        /// pendant les trois minutes des signes rien ne restait affiché. <b>Décision de Damien du 17 décembre 2026</b> : le Grand Solitaire
        /// passe en premier ; l'événement du monde en cours (« En cours : … »), sinon la cicatrice ou la corruption, suit dans la même ligne
        /// (relecture indépendante de la PR #386 : ils ne disparaissent pas pendant la venue).
        /// </summary>
        public string? WorldStateLine => StateLineWith(HeroicLine);   // V3.24.4 : la course héroïque d'abord

        /// <summary>
        /// Essai du 21 décembre 2026 : <see cref="WorldStateLine"/> sans la course héroïque, quand celle-ci a son propre panneau
        /// (<see cref="HeroicRunNow"/>, <see cref="HudPart.Heroic"/>) : elle ne se mêle plus à l'état du monde.
        /// </summary>
        public string? WorldStateLineOnly => StateLineWith(null);

        private string? StateLineWith(string? run)
        {
            string? boss = WorldBossStatus, other = run ?? EventBanner ?? ScarLabel ?? CorruptionLabel;
            if (boss is null || other is null) return boss ?? other;
            if (boss != _stateLine.Boss || other != _stateLine.Other)   // refaite seulement quand l'une change (lue à chaque image)
                _stateLine = (boss, other, StateLine(boss, other));
            return _stateLine.Text;
        }

        private (string? Boss, string? Other, string? Text) _stateLine;

        /// <summary>V3.23.14 : séparateur de la ligne de l'état du monde (le boss, puis le reste).</summary>
        public const string StateSeparator = " · ";

        /// <summary>V3.23.14 : la ligne de l'état du monde : <paramref name="boss"/> d'abord, puis <paramref name="other"/> ; l'un ou l'autre seul s'il manque.</summary>
        public static string? StateLine(string? boss, string? other) => boss is null ? other : other is null ? boss : boss + StateSeparator + other;

        /// <summary>V3.23.12 : durée (temps serveur) pendant laquelle la ligne d'état dit une victoire sur un boss du monde.</summary>
        public const long VictoryStatusMs = 600_000;

        /// <summary>
        /// V3.23.12 (essai en jeu du 15 décembre 2026 : « aucun repère sur la mini-carte ») : un repère par boss du monde présent (qu'il marche
        /// ou qu'il combatte), à sa place, avec son nom ; aucun pendant les signes, ni une fois vaincu ou reparti.
        /// </summary>
        public IEnumerable<MapMarker> WorldBossMarkers()
        {
            if (World.WorldBosses is null || Indoors) yield break;
            // V3.23.14 (essai du 17 décembre 2026 : « rien sur la mini-carte » pendant les signes) : pendant les signes, un repère au point
            // d'émergence prévu (« Signes : Le Grand Solitaire ») ; ce point peut encore changer à l'apparition si quelqu'un s'y tient.
            foreach (WorldBossDefinition d in World.WorldBosses.Bosses)
                if (World.WorldBossNow(d.Id) is WorldBossEvent e && e.Stage == WorldBossStage.Signs)
                    yield return new MapMarker(MapMarkerKind.WorldBoss, Format("text.ui.worldboss.marker.signs", Text(d.Name)),
                        e.Site.Position.X.Raw / 10000.0, e.Site.Position.Z.Raw / 10000.0);
            foreach (WorldBossShown b in WorldBossesShown())
            {
                WorldBossDefinition? d = World.WorldBosses.Bosses.FirstOrDefault(x => x.Id == b.Boss);
                yield return new MapMarker(MapMarkerKind.WorldBoss, d is null ? b.Boss : Text(d.Name), b.X, b.Z);
            }
        }

        /// <summary>V3.23 : un objectif brisé par un boss du monde à portée de la touche d'action (à réparer).</summary>
        public WorldBossDamageSite? WorldBossDamageInReach => World.IsDefeated || Dialogue != null ? null : World.WorldBossDamageNear();

        /// <summary>V3.23 : l'indication devant la touche d'action pour une réparation (« Réparer la palissade (4 planches, 30 cuivre) »), ou null.</summary>
        public string? WorldBossRepairHint
        {
            get
            {
                if (!(WorldBossDamageInReach is WorldBossDamageSite d)) return null;
                return Format("text.ui.worldboss.repair_prompt", ObjectiveName(d), RepairCost(d));
            }
        }

        /// <summary>V3.23 : réparer l'objectif brisé à portée ; faux (avec un message) si refusé.</summary>
        public bool RepairWorldBossDamage()
        {
            if (!(WorldBossDamageInReach is WorldBossDamageSite d)) return false;
            WorldBossRepairRefusal refusal = World.RepairWorldBossDamage(d.Key);
            switch (refusal)
            {
                case WorldBossRepairRefusal.None:
                    _dirty = true;
                    Say("text.ui.worldboss.repaired", ObjectiveName(d));
                    return true;
                case WorldBossRepairRefusal.Missing:
                    Say("text.ui.worldboss.repair_missing", ObjectiveName(d), string.Join(", ", d.Missing.Select(MissingText)));
                    return false;
                case WorldBossRepairRefusal.UnderAssault:
                    Say("text.ui.worldboss.repair_refused.assault");
                    return false;
                default:
                    Say("text.ui.worldboss.repair_refused.not_near");
                    return false;
            }
        }

        private string ObjectiveName(WorldBossDamageSite d) => d.Name is null ? d.Objective : Text(d.Name);

        private string RepairCost(WorldBossDamageSite d)
        {
            var parts = new List<string>();
            if (d.Repair != null)
            {
                foreach (KeyValuePair<string, int> need in d.Repair.Items) parts.Add(need.Value.ToString(CultureInfo.InvariantCulture) + " × " + ItemName(need.Key));
                if (d.Repair.Money > 0) parts.Add(Format("text.ui.v323.companion.price", d.Repair.Money.ToString(CultureInfo.InvariantCulture)));
            }
            return string.Join(", ", parts);
        }

        private string MissingText(KeyValuePair<string, long> m) =>
            m.Key == "money" ? Format("text.ui.v323.companion.price", m.Value.ToString(CultureInfo.InvariantCulture)) : m.Value.ToString(CultureInfo.InvariantCulture) + " × " + ItemName(m.Key);


        /// <summary>V3.23 : les nouvelles des boss du monde de ce pas, en messages (signes, apparition, cible, assaut, objectifs, points faibles…).</summary>
        private void WorldBossMessages(WorldSession world)
        {
            if (world.WorldBosses is null) return;
            foreach (WorldBossNotice n in world.WorldBossNotices)
            {
                WorldBossDefinition? b = world.WorldBosses.Bosses.FirstOrDefault(x => x.Id == n.Boss);
                WorldBossEvent? e = b is null ? null : world.WorldBossEvents[world.WorldBosses.Bosses.ToList().IndexOf(b)];
                string target = e?.Target is null ? "" : Text("text.worldboss.target." + e.Target.Id);
                string minutes = e is null ? "0" : Math.Max(1, (e.RemainingMs + 59_999) / 60_000).ToString(CultureInfo.InvariantCulture);
                switch (n.Kind)
                {
                    case WorldBossNoticeKind.Signs:
                    case WorldBossNoticeKind.SignChanged:
                        // V3.23.5 : chaque signe (terre, ciel, animaux) est dit, avec sa direction et le temps avant l'apparition ; en grand.
                        string sign = n.Items.Count > 0 && n.Items[0].Length > 0 ? n.Items[0] : "ground";
                        string toward = e is null ? "" : Toward(e.Site.Position);
                        string left = e is null ? "3" : Math.Max(1, (e.AppearMs - e.NowMs + 59_999) / 60_000).ToString(CultureInfo.InvariantCulture);
                        Announce("text.ui.worldboss.sign." + sign, toward, left);
                        break;
                    case WorldBossNoticeKind.Appeared: Announce("text.ui.worldboss.appeared", minutes); break;
                    case WorldBossNoticeKind.TargetAnnounced: Announce("text.ui.worldboss.target", target, minutes); break;
                    case WorldBossNoticeKind.Assault: Announce("text.ui.worldboss.assault", target); break;
                    case WorldBossNoticeKind.ObjectiveDestroyed:
                        WorldBossObjective? o = e?.Target is null || e.ObjectivesDestroyed == 0 ? null : e.Target.Objectives[Math.Min(e.ObjectivesDestroyed, e.Target.Objectives.Count) - 1];
                        Say("text.ui.worldboss.objective_destroyed", o?.Name is null ? o?.Id ?? "" : Text(o.Name));
                        break;
                    case WorldBossNoticeKind.Defeated: Announce("text.ui.worldboss.defeated"); break;
                    // V3.23.12 (décision de Damien du 15 décembre 2026) : vaincu sans assez de coups du héros lui-même : aucun butin, dit pourquoi.
                    case WorldBossNoticeKind.NotEarned:
                        Say("text.ui.worldboss.not_earned", n.Items.Count > 0 ? n.Items[0] : "0", n.Items.Count > 1 ? n.Items[1] : "10");
                        break;
                    case WorldBossNoticeKind.Victorious: Announce("text.ui.worldboss.victorious", target); break;
                    case WorldBossNoticeKind.Engaged: Say("text.ui.worldboss.engaged"); break;
                    case WorldBossNoticeKind.Disengaged: if (e != null && e.IsFightable) Say("text.ui.worldboss.disengaged"); break;
                    case WorldBossNoticeKind.PhaseChanged: Say("text.ui.worldboss.phase"); break;
                    case WorldBossNoticeKind.Rewarded: Say("text.ui.worldboss.rewarded", string.Join(", ", n.Items.Select(ItemName))); break;
                    case WorldBossNoticeKind.WeakPointOpened:
                        if (b?.WeakPoints.FirstOrDefault(w => n.Items.Count > 0 && w.Id == n.Items[0]) is WorldBossWeakPoint open)
                            Say("text.ui.worldboss.weak_open", Text(open.Name), Text("text.ui.worldboss.arc." + ArcKey(open.Arc)));
                        break;
                    case WorldBossNoticeKind.WeakPointHit:
                        if (b?.WeakPoints.FirstOrDefault(w => n.Items.Count > 1 && w.Id == n.Items[0]) is WorldBossWeakPoint hit)
                            Say("text.ui.worldboss.weak_hit", Text(hit.Name), n.Items[1]);
                        break;
                }
            }
            GreetWorldBosses(world);
        }

        /// <summary>V3.23.14 : la venue en cours a été dite à l'ouverture de cette aventure (une fois).</summary>
        private bool _bossesGreeted;

        /// <summary>
        /// V3.23.14 (essai du 17 décembre 2026) : une partie ouverte (ou reprise) pendant une venue du Grand Solitaire déjà commencée et gardée
        /// dans la sauvegarde ne disait rien avant le signe suivant (l'avis des signes n'est donné qu'à la naissance de l'occurrence). Au
        /// premier pas où le temps serveur et la place du héros sont connus, si rien n'a encore été annoncé, la venue en cours est dite une
        /// fois, en grand : le signe du moment (avec sa direction), ou « il rôde », sa cible, l'assaut. Rien de plus aux portes et aux haltes
        /// (la même aventure continue).
        /// </summary>
        private void GreetWorldBosses(WorldSession world)
        {
            if (_bossesGreeted || world.WorldBosses is null || !(world.ServerMs is long) || !(Me is GroundVector)) return;
            _bossesGreeted = true;
            if (WorldBossAnnounced > 0) return;
            foreach (WorldBossDefinition b in world.WorldBosses.Bosses)
            {
                if (!(world.WorldBossNow(b.Id) is WorldBossEvent e)) continue;
                string minutes = Math.Max(1, (e.RemainingMs + 59_999) / 60_000).ToString(CultureInfo.InvariantCulture);
                string target = e.Target is null ? "" : Text("text.worldboss.target." + e.Target.Id);
                switch (e.Stage)
                {
                    case WorldBossStage.Signs:
                        Announce("text.ui.worldboss.sign." + WorldSession.SignKey(e.Sign), Toward(e.Site.Position),
                            Math.Max(1, (e.AppearMs - e.NowMs + 59_999) / 60_000).ToString(CultureInfo.InvariantCulture));
                        break;
                    case WorldBossStage.Roaming: Announce("text.ui.worldboss.resumed", Toward(e.Position), minutes); break;
                    case WorldBossStage.Announced: Announce("text.ui.worldboss.target", target, minutes); break;
                    case WorldBossStage.Assault: Announce("text.ui.worldboss.assault", target); break;
                }
            }
        }

        /// <summary>
        /// V3.23.5 (essai en jeu du 14 décembre 2026 : « aucun avis visible pendant les signes ») : grands avis du boss du monde (signes,
        /// apparition, cible, assaut, issue) depuis l'ouverture de l'aventure ; l'interface écrit le dernier (<see cref="LastWorldBossAnnounce"/>)
        /// en grand au-dessus du personnage, avec un grondement, en plus du message (qui ne reste que quelques secondes). Affichage seulement.
        /// </summary>
        public int WorldBossAnnounced { get; private set; }

        /// <summary>V3.23.5 : le texte du dernier grand avis du boss du monde (vide avant le premier).</summary>
        public string LastWorldBossAnnounce { get; private set; } = "";

        private void Announce(string key, params object[] args)
        {
            Say(key, args);
            WorldBossAnnounced++;
            LastWorldBossAnnounce = args.Length > 0 ? string.Format(CultureInfo.InvariantCulture, Text(key), args) : Text(key);
        }

        private (WorldBossSign Sign, string? Toward, long Minutes, string? Text) _signStatus;

        private static readonly string[] SignNameKeys =
            { "text.ui.worldboss.sign_name.ground", "text.ui.worldboss.sign_name.ground", "text.ui.worldboss.sign_name.sky", "text.ui.worldboss.sign_name.animals" };

        /// <summary>V3.23.5 : les huit directions, dans l'ordre des angles (est, puis sens inverse des aiguilles d'une montre).</summary>
        private static readonly string[] Directions = { "east", "northeast", "north", "northwest", "west", "southwest", "south", "southeast" };

        /// <summary>V3.23.5 : clé du texte de chaque direction (« near », « far » compris), faite une fois.</summary>
        private static readonly Dictionary<string, string> TowardKeys = Directions.Concat(new[] { "near", "far" })
            .ToDictionary(d => d, d => "text.ui.worldboss.toward." + d, StringComparer.Ordinal);

        /// <summary>
        /// V3.23.5 : direction d'un lieu vu du personnage (« au nord », « à l'est »…, huit directions, +z au nord ; « tout près » à moins de
        /// <see cref="NearMeters"/>) ; sans place du personnage (relecture indépendante de la PR #377), « au loin », sans direction.
        /// </summary>
        public string Toward(GroundVector at) => Text(TowardKeys[TowardKeyOf(at)]);

        private string TowardKeyOf(GroundVector at) =>
            Me is GroundVector me ? TowardKey((at.X.Raw - me.X.Raw) / 10000.0, (at.Z.Raw - me.Z.Raw) / 10000.0) : "far";

        /// <summary>V3.23.5 : en deçà (m), le lieu est « tout près ».</summary>
        public const double NearMeters = 40;

        /// <summary>V3.23.5 : clé de la direction (dx vers l'est, dz vers le nord, en mètres) : « near », « east », « northeast »… (règle pure, sans allocation).</summary>
        public static string TowardKey(double dx, double dz)
        {
            if (dx * dx + dz * dz < NearMeters * NearMeters) return "near";
            int sector = (int)Math.Round(Math.Atan2(dz, dx) / (Math.PI / 4));
            return Directions[((sector % 8) + 8) % 8];
        }

        private static string ArcKey(WeakPointArc arc) => arc == WeakPointArc.Rear ? "rear" : arc == WeakPointArc.Flank ? "flank" : "front";
    }
}
