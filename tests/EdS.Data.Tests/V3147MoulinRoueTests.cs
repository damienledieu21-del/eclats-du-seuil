using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Runtime;
using static EdS.Data.Tests.ScenarioTestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.14.7 (essai en jeu du 11 décembre 2026, après la V3.14.6) : le moulin avait sa façade (porte) à l'ouest et sa roue sur le mur sud,
/// face au pont, la rivière le long de son mur est : la roue n'était toujours pas dans la rivière. La roue du modèle est à droite de sa
/// façade vue de dehors : façade au sud, elle est à l'est, dans <c>riviere_nord</c>. La porte passe sur la façade sud (la grand-rue) ; la
/// roue et l'eau du bief tournent et coulent dans le sens de la rivière (vers le sud). Affichage et places seulement : aucune règle du
/// moteur ne change. Position calculée comme la vue la pose (<c>SpaceView.OwnPiece</c>, <c>PlaceModel</c>, <c>SnapPart</c>), sans Unity.
/// </summary>
[Trait("Category", "World")]
public sealed class V3147MoulinRoueTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "eds_v3147_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private AdventureMap Map()
    {
        AdventureSession a = AdventureSession.Load(DataDirectory, Path.Combine(AppContext.BaseDirectory, "scenarios"), Path.Combine(_folder, "partie.json"));
        a.Advance(0.05);
        return a.Map;
    }

    private static (double MinX, double MaxX, double MinZ, double MaxZ) Box(SpaceObstacle o) =>
        (o.Points.Min(p => p.X.Raw / 10000.0), o.Points.Max(p => p.X.Raw / 10000.0), o.Points.Min(p => p.Z.Raw / 10000.0), o.Points.Max(p => p.Z.Raw / 10000.0));

    /// <summary>
    /// Point (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>) du repère d'Unity du modèle du moulin (relatif à son pivot)
    /// posé dans le monde comme <c>SpaceView</c> le pose : le modèle décalé de −<see cref="TownModels.OwnFootCenter"/> dans le repère tourné
    /// (<see cref="TownModels.OwnFit"/>, échelle 1) dont l'origine est au centre de l'obstacle.
    /// </summary>
    private static (double X, double Y, double Z) Place(double cx, double cz, (int X, int Z) facing, double x, double y, double z)
    {
        (double fx, double fz) = TownModels.OwnFootCenter("moulin_vallons");
        return TownModels.OwnPlace(cx, cz, facing, x - fx, y, z - fz);
    }

    [Fact]
    public void La_roue_du_moulin_tourne_dans_la_riviere_facade_au_sud()
    {
        AdventureMap map = Map();
        var mill = Box(map.Obstacles.Single(o => o.Id == "moulin"));
        var river = Box(map.Obstacles.Single(o => o.Id == "riviere_nord"));
        Assert.Equal((-0.5, 5.5, 6.0, 12.0), mill);
        Assert.Equal((4.0, 7.0), (river.MinX, river.MaxX));
        // La façade réellement posée (SpaceView.OwnPiece) : vers la porte (TownRules.FacingOf), puis les exceptions de l'atelier (aucune ici).
        (int X, int Z) facing = TownModels.OwnFacing("moulin", TownRules.FacingOf("moulin", mill.MinX, mill.MinZ, mill.MaxX, mill.MaxZ, map.Roads, map.Doors));
        Assert.Equal((0, -1), facing);
        // La règle générale des façades le dit aussi : la grand-rue, au sud, est la route la plus proche.
        Assert.Equal((0, -1), TownRules.Facing(mill.MinX, mill.MinZ, mill.MaxX, mill.MaxZ, map.Roads));
        double cx = (mill.MinX + mill.MaxX) / 2, cz = (mill.MinZ + mill.MaxZ) / 2;
        // Centre des rendus de la roue (SnapPart) : dans la rivière, à 0,84 m de la berge ouest.
        var at = TownModels.OwnPartCenter("moulin_vallons", "roue")!.Value;
        var wheel = Place(cx, cz, facing, at.X, at.Y, at.Z);
        Assert.Equal((4.835, 9.0), (Math.Round(wheel.X, 6), Math.Round(wheel.Z, 6)));
        Assert.InRange(wheel.X, river.MinX, river.MaxX);
        Assert.InRange(wheel.Z, river.MinZ, river.MaxZ);
        // La roue entière (X 2,22 – 3,45 de l'export, rayon 1,75 le long de l'axe avant-arrière du modèle) dans l'eau.
        foreach (double x in new[] { -2.22, -3.45 })
            foreach (double z in new[] { -TownModels.MillWheelRadius, TownModels.MillWheelRadius })
            {
                var rim = Place(cx, cz, facing, x, at.Y, z);
                Assert.InRange(rim.X, river.MinX, river.MaxX);
                Assert.InRange(rim.Z, Math.Max(river.MinZ, mill.MinZ), Math.Min(river.MaxZ, mill.MaxZ));
            }
        // Son axe (x du modèle) va d'ouest en est : son plan contient l'axe nord-sud, celui de la rivière.
        var axisEnd = Place(cx, cz, facing, at.X + 1, at.Y, at.Z);
        Assert.Equal(0.0, Math.Round(axisEnd.Z - wheel.Z, 9));
        Assert.Equal(0.0, Math.Round((axisEnd.X - wheel.X) * TownModels.ValleyRiverFlow.X + (axisEnd.Z - wheel.Z) * TownModels.ValleyRiverFlow.Z, 9));
        // Le corps (murs X −2,20 – 2,20 recentrés) reste sur la berge ouest : son mur est en x 4,20, la roue juste derrière.
        double east = Place(cx, cz, facing, -2.2, 0, 0).X, west = Place(cx, cz, facing, 2.2, 0, 0).X;
        Assert.Equal((4.2, -0.2), (Math.Round(east, 6), Math.Round(west, 6)));
        Assert.True(east - river.MinX <= 0.25 && (east - west) - (east - river.MinX) > 4);
        // Avant (façade à l'ouest, V3.14.6), la même roue tombait au sud du moulin, hors de la rivière.
        var before = Place(cx, cz, (-1, 0), at.X, at.Y, at.Z);
        Assert.True(before.X < river.MinX && before.Z < mill.MinZ + 1.0);
    }

    [Fact]
    public void La_porte_est_sur_la_facade_sud_au_milieu_du_corps_et_Odile_y_est_attendue()
    {
        AdventureMap map = Map();
        var mill = Box(map.Obstacles.Single(o => o.Id == "moulin"));
        MapDoor door = map.Doors.Single(d => d.Id == "porte_moulin_interieur");
        Assert.Equal(("moulin", 2.0, 5.2), (door.Building, door.X, door.Z));
        Assert.Equal((0, -1), TownRules.DoorSide(mill.MinX, mill.MinZ, mill.MaxX, mill.MaxZ, door.X, door.Z));
        Assert.Equal(0.8, Math.Round(mill.MinZ - door.Z, 6));
        // Au milieu du corps (x −0,20 à 4,20), loin de la roue (x 4,22 à 5,45).
        Assert.Equal(2.0, Math.Round((Place(2.5, 9, (0, -1), -2.2, 0, 0).X + Place(2.5, 9, (0, -1), 2.2, 0, 0).X) / 2, 6));
        // Le PNJ attendu prend F devant la porte : la place de jour d'Odile (−8 ; 3) à 10,24 m, plus la portée de la porte (2 m).
        double odile = Math.Sqrt(Math.Pow(door.X + 8, 2) + Math.Pow(door.Z - 3, 2));
        Assert.True(odile + AdventureSession.DoorRange.Raw / 1e4 <= AdventureSession.QuestTalkNear.Raw / 1e4);
        Assert.Equal(Fixed.FromRatio(25, 2), AdventureSession.QuestTalkNear);
        // Le chemin du moulin reprend ses points d'avant la V3.14.6.
        StyleRoad path = map.Roads.Single(r => r.Id == "chemin_du_moulin");
        Assert.Equal(new[] { (-9.0, 1.0), (-10.0, 8.0), (-9.0, 13.0), (-3.0, 17.0), (-3.0, 24.0) }, path.Points.Take(5).Select(p => (p.X, p.Z)));
    }

    [Fact]
    public void La_roue_et_l_eau_du_bief_vont_dans_le_sens_de_la_riviere()
    {
        // La rivière des Vallons coule vers le sud (de la cascade au grand lac).
        Assert.Equal((0.0, -1.0), TownModels.ValleyRiverFlow);
        // Façade au sud : le courant du modèle (vers son arrière) irait vers le nord, contre la rivière : à l'envers. Façade à l'ouest (bief
        // qui se jette dans la rivière, en travers) ou au nord (même sens) : dans le sens du modèle.
        Assert.Equal(-1, TownModels.MillFlowSign((0, -1), TownModels.ValleyRiverFlow));
        Assert.Equal(1, TownModels.MillFlowSign((-1, 0), TownModels.ValleyRiverFlow));
        Assert.Equal(1, TownModels.MillFlowSign((1, 0), TownModels.ValleyRiverFlow));
        Assert.Equal(1, TownModels.MillFlowSign((0, 1), TownModels.ValleyRiverFlow));
        Assert.Equal(TownModels.MillWheelDegreesPerSecond, TownModels.MillWheelDegreesPerSecondFor(1));
        Assert.Equal(-TownModels.MillWheelDegreesPerSecond, TownModels.MillWheelDegreesPerSecondFor(-1));
        // L'aube du bas, façade au sud, après un instant : elle avance vers le sud du monde, comme l'eau.
        (int X, int Z) facing = (0, -1);
        int sign = TownModels.MillFlowSign(facing, TownModels.ValleyRiverFlow);
        var low = TownModels.MillWheelTurn(TownModels.MillWheelDegreesPerSecondFor(sign) * 0.1, -TownModels.MillWheelRadius, 0.0);
        var before = TownModels.OwnPlace(0, 0, facing, 0, -TownModels.MillWheelRadius, 0);
        var after = TownModels.OwnPlace(0, 0, facing, 0, low.Y, low.Z);
        double moved = after.Z - before.Z;
        Assert.True(moved < 0 && Math.Sign(moved) == Math.Sign(TownModels.ValleyRiverFlow.Z));
        Assert.Equal(TownModels.MillWaterSpeed * 0.1, -moved, 3);
        // L'eau du bief : v croît le long du courant du modèle (vers le nord ici) ; à l'envers, son décalage croît dans [0 ; 1[, la texture
        // descend vers les v plus petits, donc vers le sud.
        Assert.Equal(0.0, TownModels.MillWaterOffset(0, -1));
        Assert.Equal(0.7, TownModels.MillWaterOffset(1.0, -1), 9);
        Assert.Equal(-0.7, TownModels.MillWaterOffset(1.0, 1), 9);
        Assert.Equal(TownModels.MillWaterOffset(2.0), TownModels.MillWaterOffset(2.0, 1));
        for (double t = 0; t < 30; t += 0.37) Assert.InRange(TownModels.MillWaterOffset(t, -1), 0.0, 1.0 - 1e-12);
        Assert.True(TownModels.MillWaterOffset(0.5, -1) > TownModels.MillWaterOffset(0.2, -1));
        // La vue donne ce sens à la roue et à l'eau du moulin, d'après la façade posée.
        string game = Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game");
        string view = File.ReadAllText(Path.Combine(game, "SpaceView.cs"));
        Assert.Contains("turn.Sign = TownModels.MillFlowSign(facing, TownModels.ValleyRiverFlow);", view, StringComparison.Ordinal);
        Assert.Equal(2, view.Split("OwnParts(own, model, facing);").Length - 1);
        string turn = File.ReadAllText(Path.Combine(game, "MillTurn.cs"));
        Assert.Contains("TownModels.MillWheelDegreesPerSecondFor(Sign)", turn, StringComparison.Ordinal);
        Assert.Contains("TownModels.MillWaterOffset(_time, Sign)", turn, StringComparison.Ordinal);
    }
}
