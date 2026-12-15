using System;
using System.Collections.Generic;
using System.Linq;
using EdS.Data.Fishing;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.World;

namespace EdS.Runtime
{
    /// <summary>V3.23.10 : sorte d'une silhouette de la mise en scène (corps humain, ou chien).</summary>
    public enum FigureKind
    {
        Person,
        Dog,
    }

    /// <summary>
    /// V3.23.10 (essai en jeu du 15 décembre 2026) : une silhouette du décor que le cœur place et que l'affichage dessine : le juge du concours
    /// de pêche derrière sa table, les pêcheurs rivaux à leur poste pendant le concours, Brisecanne au chenil de la ferme (ou qui suit le
    /// personnage pendant son dressage). Ce n'est pas un combattant ni un PNJ de l'histoire : on ne la vise pas, on ne lui parle pas (le juge
    /// répond par la touche d'action, à sa table). Unités : mètres de la zone.
    /// </summary>
    public sealed class StageFigure
    {
        /// <summary>Identifiant stable (« figure.juge_concours », « figure.rival.fulbert », « figure.brisecanne »).</summary>
        public string Id { get; }

        /// <summary>Nom à montrer au-dessus d'elle (traduit).</summary>
        public string Name { get; }

        public FigureKind Kind { get; }

        /// <summary>Identifiant d'habillage (celui d'un combattant pour Brisecanne : le même corps que le compagnon qu'il deviendra).</summary>
        public string Look { get; }

        public double X { get; }
        public double Z { get; }

        /// <summary>Point vers lequel elle regarde (le lac, la table, la cour de la ferme).</summary>
        public double FaceX { get; }
        public double FaceZ { get; }

        /// <summary>Elle suit le personnage (Brisecanne pendant son dressage) : sa place est alors celle du personnage.</summary>
        public bool Follows { get; }

        internal StageFigure(string id, string name, FigureKind kind, string look, double x, double z, double faceX, double faceZ, bool follows = false)
        {
            Id = id;
            Name = name;
            Kind = kind;
            Look = look;
            X = x;
            Z = z;
            FaceX = faceX;
            FaceZ = faceZ;
            Follows = follows;
        }
    }

    /// <summary>
    /// V3.23.10 (décision de Damien : Brisecanne se rencontre au chenil de la ferme avec une quête d'entraînement) : le chenil de la ferme des
    /// champs, à côté de la porte de la maison paysanne (dans le dégagement de la porte : aucun champ cultivé n'y est posé), et la place de
    /// Brisecanne devant lui. Décor seulement, sans obstacle (aucun format ne change). Vérifié par les tests : hors des obstacles de la zone,
    /// dans le lieu « champs ».
    /// </summary>
    public static class FarmKennel
    {
        /// <summary>Centre du chenil (niche et enclos), au nord-est de la porte de la maison paysanne (−66,2 ; −49).</summary>
        public const double X = -64.5, Z = -46.0;

        /// <summary>Place de Brisecanne, couché devant la niche, tourné vers la cour.</summary>
        public const double DogX = -64.5, DogZ = -47.3;

        /// <summary>Quête du dressage et fait du recrutement (le chien rejoint la troupe).</summary>
        public const string Quest = "quest.v323.dressage_de_brisecanne", Fact = "fact.v323.compagnon.brisecanne", Companion = "companion.brisecanne";
    }

    /// <summary>
    /// V3.23.10 : places des silhouettes du concours de pêche du lac. Le juge se tient derrière sa table (au nord, côté terre), tourné vers le
    /// lac. Seuls les rivaux qui ne sont pas déjà un PNJ ailleurs à cette heure se montrent : Fulbert (au ponton de l'ouest) et Perrine, la
    /// lavandière (à la rive est) ; frère Anselme est à l'autel de la chapelle et le petit Jeannot pourrait être l'apprenti de la mercerie
    /// (question posée à Damien dans la PR) : les montrer au lac ferait deux fois la même personne, comme Gaspard.
    /// </summary>
    public static class ContestStage
    {
        /// <summary>Écart du juge derrière le centre de sa table (mètres, vers le nord).</summary>
        public const double JudgeBehind = 0.9;

        /// <summary>Rivaux montrés : texte du nom, poste, place (à 2,9 m du poste, sur la rive, hors de l'eau).</summary>
        public static readonly IReadOnlyList<(string Name, string Spot, double X, double Z)> ShownRivals = new[]
        {
            ("text.fishing.contest.rival.fulbert", "ponton_ouest", -10.5, -51.5),
            ("text.fishing.contest.rival.perrine", "rive_est", 21.5, -51.5),
        };
    }

    public sealed partial class AdventureSession
    {
        private (WorldSession? World, long Tick, IReadOnlyList<StageFigure> Figures) _figures = (null, -1, Array.Empty<StageFigure>());

        /// <summary>
        /// V3.23.10 : les silhouettes à montrer en ce moment dans la zone (vide hors de la zone de l'histoire) ; calculées une fois par tick de
        /// la session. Le juge du concours est là tout le jour du concours ; les rivaux montrés pendant les heures du concours ; Brisecanne
        /// au chenil tant que son dressage n'a pas commencé, sur les talons du personnage pendant le dressage, nulle part une fois recruté
        /// (c'est le compagnon qui se montre).
        /// </summary>
        public IReadOnlyList<StageFigure> StageFigures()
        {
            long tick = World.Zone.Engine.CurrentTick;
            if (!ReferenceEquals(_figures.World, World) || _figures.Tick != tick) _figures = (World, tick, ComputeFigures());
            return _figures.Figures;
        }

        /// <summary>V3.23.10 : le chenil de la ferme est dans la zone en cours (la zone de l'histoire, dehors).</summary>
        public bool KennelHere => World.InStoryZone && !_zone.Indoor && _zone.Places.Any(p => p.Id == "champs");

        private IReadOnlyList<StageFigure> ComputeFigures()
        {
            if (!World.InStoryZone || _zone.Indoor) return Array.Empty<StageFigure>();
            var list = new List<StageFigure>();
            if (World.FishingBook?.Contest is FishingContest contest && World.FishingContestNow is FishingContestView view && view.Today)
            {
                double jx = Meters(contest.Judge.X), jz = Meters(contest.Judge.Z);
                list.Add(new StageFigure("figure.juge_concours", Text("text.v32310.contest.judge_name"), FigureKind.Person, "juge_concours",
                    jx, jz + ContestStage.JudgeBehind, jx, jz - 10));
                if (view.Open && World.FishingBook is FishingBook book)
                    foreach ((string name, string spotId, double x, double z) in ContestStage.ShownRivals)
                    {
                        FishingSpot? spot = book.Spots.FirstOrDefault(s => s.Id == spotId);
                        if (spot is null || !contest.Spots.Contains(spotId)) continue;
                        string key = name.Substring(name.LastIndexOf('.') + 1);
                        // Tournés vers l'eau : du poste, à l'opposé de leur place.
                        double sx = Meters(spot.Position.X), sz = Meters(spot.Position.Z);
                        list.Add(new StageFigure("figure.rival." + key, Text(name), FigureKind.Person, "rival_" + key, x, z, 2 * sx - x, 2 * sz - z));
                    }
            }
            if (KennelHere && World.Narrative is EdS.World.Narrative story && !story.Knows(FarmKennel.Fact)
                && World.Companions.Find(FarmKennel.Companion) is null && World.Companions.FindFormer(FarmKennel.Companion) is null)
            {
                string name = Text("text.v32310.kennel.dog_name");
                if (story.IsActive(FarmKennel.Quest))
                {
                    // Sur les talons du personnage (l'affichage le place derrière lui) ; sa place est celle du personnage, s'il est là.
                    (double x, double z) = Me is GroundVector me ? (Meters(me.X), Meters(me.Z)) : (FarmKennel.DogX, FarmKennel.DogZ);
                    list.Add(new StageFigure("figure.brisecanne", name, FigureKind.Dog, "brisecanne", x, z, x, z, follows: true));
                }
                else if (!story.IsDone(FarmKennel.Quest))
                    list.Add(new StageFigure("figure.brisecanne", name, FigureKind.Dog, "brisecanne", FarmKennel.DogX, FarmKennel.DogZ, FarmKennel.DogX, FarmKennel.DogZ - 5));
            }
            return list;
        }
    }
}
