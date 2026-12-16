using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Zones;
using EdS.Domain.Space;
using EdS.World;

namespace EdS.Runtime
{
    /// <summary>
    /// V3.23.13 (demande de Damien du 15 décembre 2026 : « Fait mâchefer » ; constat en jeu : Mâchefer debout dans l'herbe près du poste du
    /// capitaine, aucune cage autour de lui) : la cage de la garde, sur la place du village, autour de la place de Mâchefer (−5 ; −11). Ses
    /// quatre côtés de barreaux sont des obstacles bas de la zone (<c>scenarios/zones/vallons.json</c>, contenu 0.19.0) : ils arrêtent la marche
    /// (on n'entre pas dans la cage) mais pas la vue (on voit et on vise à travers les barreaux). Dedans, 1,1 m de chaque côté de Mâchefer
    /// (sa place garde le dégagement d'un personnage, 0,5 m) ; dehors, le personnage tient au plus près à 1,8 m de lui, toujours à portée de
    /// parole (3 m) : on lui parle depuis l'extérieur, la porte fermée. La porte est à l'est, vers le poste du capitaine.
    /// <para>Après le verdict du procès (<c>fact.v323.machefer.verdict</c>), « la cage est vide » (MONDE.md) : elle reste, vide, porte
    /// ouverte ; vide aussi (porte ouverte) tant que Mâchefer n'y a pas été mis (abattu, ou pas encore livré). Mâchefer n'a pas d'emploi du
    /// temps : sa place est toujours le centre de la cage.</para>
    /// </summary>
    public static class GuardCage
    {
        /// <summary>Centre de la cage : la place de Mâchefer (<c>npc.machefer</c>, story.json).</summary>
        public const double X = -5.0, Z = -11.0;

        /// <summary>Demi-côté intérieur (m) : du centre au bord intérieur des barreaux.</summary>
        public const double Inner = 1.1;

        /// <summary>Demi-côté extérieur (m) : du centre au bord extérieur des barreaux (obstacles de 0,2 m d'épaisseur).</summary>
        public const double Outer = 1.3;

        /// <summary>Hauteur (m) des barreaux, du socle à la traverse du haut ; le toit est au-dessus.</summary>
        public const double BarHeight = 2.3;

        /// <summary>Porte : sur le côté est, centrée sur la cage, de cette largeur (m) ; ses gonds au nord, elle s'ouvre vers l'extérieur.</summary>
        public const double DoorWidth = 1.0;

        /// <summary>PNJ enfermé, quête du procès et fait du verdict.</summary>
        public const string Npc = "npc.machefer", Quest = "quest.v323.proces_de_machefer", VerdictFact = "fact.v323.machefer.verdict";

        /// <summary>Préfixe des obstacles de la cage (les quatre côtés de barreaux).</summary>
        public const string Prefix = "cage_garde_";

        /// <summary>Les quatre côtés de barreaux : identifiant d'obstacle et emprise [minX, maxX] × [minZ, maxZ] (mètres de la zone).</summary>
        public static readonly IReadOnlyList<(string Id, double MinX, double MinZ, double MaxX, double MaxZ)> Bars = new[]
        {
            (Prefix + "nord", X - Outer, Z + Inner, X + Outer, Z + Outer),
            (Prefix + "sud", X - Outer, Z - Outer, X + Outer, Z - Inner),
            (Prefix + "ouest", X - Outer, Z - Inner, X - Inner, Z + Inner),
            (Prefix + "est", X + Inner, Z - Inner, X + Outer, Z + Inner),
        };

        /// <summary>L'obstacle <paramref name="id"/> est un côté de la cage (dessiné par la vue de la cage, pas par le décor des obstacles).</summary>
        public static bool IsBar(string id) => id != null && id.StartsWith(Prefix, StringComparison.Ordinal);

        /// <summary>Le point (x, z) est dans la cage (en deçà du bord intérieur des barreaux).</summary>
        public static bool Inside(double x, double z) => Math.Abs(x - X) < Inner && Math.Abs(z - Z) < Inner;

        /// <summary>La zone <paramref name="zone"/> a la cage (ses quatre côtés parmi ses obstacles).</summary>
        public static bool In(ZoneDefinition zone) =>
            zone?.Setup.Space is CombatSpace space && Bars.All(b => space.Obstacles.Any(o => o.Id == b.Id));
    }

    /// <summary>V3.23.13 : état de la cage de la garde à montrer : Mâchefer dedans (porte fermée, cadenas) ou vide (porte ouverte).</summary>
    public readonly struct GuardCageState
    {
        public GuardCageState(bool occupied, bool verdict)
        {
            Occupied = occupied;
            Verdict = verdict;
        }

        /// <summary>Mâchefer est dans la cage (livré au capitaine, avant le verdict).</summary>
        public bool Occupied { get; }

        /// <summary>Le verdict du procès est rendu (Mâchefer est parti : exil ou carrière).</summary>
        public bool Verdict { get; }

        /// <summary>Porte ouverte : la cage est vide.</summary>
        public bool DoorOpen => !Occupied;
    }

    public sealed partial class AdventureSession
    {
        private (ZoneDefinition? Zone, bool Has) _guardCage;

        /// <summary>V3.23.13 : la cage de la garde est dans la zone en cours (la zone de l'histoire, dehors, avec ses obstacles).</summary>
        public bool GuardCageHere
        {
            get
            {
                if (!World.InStoryZone || _zone.Indoor) return false;
                if (!ReferenceEquals(_guardCage.Zone, _zone)) _guardCage = (_zone, GuardCage.In(_zone));
                return _guardCage.Has;
            }
        }

        /// <summary>
        /// V3.23.13 : état de la cage (null hors de sa zone) : occupée tant que Mâchefer est dans le monde (livré, avant le verdict : sa
        /// présence sous conditions, <see cref="WorldSession.NpcAway"/>), vide et ouverte sinon (après le verdict, ou s'il n'a jamais été livré).
        /// </summary>
        public GuardCageState? GuardCageNow()
        {
            if (!GuardCageHere) return null;
            if (!(World.Narrative is Narrative story) || !story.Book.HasNpc(GuardCage.Npc)) return new GuardCageState(false, false);
            return new GuardCageState(!World.NpcAway(story.Book.Npc(GuardCage.Npc)), story.Knows(GuardCage.VerdictFact));
        }
    }
}
