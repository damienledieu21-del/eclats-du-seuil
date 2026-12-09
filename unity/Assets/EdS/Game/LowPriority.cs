using System;
using System.Threading;

namespace EdS.Game
{
    /// <summary>
    /// V3.10 (chantier des performances, défaut 6 de l'essai joué du 8 décembre 2026, soir) : un long calcul de fond (la carte peinte, environ
    /// 20 s sur le PC de Damien, quatre cœurs) passe après le jeu et le rendu. Mesuré le 9 décembre 2026 : pendant ce calcul, l'écran titre
    /// dessinait ses images en 60 à 180 ms (« rendu des caméras »), les fils de rendu de Unity attendant un cœur libre. Le fil reprend sa
    /// priorité à la fin (il retourne au groupe commun) ; une plateforme qui refuse le changement fait le calcul quand même.
    /// </summary>
    public static class LowPriority
    {
        public static T Run<T>(Func<T> work)
        {
            Thread worker = Thread.CurrentThread;
            ThreadPriority before = ThreadPriority.Normal;
            bool lowered = false;
            try
            {
                before = worker.Priority;
                worker.Priority = ThreadPriority.BelowNormal;
                lowered = true;
            }
            catch (Exception)
            {
                // priorité inchangée
            }
            try
            {
                return work();
            }
            finally
            {
                if (lowered)
                {
                    try
                    {
                        worker.Priority = before;
                    }
                    catch (Exception)
                    {
                        // rien à rendre
                    }
                }
            }
        }
    }
}
