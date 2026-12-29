using System.Globalization;
using System.Text;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.26.2 : réglage de la lumière en direct, en mode Jeu dans l'éditeur (console, menu ou réflexion ; rien n'est accessible au joueur, et tout est sans effet dans
    /// le jeu construit). Une valeur de <see cref="LightTable"/> se remplace par son nom et se voit à l'image suivante :
    /// <c>LightTuning.Set("soleil.force", 2.4)</c> (ce qui est montré maintenant), <c>LightTuning.Set("soir.soleil.force", 2.4)</c> (la ligne du soir) ;
    /// <c>LightTuning.Reset("soleil.force")</c> et <c>LightTuning.ResetAll()</c> reviennent à la table. L'heure montrée se force aussi (<see cref="ShowMinute"/>).
    /// </summary>
    public static class LightTuning
    {
        private static readonly LightOverrides Values = new LightOverrides();

        /// <summary>Les essais en cours pour la table ; null dans le jeu construit.</summary>
        internal static LightOverrides Current => Application.isEditor ? Values : null;

        /// <summary>Minute du jour montrée de force ; null : celle du monde.</summary>
        internal static double? Minute { get; private set; }

        /// <summary>Change à chaque réglage : le jeu relit alors le temps et la lumière.</summary>
        internal static int Stamp { get; private set; }

        /// <summary>La lumière de l'heure à montrer : celle du monde, ou celle de la minute forcée.</summary>
        internal static DayLight Light(DayLight world) => Application.isEditor && Minute is double minute ? DayCycle.At(minute) : world;

        /// <summary>Remplace une valeur ; rend ce qui a été fait, ou pourquoi rien ne l'a été.</summary>
        public static string Set(string name, double value)
        {
            if (!Application.isEditor) return "Réglage réservé à l'éditeur.";
            if (!Values.Set(name, value)) return "Nom ou nombre refusé : " + name + ". LightTuning.Names() donne la liste.";
            Stamp++;
            return name + " = " + Text(value);
        }

        /// <summary>Revient à la table pour ce nom.</summary>
        public static string Reset(string name)
        {
            if (!Values.Reset(name)) return "Nom inconnu : " + name;
            Stamp++;
            return name + " : table";
        }

        /// <summary>Revient à la table pour tout, et à l'heure du monde.</summary>
        public static string ResetAll()
        {
            Values.Clear();
            Minute = null;
            Stamp++;
            return "Table et heure du monde.";
        }

        /// <summary>Montre la lumière de cette minute du jour (1230 : 20 h 30) sans toucher à l'heure du monde ; une valeur négative y revient.</summary>
        public static string ShowMinute(double minute)
        {
            if (!Application.isEditor) return "Réglage réservé à l'éditeur.";
            if (double.IsNaN(minute) || double.IsInfinity(minute)) return "Minute refusée.";
            Minute = minute < 0 ? (double?)null : minute;
            Stamp++;
            return Minute.HasValue ? "Lumière de la minute " + Text(minute) : "Heure du monde.";
        }

        /// <summary>Tous les noms, un par ligne, avec la valeur montrée à cette image.</summary>
        public static string Names()
        {
            var text = new StringBuilder("Moments : " + string.Join(", ", LightTable.Moments) + "\n");
            for (int i = 0; i < LightTable.Names.Count; i++) text.Append(LightTable.Names[i]).Append(" = ").Append(Text(StyleWorld.Shown((LightValue)i))).Append('\n');
            return text.ToString();
        }

        private static string Text(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);
    }
}
