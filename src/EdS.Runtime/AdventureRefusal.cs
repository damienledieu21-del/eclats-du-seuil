using System;
using System.Collections.Generic;
using System.IO;

namespace EdS.Runtime
{
    /// <summary>
    /// Essai du 28 décembre 2026 : quand l'aventure ne peut pas s'ouvrir (données ou sauvegarde refusées), le jeu le dit sur un écran à part,
    /// avec « Réessayer » et « Quitter », au lieu d'ouvrir l'arène d'entraînement. Ici, ses textes (écrits dans le programme : les textes des
    /// données sont peut-être justement ce qui ne se lit pas) ; le détail technique va dans le journal du jeu seulement.
    /// </summary>
    public static class AdventureRefusal
    {
        public const string Title = "L'aventure ne peut pas s'ouvrir";

        public const string Untouched = "Ta sauvegarde n'a pas été modifiée.";

        public const string Retry = "Réessayer";

        public const string Quit = "Quitter";

        public const string SaveUnreadable = "Ta sauvegarde n'a pas pu être lue par cette version du jeu.";

        public const string DataRefused = "Les données du jeu n'ont pas pu être lues : le jeu est sans doute à reconstruire.";

        public const string FileBlocked = "Un fichier du jeu ou de la sauvegarde n'a pas pu être ouvert.";

        public const string Unexpected = "Une erreur a arrêté l'ouverture de l'aventure.";

        public const string NewerSave = "Cette partie vient d'une version plus récente du jeu.";

        public const string Restored = "Ta sauvegarde a été remise à sa place.";

        public const string NotSetAside = "La sauvegarde n'a pas pu être mise de côté : rien n'a changé.";

        /// <summary>Quand l'ancienne partie n'a pas pu revenir à sa place.</summary>
        public static string KeptAt(string path) => "Ton ancienne partie est gardée ici : " + path;

        private const string NewerMark = " (version plus récente)";

        /// <summary>La sauvegarde est-elle en cause (l'écran propose alors « Nouvelle partie ») ?</summary>
        public static bool SaveInCause(Exception error) =>
            error is InvalidDataException && error.Message.StartsWith(SavePrefix, StringComparison.Ordinal);

        /// <summary>Préfixe des messages de sauvegarde refusée (<see cref="AdventureSession"/>).</summary>
        public const string SavePrefix = "Sauvegarde refusée";

        /// <summary>Ce qui ne va pas, en une phrase, d'après l'erreur <paramref name="error"/> de l'ouverture.</summary>
        public static string Sentence(Exception error)
        {
            if (error is null) throw new ArgumentNullException(nameof(error));
            if (error.Message.StartsWith(SavePrefix + NewerMark, StringComparison.Ordinal)) return NewerSave;
            if (error is InvalidDataException) return SaveInCause(error) ? SaveUnreadable : DataRefused;
            if (error is IOException || error is UnauthorizedAccessException) return FileBlocked;
            return Unexpected;
        }

        /// <summary>
        /// Une sauvegarde présente mais illisible (ainsi que sa copie de secours, <see cref="AdventureSession.SaveProblem"/>) arrête l'ouverture :
        /// la nouvelle partie que le cœur préparerait finirait par écrire par-dessus.
        /// </summary>
        public static void RequireReadableSave(string? saveProblem, bool fromNewer)
        {
            if (saveProblem != null) throw new InvalidDataException(SavePrefix + (fromNewer ? NewerMark : "") + " : " + saveProblem);
        }
    }

    /// <summary>Ce qu'une rangée de l'écran de refus déclenche.</summary>
    public enum RefusalAction
    {
        None = 0,
        Retry,
        NewGame,
        Quit,
        Back,
        ConfirmNew,
    }

    /// <summary>
    /// Menu de l'écran de refus, sans Unity, sur le modèle de <see cref="TitleMenu"/> : « Réessayer », « Nouvelle partie » (seulement quand la
    /// sauvegarde est en cause, avec la même confirmation que l'écran titre), « Quitter ». Clavier, souris et doigt n'appellent que ces méthodes.
    /// </summary>
    public sealed class RefusalMenu
    {
        private readonly bool _saveInCause;
        private readonly List<RefusalAction> _items = new List<RefusalAction>();

        public RefusalMenu(bool saveInCause)
        {
            _saveInCause = saveInCause;
            Show(false, RefusalAction.Retry);
        }

        public bool Confirming { get; private set; }

        public int Selected { get; private set; }

        public int Count => _items.Count;

        public RefusalAction ItemAt(int index) => _items[index];

        private void Show(bool confirming, RefusalAction selected)
        {
            Confirming = confirming;
            _items.Clear();
            if (confirming)
            {
                _items.Add(RefusalAction.Back);   // par défaut : ne rien effacer
                _items.Add(RefusalAction.ConfirmNew);
            }
            else
            {
                _items.Add(RefusalAction.Retry);
                if (_saveInCause) _items.Add(RefusalAction.NewGame);
                _items.Add(RefusalAction.Quit);
            }
            Selected = Math.Max(0, _items.IndexOf(selected));
        }

        public void Move(int step) => Selected = (((Selected + step) % _items.Count) + _items.Count) % _items.Count;

        public void Hover(int index)
        {
            if (index >= 0 && index < _items.Count) Selected = index;
        }

        /// <summary>Valide la rangée choisie ; rend ce que l'hôte doit faire (Réessayer, Nouvelle partie confirmée, Quitter).</summary>
        public RefusalAction Activate()
        {
            RefusalAction action = _items[Selected];
            switch (action)
            {
                case RefusalAction.NewGame:
                    Show(true, RefusalAction.Back);
                    return RefusalAction.None;
                case RefusalAction.Back:
                    Back();
                    return RefusalAction.None;
                case RefusalAction.ConfirmNew:
                    Show(false, RefusalAction.Retry);
                    return RefusalAction.NewGame;
                default:
                    return action;
            }
        }

        /// <summary>Échap, ou Retour d'Android : quitte la confirmation (la page principale ne se quitte pas).</summary>
        public void Back()
        {
            if (Confirming) Show(false, RefusalAction.NewGame);
        }

        public static string Label(RefusalAction action)
        {
            switch (action)
            {
                case RefusalAction.Retry: return AdventureRefusal.Retry;
                case RefusalAction.NewGame: return TitleMenu.Label(TitleAction.NewGame);
                case RefusalAction.Quit: return AdventureRefusal.Quit;
                case RefusalAction.ConfirmNew: return TitleMenu.Label(TitleAction.ConfirmNew);
                case RefusalAction.Back: return "Non, garder ma partie";
                default: return "";
            }
        }
    }
}
