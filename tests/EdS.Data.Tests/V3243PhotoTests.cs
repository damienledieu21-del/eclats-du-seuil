using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using EdS.Data.Exploration;
using EdS.Data.Json;
using EdS.Data.Saves;
using EdS.Data.Validation;
using EdS.Data.Zones;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.Runtime;
using EdS.Tools.Saves;
using EdS.World;
using Xunit;
using static EdS.Data.Tests.V11TestData;

namespace EdS.Data.Tests;

/// <summary>
/// V3.24.3 (décision de Damien du 19 décembre 2026, mode photo et cartes postales) : la liste déterministe des points de vue des Vallons et
/// la règle pure de la carte postale (place, sens de la vue en entiers, moment, saison, temps) ; la sauvegarde v42
/// (<c>character.exploration.postcards</c>) : aller-retour, ancienne sauvegarde lue et mise à jour, champ refusé avant 42, refus de forme ;
/// la session (refus atomiques, rien en combat) ; l'affichage sans Unity (bornes de la caméra libre, filtres, poses, fichiers, peintures
/// livrées, textes, touches) ; le lieu d'essai « photo ».
/// </summary>
[Trait("Category", "World")]
public sealed class V3243PhotoTests
{
    private static GroundVector G(double x, double z) => new(Fixed.FromRaw((long)Math.Round(x * 10000)), Fixed.FromRaw((long)Math.Round(z * 10000)));

    private static PostcardSpot Spot(string id) => Postcards.Of(id) ?? throw new ArgumentException(id);

    /// <summary>Direction de <paramref name="from"/> vers la cible du point de vue, tournée de <paramref name="degrees"/> degrés.</summary>
    private static GroundVector Toward(PostcardSpot s, GroundVector from, double degrees = 0, double length = 1)
    {
        double dx = (s.Target.X.Raw - from.X.Raw) / 1e4, dz = (s.Target.Z.Raw - from.Z.Raw) / 1e4;
        double a = Math.Atan2(dx, dz) + degrees * Math.PI / 180;
        return G(Math.Sin(a) * length, Math.Cos(a) * length);
    }

    // --- Liste des points de vue ---------------------------------------------------------------------------------------------

    [Fact]
    public void Une_vingtaine_de_points_de_vue_aux_places_libres_avec_textes_et_peintures_livrees()
    {
        IReadOnlyList<PostcardSpot> all = Postcards.All;
        Assert.InRange(all.Count, 20, SavedExploration.MaxPostcards);
        Assert.Equal(all.Count, all.Select(s => s.Id).Distinct().Count());
        ZoneDefinition vallons = GrandeCarteLieux.Vallons.Value;
        CombatSpace space = vallons.Setup.Space!;
        var walls = new ObstacleIndex(space.Obstacles.Select(o => new ConvexPolygon(o.Points)).ToArray());
        long r = ZoneValidator.CharacterRadius.Raw;
        string resources = Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Interface", "Resources");
        foreach (PostcardSpot s in all)
        {
            Assert.True(SavedExploration.IsPostcardId(s.Id), s.Id);
            Assert.Equal("zone.vallons", s.Zone);
            // Dans les bornes de la région, hors de tout obstacle (le héros peut s'y tenir), et le point de vue se trouve à sa place.
            Assert.True(s.Position.X.Raw - r >= space.Min.X.Raw && s.Position.X.Raw + r <= space.Max.X.Raw
                && s.Position.Z.Raw - r >= space.Min.Z.Raw && s.Position.Z.Raw + r <= space.Max.Z.Raw, s.Id);
            Assert.False(walls.AnyOverlapsCircle(s.Position.X.Raw, s.Position.Z.Raw, r), s.Id + " : dans un obstacle");
            Assert.Same(s, Postcards.At(s.Zone, s.Position));
            Assert.True(Postcards.ConeCos(s.Cone) > 0, s.Id);
            Assert.All(s.Phases, p => Assert.Contains(p, ExplorationValidator.Phases));
            Assert.All(s.Seasons, p => Assert.Contains(p, ExplorationValidator.SeasonIds));
            Assert.All(s.Weather, p => Assert.Contains(p, ExplorationValidator.WeatherIds));
            // Textes : nom, légende, indice.
            foreach (string key in new[] { s.NameKey, s.CaptionKey, s.ClueKey }) Assert.True(Texts.Has(key), key);
            // Illustration : une peinture déjà livrée, aux deux tailles (aucune dépense).
            foreach (DeviceTier tier in new[] { DeviceTier.Phone, DeviceTier.Full })
                Assert.True(File.Exists(Path.Combine(resources, PhotoRules.PaintingPath(s.Painting, tier) + ".jpg")), s.Id + " " + tier);
        }
        // Deux points de vue ne se chevauchent pas (chaque photo vaut au plus une carte).
        foreach (PostcardSpot a in all)
            foreach (PostcardSpot b in all.Where(b => !ReferenceEquals(a, b)))
            {
                double d = Math.Sqrt(Math.Pow((a.Position.X.Raw - b.Position.X.Raw) / 1e4, 2) + Math.Pow((a.Position.Z.Raw - b.Position.Z.Raw) / 1e4, 2));
                Assert.True(d > a.Radius + b.Radius, a.Id + " / " + b.Id);
            }
        // Au moins un point de vue sans condition (le lieu d'essai), et ceux du plan : le col à l'aube, la cascade gelée, le lac la nuit,
        // le Bourg depuis l'abbaye.
        Assert.Contains(all, s => s.Phases.Count == 0 && s.Seasons.Count == 0 && s.Weather.Count == 0);
        Assert.Equal(new[] { "dawn" }, Spot("col_au_lever").Phases);
        Assert.Equal(new[] { "winter" }, Spot("cascade_gelee").Seasons);
        Assert.Equal(new[] { "night" }, Spot("lac_sous_la_lune").Phases);
        Assert.NotNull(Postcards.Of("bourg_depuis_l_abbaye"));
        Assert.Null(Postcards.Of("inconnu"));
        Assert.Null(Postcards.At("zone.forge", Spot("relais_du_pont").Position));
    }

    // --- Règle pure -----------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(0, true)]
    [InlineData(30, true)]
    [InlineData(-30, true)]
    [InlineData(34, true)]
    [InlineData(36, false)]
    [InlineData(-36, false)]
    [InlineData(90, false)]
    [InlineData(180, false)]
    public void Le_sens_de_la_vue_se_juge_en_entiers_dans_le_cone(double degrees, bool aimed)
    {
        PostcardSpot s = Spot("relais_du_pont");   // cône de 35°
        Assert.Equal(35, s.Cone);
        GroundVector at = s.Position;
        Assert.Equal(aimed, Postcards.Aimed(s, at, Toward(s, at, degrees)));
        // La longueur de la vue ne compte pas (de dix centimètres à mille mètres).
        Assert.Equal(aimed, Postcards.Aimed(s, at, Toward(s, at, degrees, 0.1)));
        Assert.Equal(aimed, Postcards.Aimed(s, at, Toward(s, at, degrees, 1000)));
    }

    [Fact]
    public void Bords_du_cone_et_vue_nulle()
    {
        PostcardSpot s = Spot("relais_du_pont");
        GroundVector at = s.Position;
        Assert.True(Postcards.Aimed(s, at, Toward(s, at, 34.5)));
        Assert.False(Postcards.Aimed(s, at, Toward(s, at, 35.5)));
        Assert.False(Postcards.Aimed(s, at, G(0, 0)));   // aucune direction
        Assert.False(Postcards.Aimed(s, s.Target, G(1, 0)));   // sur la cible elle-même : rien à cadrer
        // Les plus grandes coordonnées de la carte, sans débordement.
        var far = new PostcardSpot("loin", "zone.vallons", -1900, -1500, 10, 2180, 1450, 10, "ch_02_village");
        Assert.True(Postcards.Aimed(far, far.Position, G(4080, 2950)));
        Assert.False(Postcards.Aimed(far, far.Position, G(-4080, -2950)));
        Assert.Equal(-1, Postcards.ConeCos(12));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PostcardSpot("mauvais", "zone.vallons", 0, 0, 10, 5, 5, 12, "ch_02_village"));
        Assert.Throws<ArgumentException>(() => new PostcardSpot("mauvais", "zone.vallons", 0, 0, 10, 0, 0, 30, "ch_02_village"));
    }

    [Fact]
    public void Regle_de_la_carte_postale_place_sens_moment_saison_temps_dans_cet_ordre()
    {
        PostcardSpot dawn = Spot("col_au_lever"), winter = Spot("cascade_gelee"), storm = Spot("terres_grises_sous_l_orage"), free = Spot("relais_du_pont");
        GroundVector at = free.Position;
        Assert.Equal(PostcardRefusal.None, Postcards.Check(free, at, Toward(free, at), DayPhase.Night, WeatherKind.Storm, 3, false));
        Assert.Equal(PostcardRefusal.NoViewpoint, Postcards.Check(free, G(1975, 190), Toward(free, at), DayPhase.Day, WeatherKind.Clear, 0, false));
        Assert.Equal(PostcardRefusal.WrongDirection, Postcards.Check(free, at, Toward(free, at, 180), DayPhase.Day, WeatherKind.Clear, 0, false));
        // Mauvais sens et mauvaise heure : le sens d'abord.
        Assert.Equal(PostcardRefusal.WrongDirection, Postcards.Check(dawn, dawn.Position, Toward(dawn, dawn.Position, 90), DayPhase.Day, WeatherKind.Clear, 0, false));
        Assert.Equal(PostcardRefusal.WrongMoment, Postcards.Check(dawn, dawn.Position, Toward(dawn, dawn.Position), DayPhase.Day, WeatherKind.Clear, 0, false));
        Assert.Equal(PostcardRefusal.None, Postcards.Check(dawn, dawn.Position, Toward(dawn, dawn.Position), DayPhase.Dawn, WeatherKind.Clear, 0, false));
        Assert.Equal(PostcardRefusal.WrongSeason, Postcards.Check(winter, winter.Position, Toward(winter, winter.Position), DayPhase.Day, WeatherKind.Clear, 2, false));
        Assert.Equal(PostcardRefusal.None, Postcards.Check(winter, winter.Position, Toward(winter, winter.Position), DayPhase.Day, WeatherKind.Clear, 3, false));
        Assert.Equal(PostcardRefusal.WrongWeather, Postcards.Check(storm, storm.Position, Toward(storm, storm.Position), DayPhase.Day, WeatherKind.Clear, 0, false));
        Assert.Equal(PostcardRefusal.None, Postcards.Check(storm, storm.Position, Toward(storm, storm.Position), DayPhase.Day, WeatherKind.Storm, 0, false));
        // À l'abri (sous terre, dans une pièce), le temps ne compte pas, comme pour l'exploration.
        Assert.Equal(PostcardRefusal.None, Postcards.Check(storm, storm.Position, Toward(storm, storm.Position), DayPhase.Day, WeatherKind.Clear, 0, true));
    }

    // --- Sauvegarde v42 -------------------------------------------------------------------------------------------------------

    private static SavedCharacter WithCards(SavedCharacter c, params string[] cards)
    {
        SavedExploration e = c.Exploration;
        foreach (string card in cards) e = e.WithPostcard(card);
        return c.WithExploration(e);
    }

    private static string Written(SavedCharacter c) => SaveJsonReader.Write(new WorldSave("zone.vallons", 0, 0, new[] { PlayerCharacters.PlacesKey }, c));

    [Fact]
    public void Sauvegarde_v44_aller_retour_et_anciennes_sauvegardes()
    {
        Assert.Equal((48, 44, 35), (SaveValidator.CurrentSchemaVersion, SaveValidator.PostcardsSince, SaveValidator.ExplorationSince));
        SavedCharacter hero = WithCards(Hero(), "relais_du_pont", "col_au_lever", "relais_du_pont");
        Assert.Equal(new[] { "col_au_lever", "relais_du_pont" }, hero.Exploration.Postcards);   // ordre ordinal, sans doublon
        Assert.Same(hero.Exploration, hero.Exploration.WithPostcard("col_au_lever"));
        string text = Written(hero);
        Assert.Contains(SaveVersion.Current, text, StringComparison.Ordinal);
        Assert.Contains("\"exploration\": {\"postcards\": [\"col_au_lever\", \"relais_du_pont\"]}", text, StringComparison.Ordinal);
        SaveLoadResult read = SaveJsonReader.Read(text);
        Assert.True(read.IsValid, read.Report.ToString());
        Assert.Equal(hero.Exploration.Postcards, read.Save!.Character!.Exploration.Postcards);
        Assert.Equal(text, SaveJsonReader.Write(read.Save));
        Assert.True(MiniJsonSchema.Load(Path.Combine(AppContext.BaseDirectory, "data", "schemas", "save.schema.json")).IsValid(JsonDocument.Parse(text).RootElement));
        // Les autres découvertes restent à côté des cartes (et une découverte faite garde les cartes).
        SavedExploration both = hero.Exploration.WithDone("stone.pierre_du_gue").WithStage("traque", 2);
        Assert.Equal(hero.Exploration.Postcards, both.Postcards);
        Assert.Equal(hero.Exploration.Postcards, both.WithDone("hunt.traque").Postcards);

        // Une sauvegarde de version 43 (V3.24.2 : chronique, sans cartes) ou 42 (V3.24.1 : une cloche sonnée) se lit telle quelle, album
        // vide, cloche gardée, et se réécrit en version 44 ; une version 41 (sans cloche ni carte) de même.
        string bells = Written(Hero().WithExploration(SavedExploration.Empty.WithDone("bell.cloche_de_fer")));
        SaveLoadResult v43 = SaveJsonReader.Read(bells.Replace(SaveVersion.Current, "\"schemaVersion\": 43"));
        Assert.True(v43.IsValid, v43.Report.ToString());
        Assert.True(v43.Save!.Migrated);
        Assert.Empty(v43.Save.Character!.Exploration.Postcards);
        Assert.Equal(bells, SaveJsonReader.Write(v43.Save));
        SaveLoadResult v42 = SaveJsonReader.Read(bells.Replace(SaveVersion.Current, "\"schemaVersion\": 42"));
        Assert.True(v42.IsValid, v42.Report.ToString());
        Assert.True(v42.Save!.Migrated);
        Assert.Empty(v42.Save.Character!.Exploration.Postcards);
        Assert.Equal(new[] { "bell.cloche_de_fer" }, v42.Save.Character.Exploration.Done);
        Assert.Equal(bells, SaveJsonReader.Write(v42.Save));
        string empty = Written(Hero());
        string old = empty.Replace(SaveVersion.Current, "\"schemaVersion\": 41");
        SaveLoadResult migrated = SaveJsonReader.Read(old);
        Assert.True(migrated.IsValid, migrated.Report.ToString());
        Assert.Empty(migrated.Save!.Character!.Exploration.Postcards);
        Assert.Equal(empty, SaveJsonReader.Write(migrated.Save));
        // Une sauvegarde de version 35 avec des découvertes, sans cartes : de même.
        string v35 = Written(Hero().WithExploration(SavedExploration.Empty.WithDone("stone.pierre_du_gue"))).Replace(SaveVersion.Current, "\"schemaVersion\": 35");
        SaveLoadResult older = SaveJsonReader.Read(v35);
        Assert.True(older.IsValid, older.Report.ToString());
        Assert.Equal(new[] { "stone.pierre_du_gue" }, older.Save!.Character!.Exploration.Done);
        Assert.Empty(older.Save.Character.Exploration.Postcards);
        // Avant la version 44 (en 43, 42 comme en 41), des cartes postales sont un champ inconnu.
        foreach (int before in new[] { 43, 42, 41 })
        {
            SaveLoadResult refused = SaveJsonReader.Read(text.Replace(SaveVersion.Current, "\"schemaVersion\": " + before));
            Assert.False(refused.IsValid);
            Assert.Contains(refused.Report.Errors, e => e.Code == ValidationCode.UnknownField && e.Path.EndsWith("exploration.postcards", StringComparison.Ordinal));
        }
        Assert.False(SaveJsonReader.Read(text.Replace(SaveVersion.Current, SaveVersion.Future)).IsValid);
    }

    [Theory]
    [InlineData("[]", "postcards")]
    [InlineData("[\"relais_du_pont\", \"col_au_lever\"]", "postcards[1]")]
    [InlineData("[\"col_au_lever\", \"col_au_lever\"]", "postcards[1]")]
    [InlineData("[\"Col\"]", "postcards[0]")]
    [InlineData("[\"col au lever\"]", "postcards[0]")]
    [InlineData("[\"un_identifiant_bien_trop_long_pour_un_point_de_vue_x\"]", "postcards[0]")]
    public void Cartes_postales_mal_formees_refusees_au_chemin_precis(string list, string path)
    {
        string text = Written(WithCards(Hero(), "col_au_lever"));
        string bad = text.Replace("\"postcards\": [\"col_au_lever\"]", "\"postcards\": " + list);
        Assert.NotEqual(text, bad);
        SaveLoadResult r = SaveJsonReader.Read(bad);
        Assert.False(r.IsValid);
        Assert.Contains(r.Report.Errors, e => e.Path.EndsWith("exploration." + path, StringComparison.Ordinal));
    }

    [Fact]
    public void Album_plein_et_identifiants_refuses_a_la_construction()
    {
        Assert.Throws<ArgumentException>(() => new SavedExploration(Array.Empty<string>(), Array.Empty<KeyValuePair<string, int>>(), new[] { "Mauvais" }));
        Assert.Throws<ArgumentException>(() => new SavedExploration(Array.Empty<string>(), Array.Empty<KeyValuePair<string, int>>(), new[] { "a", "a" }));
        string[] many = Enumerable.Range(0, SavedExploration.MaxPostcards).Select(i => "carte_" + i).ToArray();
        var full = new SavedExploration(Array.Empty<string>(), Array.Empty<KeyValuePair<string, int>>(), many);
        Assert.False(full.RoomForPostcard("relais_du_pont"));
        Assert.True(full.RoomForPostcard("carte_0"));
        Assert.Throws<ArgumentException>(() => new SavedExploration(Array.Empty<string>(), Array.Empty<KeyValuePair<string, int>>(), many.Append("relais_du_pont")));
    }

    // --- Session ----------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Photo_au_point_de_vue_carte_ajoutee_une_fois_refus_atomiques()
    {
        PostcardSpot s = Spot("relais_du_pont");
        WorldSession w = Play(Zone(1975, 168), Hero());
        GroundVector at = Position(w);
        Assert.Equal(PostcardRefusal.None, w.PhotoModeRefusal);
        Assert.Same(s, w.PostcardSpotHere);
        // Mauvais sens : rien ne change.
        SavedExploration before = w.ExplorationState;
        Assert.Equal(PostcardRefusal.WrongDirection, w.TakePostcard(Toward(s, at, 180), out PostcardSpot? spot, out bool added));
        Assert.Same(s, spot);
        Assert.False(added);
        Assert.Same(before, w.ExplorationState);
        // Bon sens : la carte entre à l'album, une fois.
        Assert.Equal(PostcardRefusal.None, w.TakePostcard(Toward(s, at), out spot, out added));
        Assert.True(added);
        Assert.True(w.HasPostcard("relais_du_pont"));
        SavedExploration after = w.ExplorationState;
        Assert.Equal(PostcardRefusal.None, w.TakePostcard(Toward(s, at), out _, out added));
        Assert.False(added);
        Assert.Same(after, w.ExplorationState);
        // Gardée par la sauvegarde, relue par une nouvelle partie.
        WorldSave save = w.Save();
        Assert.Equal(new[] { "relais_du_pont" }, save.Character!.Exploration.Postcards);
        SaveLoadResult read = SaveJsonReader.Read(SaveJsonReader.Write(save));
        Assert.True(read.IsValid, read.Report.ToString());
        Assert.Equal(new[] { "relais_du_pont" }, read.Save!.Character!.Exploration.Postcards);

        // Hors d'un point de vue : la photo se prend, sans carte.
        WorldSession village = Play(Zone(-1090, -40), Hero());
        Assert.Null(village.PostcardSpotHere);
        Assert.Equal(PostcardRefusal.NoViewpoint, village.TakePostcard(G(1, 0), out spot, out added));
        Assert.Null(spot);
        // Aux pontons du lac (la nuit seulement), en plein jour (début du monde) : le moment manque.
        PostcardSpot dawn = Spot("lac_sous_la_lune");
        WorldSession night = Play(Zone(3, -875), Hero());
        Assert.NotEqual(DayPhase.Night, night.Zone.Time.Phase);
        Assert.False(night.InCombat);
        Assert.Equal(PostcardRefusal.WrongMoment, night.TakePostcard(Toward(dawn, Position(night)), out spot, out added));
        Assert.Same(dawn, spot);
        Assert.False(night.HasPostcard(dawn.Id));
    }

    [Fact]
    public void Album_plein_rien_ne_change()
    {
        PostcardSpot s = Spot("relais_du_pont");
        string[] many = Enumerable.Range(0, SavedExploration.MaxPostcards).Select(i => "carte_" + i).ToArray();
        SavedCharacter hero = Hero().WithExploration(new SavedExploration(Array.Empty<string>(), Array.Empty<KeyValuePair<string, int>>(), many));
        WorldSession w = Play(Zone(1975, 168), hero);
        SavedExploration before = w.ExplorationState;
        Assert.Equal(PostcardRefusal.AlbumFull, w.TakePostcard(Toward(s, Position(w)), out _, out bool added));
        Assert.False(added);
        Assert.Same(before, w.ExplorationState);
    }

    [Fact]
    public void Pas_de_mode_photo_ni_de_carte_en_combat()
    {
        // Un sanglier à 4 m du héros, au point de vue « Le pont effondré » : en plein combat, ni mode photo ni carte ; rien ne change.
        WorldSession w = Play(Zone(1975, 168, sc => Boar(sc)["position"] = new JsonArray(1979, 168)), Hero());
        for (int i = 0; i < 20 && !w.InCombat; i++) w.Step();
        Assert.True(w.InCombat);
        Assert.Equal(PostcardRefusal.InCombat, w.PhotoModeRefusal);
        SavedExploration before = w.ExplorationState;
        Assert.Equal(PostcardRefusal.InCombat, w.TakePostcard(Toward(Spot("relais_du_pont"), Position(w)), out PostcardSpot? spot, out bool added));
        Assert.Null(spot);
        Assert.False(added);
        Assert.Same(before, w.ExplorationState);
        Assert.Equal("Pas de photo en plein combat.", Texts.Get(PhotoRules.RefusalKey(PostcardRefusal.InCombat)!));
    }

    private static JsonObject Boar(JsonObject scenario) =>
        scenario["data"]!["combatants"]!.AsArray().First(c => ((string)c!["id"]!).StartsWith("sanglier", StringComparison.Ordinal))!.AsObject();

    // --- Affichage (sans Unity) ------------------------------------------------------------------------------------------------

    [Fact]
    public void Camera_libre_bornee_autour_du_heros()
    {
        // Trop loin : ramenée à 12 m du milieu du corps.
        (double x, double y, double z) = PhotoRules.Clamp(100, 1, 0, 0, 0, 0, null);
        Assert.Equal(PhotoRules.MaxDistance, Math.Sqrt(x * x + (y - 1) * (y - 1) + z * z), 6);
        // Sous le sol : au-dessus (sol plat à la hauteur des pieds, ou relief donné).
        Assert.Equal(PhotoRules.MinAboveGround, PhotoRules.Clamp(2, -5, 0, 0, 0, 0, null).Y, 6);
        Assert.Equal(3 + PhotoRules.MinAboveGround, PhotoRules.Clamp(2, 1, 0, 0, 0, 0, (_, _) => 3).Y, 6);
        // Trop haut au-dessus du héros : au plus 8 m au-dessus de ses pieds.
        Assert.True(PhotoRules.Clamp(0, 11, 1, 0, 0, 0, null).Y <= PhotoRules.MaxAboveHero + 1e-9);
        // Dans les bornes : inchangée ; valeurs absurdes : ramenée sur le héros.
        Assert.Equal((1.0, 2.0, 3.0), PhotoRules.Clamp(1, 2, 3, 0, 0, 0, null));
        Assert.Equal((5.0, 6.0, 7.0), PhotoRules.Clamp(double.NaN, 0, 0, 5, 5, 7, null));
        // Relecture indépendante de la PR #402 : un relief haut (pente de 45° qui monte en s'éloignant du héros) : relevée au-dessus du sol,
        // la caméra est ramenée vers le héros et reste à 12 m au plus, et au-dessus du sol.
        Func<double, double, double> slope = (gx, _) => gx;
        (double sx, double sy, double sz) = PhotoRules.Clamp(11.9, 1, 0, 0, 0, 0, slope);
        Assert.True(sy >= slope(sx, sz) + PhotoRules.MinAboveGround - 1e-9, $"sous le sol : ({sx} ; {sy})");
        Assert.True(Math.Sqrt(sx * sx + (sy - 1) * (sy - 1) + sz * sz) <= PhotoRules.MaxDistance + 1e-6, $"trop loin : ({sx} ; {sy})");
        Assert.True(sy <= PhotoRules.MaxAboveHero + 1e-6, $"trop haut : ({sx} ; {sy})");
        // Impossible de tenir à 12 m (falaise de 30 m tout autour) : « jamais sous le sol » prime.
        (double fx, double fy, double fz) = PhotoRules.Clamp(3, 1, 3, 0, 0, 0, (_, _) => 30);
        Assert.True(fy >= 30 + PhotoRules.MinAboveGround - 1e-9);
        Assert.Equal((1920 / 3, 1080 / 3), PhotoRules.PostcardSize(1920, 1080));
        Assert.Equal((640, 300), PhotoRules.PostcardSize(2560, 1200));
        Assert.Equal((300, 640), PhotoRules.PostcardSize(1080, 2304));
        Assert.Equal((400, 300), PhotoRules.PostcardSize(400, 300));   // jamais agrandie
        Assert.Equal(PhotoRules.MinFov, PhotoRules.Fov(1));
        Assert.Equal(PhotoRules.MaxFov, PhotoRules.Fov(170));
        Assert.Equal(PhotoRules.MaxPitch, PhotoRules.Pitch(120));
        Assert.Equal(PhotoRules.MinPitch, PhotoRules.Pitch(-120));
        Assert.Equal((4.5, 12.0), PhotoRules.Focus(3));
        Assert.Equal((0.75, 2.0), PhotoRules.Focus(0.1));
    }

    [Fact]
    public void Filtres_poses_fichiers_textes_et_touches()
    {
        // Filtres et poses tournent en boucle ; « Naturel » ne change rien.
        PhotoFilter f = PhotoFilter.Natural;
        var seen = new HashSet<PhotoFilter>();
        for (int i = 0; i < PhotoRules.Filters.Count; i++) { seen.Add(f); f = PhotoRules.Next(f); }
        Assert.Equal(PhotoFilter.Natural, f);
        Assert.Equal(PhotoRules.Filters.Count, seen.Count);
        PhotoGrade natural = PhotoRules.Grade(PhotoFilter.Natural);
        Assert.Equal((0f, 0f, 0f, 0f), (natural.Saturation, natural.Contrast, natural.Exposure, natural.Vignette));
        Assert.Equal(-100f, PhotoRules.Grade(PhotoFilter.BlackWhite).Saturation);
        Assert.Equal(HeroPose.Natural, PhotoRules.Next(PhotoRules.Next(PhotoRules.Next(PhotoRules.Next(HeroPose.Natural)))));
        Assert.Null(PhotoRules.PoseYaw(HeroPose.Natural, 30));
        Assert.Equal(210.0, PhotoRules.PoseYaw(HeroPose.FacingCamera, 30));
        Assert.Equal(30.0, PhotoRules.PoseYaw(HeroPose.Horizon, 30));
        Assert.Equal(20.0, PhotoRules.PoseYaw(HeroPose.Profile, 290));
        // Fichiers : dans « Photos », jamais dans la sauvegarde ; noms sans heure ambiguë.
        Assert.Equal("Photos", PhotoRules.Folder);
        Assert.Equal("eclats_20261219_143605.png", PhotoRules.PhotoFile(new DateTime(2026, 12, 19, 14, 36, 5), 0));
        Assert.Equal("eclats_20261219_143605_2.png", PhotoRules.PhotoFile(new DateTime(2026, 12, 19, 14, 36, 5), 2));
        Assert.Equal("carte_relais_du_pont.png", PhotoRules.PostcardFile("relais_du_pont"));
        Assert.Throws<ArgumentException>(() => PhotoRules.PostcardFile("../sauvegarde"));
        Assert.Equal("EdsInterface/Titre/1280/titre_11_hiver_jour", PhotoRules.PaintingPath("titre_11_hiver_jour", DeviceTier.Phone));
        Assert.Equal("EdsInterface/Chargements/1920/ch_02_village", PhotoRules.PaintingPath("ch_02_village", DeviceTier.Full));
        // Tous les textes cités par le mode photo, l'album et les messages existent (version des textes 0.71.0).
        Assert.Equal("0.87.0-provisoire", Texts.ContentVersion);
        string unity = Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game");
        string sources = File.ReadAllText(Path.Combine(unity, "PhotoMode.cs")) + File.ReadAllText(Path.Combine(unity, "EdsGame.Photo.cs"))
            + File.ReadAllText(Path.Combine(unity, "AdventureBook.Album.cs"))
            + File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "src", "EdS.Runtime", "AdventureSession.Postcards.cs"))
            + File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "src", "EdS.Runtime", "PhotoRules.cs"));
        var keys = Regex.Matches(sources, "\"(text\\.ui\\.v3243\\.[a-z_.]+[a-z_])\"").Select(m => m.Groups[1].Value).Distinct().ToList();
        Assert.True(keys.Count >= 20, keys.Count.ToString());
        foreach (string key in keys) Assert.True(Texts.Has(key), key);
        foreach (PhotoFilter filter in PhotoRules.Filters) Assert.True(Texts.Has(PhotoRules.FilterKey(filter)), filter.ToString());
        foreach (HeroPose pose in PhotoRules.Poses) Assert.True(Texts.Has(PhotoRules.PoseKey(pose)), pose.ToString());
        foreach (string button in new[] { "take", "filter", "focus", "pose", "leave" }) Assert.True(Texts.Has("text.ui.v3243.button." + button), button);
        foreach (PostcardRefusal why in Enum.GetValues(typeof(PostcardRefusal)))
            if (PhotoRules.RefusalKey(why) is string key) Assert.True(Texts.Has(key), key);
        // Touches : F12 ouvre le mode photo depuis l'exploration ; le contexte Photo a les siennes, une seule fois chacune.
        Assert.Equal("F12", KeyBindings.PhotoKey);
        Assert.Contains(HelpKeys.Adventure(Texts.Get("text.ui.help")), k => k.Key == "F12" && k.Action == "Mode photo (hors combat)");
        Assert.Contains(KeyBindings.In(KeyContext.Exploration), k => k.Key == "F12" && k.Use == "mode photo");
        Assert.Contains(KeyBindings.In(KeyContext.Photo), k => k.Key == "Space" && k.Use == "prendre la photo");
        Assert.Contains(KeyBindings.In(KeyContext.Photo), k => k.Key == "Escape" && k.Use == "quitter le mode photo");
        // Relecture indépendante de la PR #402 : descendre est la touche physique Q (A en AZERTY), partout la même chose.
        Assert.Contains(KeyBindings.In(KeyContext.Photo), k => k.Key == "Q" && k.Use == "descendre la caméra (A en AZERTY)");
        Assert.Contains("A / E (Q / E en QWERTY) : descendre, monter", Texts.Get("text.ui.v3243.help"), StringComparison.Ordinal);
        Assert.Contains("if (Input.GetKey(Keys.TurnLeft)) move += Vector3.down;", File.ReadAllText(Path.Combine(unity, "PhotoMode.cs")), StringComparison.Ordinal);
        string game = File.ReadAllText(Path.Combine(unity, "EdsGame.cs"));
        Assert.Contains("bool photo = UpdatePhoto(a, creating);", game, StringComparison.Ordinal);
        Assert.Contains("shown = shown && !_photo.Active;   // V3.24.3 : le mode photo cache l'interface", game, StringComparison.Ordinal);
        Assert.Contains("ScreenCapture.CaptureScreenshotAsTexture()", File.ReadAllText(Path.Combine(unity, "PhotoMode.cs")), StringComparison.Ordinal);
        Assert.Contains("Application.persistentDataPath, PhotoRules.Folder", File.ReadAllText(Path.Combine(unity, "PhotoMode.cs")), StringComparison.Ordinal);
    }

    [Fact]
    public void Revue_Codex_l_album_et_ses_images_ne_survivent_ni_a_la_carte_ni_au_livre_cache()
    {
        // Revue Codex de la PR #402 : ouvrir l'album puis fermer le livre (L, Échap) ou changer d'onglet laissait ses images en mémoire.
        string unity = Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game");
        string book = File.ReadAllText(Path.Combine(unity, "AdventureBook.cs")), album = File.ReadAllText(Path.Combine(unity, "AdventureBook.Album.cs"));
        // Hors de la page de la carte (autre onglet, livre fermé), l'album se ferme et rend ses images.
        Assert.Contains("if (!book || screens.Open != AdventureScreens.Panel.Map) CloseAlbum();", book, StringComparison.Ordinal);
        // Livre caché (Hide) : de même.
        int hide = book.IndexOf("public void Hide()", StringComparison.Ordinal);
        Assert.True(hide > 0);
        string hideBody = book.Substring(hide, book.IndexOf('}', hide) - hide);
        Assert.Contains("CloseAlbum();", hideBody, StringComparison.Ordinal);
        // CloseAlbum : fermé, état d'affichage oublié (prochaine ouverture repeinte en entier), peintures et photos rendues.
        int close = album.IndexOf("private void CloseAlbum()", StringComparison.Ordinal);
        Assert.True(close > 0);
        string closeBody = album.Substring(close, album.IndexOf("\n        }", close, StringComparison.Ordinal) - close);
        foreach (string part in new[] { "_albumShown = false;", "_albumPage = -1;", "_albumState = null;", "ReleaseAlbum();" })
            Assert.Contains(part, closeBody, StringComparison.Ordinal);
        int release = album.IndexOf("private void ReleaseAlbum()", StringComparison.Ordinal);
        string releaseBody = album.Substring(release, album.IndexOf("\n        }", release, StringComparison.Ordinal) - release);
        Assert.Contains("UiKit.Forget(path);", releaseBody, StringComparison.Ordinal);
        Assert.Contains("PostcardPhotos.Clear();", releaseBody, StringComparison.Ordinal);
        Assert.Contains("UnityEngine.Object.Destroy(tex);", File.ReadAllText(Path.Combine(unity, "PhotoMode.cs")), StringComparison.Ordinal);
    }

    [Fact]
    public void Revue_Codex_H_en_mode_photo_ne_bascule_que_l_aide_du_mode()
    {
        // Revue Codex de la PR #402 : H basculait aussi l'aide générale (et l'écrivait dans les réglages) avant que le mode photo la lise.
        string unity = Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game");
        string game = File.ReadAllText(Path.Combine(unity, "EdsGame.cs"));
        Assert.Contains("if (!_loading.Active && (Input.GetKeyDown(KeyCode.H) || _touch.HelpPressed) && !_photo.Active)", game, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(game, @"Input\.GetKeyDown\(KeyCode\.H\)"));   // aucune autre lecture de H dans le jeu
        Assert.Contains("if (Input.GetKeyDown(KeyCode.H)) _help = !_help;", File.ReadAllText(Path.Combine(unity, "PhotoMode.cs")), StringComparison.Ordinal);
        // Dans le contexte Photo, H n'a qu'un usage.
        Assert.Single(KeyBindings.In(KeyContext.Photo), k => k.Key == "H");
    }

    [Fact]
    public void Revue_Codex_un_nouveau_geste_ne_reprend_pas_les_doigts_du_precedent()
    {
        // Revue Codex de la PR #402 : après un glissement et tous les doigts levés, le geste suivant reprenait les places du précédent.
        string photo = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "PhotoMode.cs"));
        // Sans doigt (souris seule), le suivi des doigts est oublié.
        int mouse = photo.IndexOf("if (Input.touchCount == 0)", StringComparison.Ordinal);
        int touches = photo.IndexOf("else ReadTouches(flat, dt);", mouse, StringComparison.Ordinal);
        Assert.True(mouse > 0 && touches > mouse);
        Assert.Contains("_touchesBefore = 0;", photo.Substring(mouse, touches - mouse), StringComparison.Ordinal);
        // Un écart ne se calcule qu'entre les mêmes doigts, déjà posés : un nouveau contact ou un doigt changé repart de sa place.
        int read = photo.IndexOf("private void ReadTouches(", StringComparison.Ordinal);
        string body = photo.Substring(read, photo.IndexOf("_touchBefore[1] = _touchNow[1];", read, StringComparison.Ordinal) - read);
        Assert.Contains("bool same = n > 0 && n == _touchesBefore, overInterface = false;", body, StringComparison.Ordinal);
        Assert.Contains("if (t.phase == TouchPhase.Began || t.fingerId != _fingerBefore[i]) same = false;", body, StringComparison.Ordinal);
        Assert.True(body.IndexOf("same = false;", StringComparison.Ordinal) < body.IndexOf("if (same)", StringComparison.Ordinal));
        Assert.DoesNotContain("new Vector2[2]", body, StringComparison.Ordinal);   // aucune allocation par image
    }

    [Fact]
    public void Revue_Codex_un_geste_dont_un_doigt_est_sur_l_interface_est_ignore()
    {
        // Revue Codex de la PR #402 : un doigt sur la vue et l'autre sur un bouton du mode déplaçaient la caméra et changeaient le champ.
        string photo = File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", "PhotoMode.cs"));
        int read = photo.IndexOf("private void ReadTouches(", StringComparison.Ordinal);
        string body = photo.Substring(read, photo.IndexOf("_touchBefore[1] = _touchNow[1];", read, StringComparison.Ordinal) - read);
        // Chaque contact (un ou deux doigts) est regardé, par son identifiant ; un seul sur l'interface suffit à ignorer le geste.
        int loop = body.IndexOf("for (int i = 0; i < n; i++)", StringComparison.Ordinal);
        int check = body.IndexOf("if (OverInterface(t.fingerId)) overInterface = true;", StringComparison.Ordinal);
        int skip = body.IndexOf("if (overInterface)", StringComparison.Ordinal);
        int move = body.IndexOf("if (same)", StringComparison.Ordinal);
        Assert.True(loop >= 0 && check > loop && skip > check && move > skip, $"{loop} {check} {skip} {move}");
        // Ignoré : le suivi est oublié avant de sortir (rien ne bouge : ni vue, ni place, ni champ).
        string ignored = body.Substring(skip, move - skip);
        Assert.Contains("_touchesBefore = 0;", ignored, StringComparison.Ordinal);
        Assert.Contains("return;", ignored, StringComparison.Ordinal);
        Assert.DoesNotContain("_position", ignored, StringComparison.Ordinal);
        Assert.DoesNotContain("_fov", ignored, StringComparison.Ordinal);
        // Les deux doigts ne passent plus sans contrôle : le geste à deux doigts vient après le refus.
        Assert.True(body.IndexOf("else if (n == 2)", StringComparison.Ordinal) > skip);
        Assert.DoesNotContain("OverInterface()", body, StringComparison.Ordinal);   // au toucher, jamais la seule souris
    }

    // --- Aventure et lieu d'essai « photo » ------------------------------------------------------------------------------------

    private static readonly ConcurrentDictionary<string, Lazy<EssaiSaveResult>> Built = new();
    private static readonly string Data = Path.Combine(AppContext.BaseDirectory, "data", "v0");
    private static readonly string Scenarios = Path.Combine(AppContext.BaseDirectory, "scenarios");

    [Fact]
    public void Lieu_d_essai_photo_carte_postale_a_l_album_et_message()
    {
        EssaiSaveResult built = Built.GetOrAdd("photo", l => new Lazy<EssaiSaveResult>(() => EssaiSave.Build(Data, Scenarios, l))).Value;
        string folder = Path.Combine(Path.GetTempPath(), "eds_v3243_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string path = Path.Combine(folder, "essai.json");
            File.WriteAllText(path, built.Text, new UTF8Encoding(false));
            AdventureSession a = AdventureSession.Load(Data, Scenarios, path);
            a.Advance(0.1);
            a.DrainMessages();
            PostcardSpot s = Spot("arbre_millenaire");
            Assert.Same(s, a.World.PostcardSpotHere);
            Assert.True(a.TryOpenPhotoMode());
            PostcardAlbum empty = a.Album();
            Assert.Equal((0, Postcards.All.Count), (empty.Found, empty.Total));
            Assert.All(empty.Cards, c => Assert.True(c.Caption.Length == 0 && c.Clue.Length > 0));
            // Le message discret du point de vue, une fois par passage.
            a.WatchViewpoints();
            a.WatchViewpoints();
            Assert.Equal(new[] { Texts.Get("text.ui.v3243.viewpoint_here") }, a.DrainMessages());
            // Mauvais sens, puis le bon : la carte entre à l'album, le message le dit.
            GroundVector at = Position(a.World);
            GroundVector away = Toward(s, at, 180), toward = Toward(s, at);
            Assert.Null(a.TakePhoto(away.X.Raw / 1e4, away.Z.Raw / 1e4));
            Assert.Equal(new[] { Texts.Get("text.ui.v3243.refused.direction") }, a.DrainMessages());
            Assert.Same(s, a.TakePhoto(toward.X.Raw / 1e4, toward.Z.Raw / 1e4));
            Assert.Equal(new[] { "Carte postale ajoutée à l'album : L'arbre millénaire" }, a.DrainMessages());
            Assert.Same(s, a.TakePhoto(toward.X.Raw / 1e4, toward.Z.Raw / 1e4));
            Assert.Equal(new[] { "Cette carte est déjà dans l'album : L'arbre millénaire" }, a.DrainMessages());
            PostcardAlbum album = a.Album();
            Assert.Equal(1, album.Found);
            PostcardEntry card = album.Cards.Single(c => c.Id == "arbre_millenaire");
            Assert.True(card.Found);
            Assert.Equal(Texts.Get(s.CaptionKey), card.Caption);
            Assert.Equal("", card.Clue);
            // Sauvegardée, rechargée : la carte reste.
            a.Save();
            Assert.Contains("\"postcards\": [\"arbre_millenaire\"]", File.ReadAllText(path), StringComparison.Ordinal);
            AdventureSession again = AdventureSession.Load(Data, Scenarios, path);
            again.Advance(0.1);
            Assert.True(again.World.HasPostcard("arbre_millenaire"));
            Assert.Equal(1, again.Album().Found);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    private static GroundVector Position(WorldSession w) => w.Zone.Engine.View(w.CombatantId).Position!.Value;
}
