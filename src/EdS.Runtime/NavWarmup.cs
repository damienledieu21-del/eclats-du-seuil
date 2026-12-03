using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using EdS.Domain.Combat;
using EdS.Domain.Space;

namespace EdS.Runtime
{
    /// <summary>
    /// V2.98 (saccade d'environ 1 s sur le PC de Damien, mesurée au V2.97 : la première fois qu'une créature d'une nouvelle taille cherche
    /// son chemin dans une zone, le moteur construit la grille de navigation de sa classe d'emprise pendant l'image) : prépare ces grilles
    /// d'avance sur les fils de calcul (<see cref="Navigator.Prepare"/>), puis les confie au navigateur sur le fil du jeu
    /// (<see cref="Poll"/>, <see cref="Navigator.Adopt"/>). Confort seulement : une grille pas encore prête est construite par le moteur à
    /// sa première recherche, exactement la même ; rien ne change dans le combat, ses journaux, ses instantanés ni ses rejeux.
    /// </summary>
    public sealed class NavWarmup
    {
        private sealed class Job
        {
            public Job(Navigator navigator, long radiusClass, Task<NavGrid> task)
            {
                Navigator = navigator;
                RadiusClass = radiusClass;
                Task = task;
            }

            public Navigator Navigator { get; }
            public long RadiusClass { get; }
            public Task<NavGrid> Task { get; }
        }

        private readonly List<Job> _jobs = new List<Job>();

        /// <summary>Grilles en préparation (sur les fils de calcul ou prêtes, pas encore adoptées).</summary>
        public int Pending => _jobs.Count;

        /// <summary>Grilles adoptées par leur navigateur depuis la création (mesures, essai).</summary>
        public int Adopted { get; private set; }

        /// <summary>Grilles prêtes trop tard : le moteur avait déjà construit la sienne (mesures, essai).</summary>
        public int Late { get; private set; }

        /// <summary>
        /// Lance la préparation des grilles de <paramref name="navigator"/> pour les emprises <paramref name="radii"/> (brutes, 0,0001 m) dont
        /// la classe n'a pas encore de grille et n'est pas déjà en préparation ; rend le nombre de préparations lancées. Une emprise nulle ou
        /// négative est ignorée.
        /// </summary>
        public int Start(Navigator navigator, IEnumerable<long> radii)
        {
            if (navigator is null) throw new ArgumentNullException(nameof(navigator));
            if (radii is null) throw new ArgumentNullException(nameof(radii));
            int started = 0;
            foreach (long cls in Classes(radii))
            {
                if (navigator.HasGrid(cls) || Preparing(navigator, cls)) continue;
                long radiusClass = cls;
                _jobs.Add(new Job(navigator, radiusClass, Task.Run(() => navigator.Prepare(radiusClass))));
                started++;
            }
            return started;
        }

        /// <summary>
        /// Sur le fil du jeu, à chaque image : confie à leur navigateur les grilles prêtes (rend leur nombre) ; une préparation en échec est
        /// oubliée (le moteur construira la grille lui-même, à sa première recherche).
        /// </summary>
        public int Poll()
        {
            int adopted = 0;
            for (int i = _jobs.Count - 1; i >= 0; i--)
            {
                Job job = _jobs[i];
                if (!job.Task.IsCompleted) continue;
                _jobs.RemoveAt(i);
                if (job.Task.Status != TaskStatus.RanToCompletion)
                {
                    _ = job.Task.Exception;   // observée : aucune alerte de tâche en échec non lue
                    continue;
                }
                if (job.Navigator.Adopt(job.Task.Result))
                {
                    adopted++;
                    Adopted++;
                }
                else Late++;
            }
            return adopted;
        }

        /// <summary>
        /// Oublie les préparations des navigateurs autres que <paramref name="kept"/> (zone quittée) : leurs grilles ne seront pas adoptées
        /// (un calcul déjà lancé finit sur son fil, son résultat est perdu).
        /// </summary>
        public void Forget(params Navigator[] kept)
        {
            if (kept is null) throw new ArgumentNullException(nameof(kept));
            _jobs.RemoveAll(j => Array.IndexOf(kept, j.Navigator) < 0);
        }

        private bool Preparing(Navigator navigator, long radiusClass)
        {
            foreach (Job j in _jobs)
                if (ReferenceEquals(j.Navigator, navigator) && j.RadiusClass == radiusClass) return true;
            return false;
        }

        /// <summary>Classes d'emprise (<see cref="Navigator.RadiusClass"/>) des emprises positives de <paramref name="radii"/>, croissantes, sans doublon.</summary>
        public static IReadOnlyList<long> Classes(IEnumerable<long> radii)
        {
            if (radii is null) throw new ArgumentNullException(nameof(radii));
            var classes = new SortedSet<long>();
            foreach (long r in radii)
                if (r > 0) classes.Add(Navigator.RadiusClass(r));
            return new List<long>(classes);
        }

        /// <summary>Emprises (brutes) des combattants placés de <paramref name="setup"/> : ceux qui chercheront leur chemin dans son espace.</summary>
        public static IReadOnlyList<long> Radii(CombatSetup setup)
        {
            if (setup is null) throw new ArgumentNullException(nameof(setup));
            var radii = new List<long>();
            foreach (CombatantSetup c in setup.Combatants)
                if (c.Placement is CombatantPlacement p) radii.Add(p.Radius.Raw);
            return radii;
        }
    }
}
