namespace EdS.Data.Tests;

/// <summary>
/// V3.05 (3e partie, herbe) : l'herbe préparée en approchant d'une porte doit être celle que le décor demandera (même filtre, même clé,
/// même hauteur du sol) et un calcul en cours doit être repris, pas doublé. Le décor est un script Unity : vérifié dans ses sources.
/// </summary>
[Trait("Category", "Runtime")]
public sealed class V305HerbePrepareeTests
{
    private static string Game(string file) =>
        File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", file));

    [Fact]
    public void Meme_filtre_meme_cle_et_meme_tablier_que_le_decor()
    {
        string view = Game("SpaceView.cs");
        // Un seul filtre pour le décor et pour la préparation.
        Assert.Contains("StyleGrass.Begin(minX, minZ, maxX, maxZ, GrassFilter(_shapes, _fields, square, sq, rivers, banks, _spots, _roads, _treeMap),", view, StringComparison.Ordinal);
        Assert.Contains("StyleGrass.Prepare(minX, minZ, maxX, maxZ, GrassFilter(shapes, fields, square, sq, rivers, banks, new SpotGrid(Spots(space)), roads, map),", view, StringComparison.Ordinal);
        // Même clé : signature de la carte, nombre de champs et de rivières.
        Assert.Contains("_treeMap.Signature + \"|\" + _fields.Count + \"|\" + _rivers.Count + \"|\" + StyleWorld.GroundVersion", view, StringComparison.Ordinal);
        Assert.Contains("map.Signature + \"|\" + fields.Count + \"|\" + riverPoints.Count + \"|\" + StyleWorld.GroundVersion", view, StringComparison.Ordinal);
        Assert.Contains("_treeMap = map;", view, StringComparison.Ordinal);
        // Même tablier du pont que celui posé par le décor, même place pavée.
        Assert.Contains("(float x0, float z0, float x1, float z1, float rise) = DeckOf(space);", view, StringComparison.Ordinal);
        Assert.Contains("StyleWorld.StandHeightFor(relief, deck.X0, deck.Z0, deck.X1, deck.Z1, deck.Rise)", view, StringComparison.Ordinal);
        Assert.Contains("(_hasSquare, _squareBounds) = SquareOf(_bourg);", Game("SpaceView.Bourg.cs"), StringComparison.Ordinal);
        Assert.Contains("(bool square, var sq) = SquareOf(map.Bourg);", view, StringComparison.Ordinal);
        Assert.Contains("_bourg = map != null ? map.Bourg :", view, StringComparison.Ordinal);
        // La hauteur du décor et celle de la préparation ont la même formule.
        Assert.Contains("StandHeightNow() => StandHeightFor(_relief, _deckX0, _deckZ0, _deckX1, _deckZ1, _deckRise);", Game("StyleWorld.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void Un_calcul_en_cours_est_repris_et_garde_une_seule_fois()
    {
        string grass = Game("StyleGrass.cs");
        Assert.Contains("return new GrassJob(grass, kept, compute, pending ?? (background ? System.Threading.Tasks.Task.Run(compute) : null));", grass, StringComparison.Ordinal);
        Assert.Contains("if (CachedKeys[i] == kept) return false;", grass, StringComparison.Ordinal);
        Assert.Contains("if (Remember(_kept, cells) && !fromDisk) SaveToDisk(_kept, cells);", grass, StringComparison.Ordinal);
        Assert.Contains("Pending.Clear();   // V3.05 (3e partie)", grass, StringComparison.Ordinal);
        string prep = Game("ArrivalPrep.cs");
        Assert.Contains("_grass = SpaceView.PrepareGrass(_map, _prepared.Relief);", prep, StringComparison.Ordinal);
        Assert.Contains("_grass?.Abandon();", prep, StringComparison.Ordinal);
    }
}
