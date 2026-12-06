using System;
using System.IO;

namespace EdS.Data.Tests;

/// <summary>
/// V3.04 (accord de Damien du 5 décembre 2026, « Fait 1 et 2 ») : le sol et l'herbe à calculer (premier lancement d'un nouveau jeu
/// construit) le sont sur un fil de calcul ; le décor les attend une image à la fois à l'ouverture du jeu, ou tout de suite (Finish).
/// Lecture du code Unity.
/// </summary>
[Trait("Category", "Runtime")]
public sealed class V304ArrierePlanTests
{
    private static string Game(string name) => File.ReadAllText(Path.Combine(Lot93UnityPackageTests.Root, "unity", "Assets", "EdS", "Game", name));

    [Fact]
    public void Sol_calcule_sur_un_fil_de_calcul_et_attendu_par_le_decor()
    {
        string world = Game("StyleWorld.cs"), view = Game("SpaceView.cs");
        Assert.Contains("_task = GroundCache.PendingOf(key) ?? (background ? System.Threading.Tasks.Task.Run(compute.Run) : null);", world, StringComparison.Ordinal);
        Assert.Contains("var compute = new GroundCompute(_relief,", world, StringComparison.Ordinal);   // relief pris une fois, au départ
        Assert.Contains("MakeGround(parent, minX, minZ, maxX, maxZ, spots, rivers, roads, fields, floors, cacheKey, false, out _);", world, StringComparison.Ordinal);
        // Le premier morceau du décor attend le sol (une image à la fois, sauf dans Finish) et le pose avant le reste.
        int wait = view.IndexOf("while (!_groundJob.Done && !_finishing)", StringComparison.Ordinal);
        int obstacles = view.IndexOf("foreach (SpaceObstacle obstacle in space.Obstacles)", wait, StringComparison.Ordinal);
        Assert.True(wait > 0 && obstacles > wait);
        Assert.Contains("_finishing = true;", view, StringComparison.Ordinal);
    }

    [Fact]
    public void Herbe_calculee_sur_un_fil_de_calcul_sans_Unity()
    {
        string grass = Game("StyleGrass.cs"), view = Game("SpaceView.cs"), world = Game("StyleWorld.cs");
        Assert.Contains("background ? System.Threading.Tasks.Task.Run(compute) : null", grass, StringComparison.Ordinal);
        Assert.Contains("System.Func<float, float, float> height = StyleWorld.StandHeightNow();", grass, StringComparison.Ordinal);
        Assert.Contains("public static System.Func<float, float, float> StandHeightNow()", world, StringComparison.Ordinal);
        // L'herbe gardée sur le disque est relue sur le fil de calcul aussi (dossier et clé pris sur le fil du jeu) et n'est pas réécrite.
        Assert.Contains("if (disk != null && TryDisk(folder, disk, read)) return (read, true);", grass, StringComparison.Ordinal);
        Assert.Contains("if (Remember(_kept, _grass._cells) && !cells.FromDisk) SaveToDisk(_kept, _grass._cells);", grass, StringComparison.Ordinal);
        // Ni Mathf ni Matrix4x4.TRS dans le calcul des cases (fil de calcul).
        int cells = grass.IndexOf("private static List<Cell> Cells(", StringComparison.Ordinal);
        int end = grass.IndexOf("private static Matrix4x4 YawScale(", cells, StringComparison.Ordinal);
        end = grass.LastIndexOf("/// <summary>", end, StringComparison.Ordinal);   // sans le commentaire de YawScale
        string body = grass.Substring(cells, end - cells);
        Assert.DoesNotContain("Mathf.", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Matrix4x4.TRS", body, StringComparison.Ordinal);
        Assert.DoesNotContain("StyleWorld.StandHeight(", body, StringComparison.Ordinal);
        // Commencée après les pavés et le pont (place et tablier connus : la hauteur est figée au départ), attendue à l'étape de l'herbe.
        int begin = view.IndexOf("StyleGrass.GrassJob grassJob = terrain ? GrassBegin(space, !_finishing) : null;", StringComparison.Ordinal);
        int waitGrass = view.IndexOf("while (!grassJob.Done && !_finishing)", StringComparison.Ordinal);
        int pavements = view.IndexOf("FrameProbe.Lap(\"zone : pavés et champs\");", StringComparison.Ordinal);
        int bridge = view.IndexOf("Bridge(space);", pavements, StringComparison.Ordinal);
        Assert.True(pavements > 0 && bridge > pavements && begin > bridge && waitGrass > begin);
    }

    [Fact]
    public void Matrice_d_une_touffe_comme_TRS_de_Unity()
    {
        // Rotation autour de la verticale de Unity (Quaternion.Euler(0, yaw, 0)) : x' = cos x + sin z, z' = -sin x + cos z.
        string grass = Game("StyleGrass.cs");
        Assert.Contains("m.m00 = c;\n            m.m02 = s;\n            m.m11 = scale;\n            m.m20 = -s;\n            m.m22 = c;", grass.Replace("\r\n", "\n"), StringComparison.Ordinal);
        Assert.Contains("m.m03 = x;\n            m.m13 = y;\n            m.m23 = z;\n            m.m33 = 1f;", grass.Replace("\r\n", "\n"), StringComparison.Ordinal);
    }
}
