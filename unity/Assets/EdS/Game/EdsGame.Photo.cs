using System;
using EdS.Runtime;
using EdS.World;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.24.3 (décision de Damien du 19 décembre 2026, mode photo et cartes postales) : le mode photo dans l'aventure. F12 (ou le bouton
    /// « Mode photo » de l'album, seul accès au toucher) l'ouvre hors combat, hors dialogue et hors écran ; ouvert, il met le monde du solo en
    /// pause comme un écran du livre (l'heure est figée à l'image), cache l'interface et prend la caméra ; F12, Échap ou « Quitter » le
    /// ferment. La photo est jugée par le cœur (<see cref="AdventureSession.TakePhoto"/> : carte postale au bon point de vue) puis capturée
    /// dans le dossier « Photos » du joueur (<see cref="PhotoMode.Capture"/>).
    /// </summary>
    public sealed partial class EdsGame
    {
        private readonly PhotoMode _photo = new PhotoMode();

        private static readonly KeyCode PhotoKeyCode = (KeyCode)Enum.Parse(typeof(KeyCode), KeyBindings.PhotoKey);   // KeyCode.F12

        /// <summary>
        /// Une image du mode photo, avant les commandes de l'aventure. Rend vrai si le mode est ouvert à cette image (ou vient de se fermer) :
        /// aucune autre commande ne lit alors le clavier (Échap ne met pas en pause, F ne parle à personne).
        /// </summary>
        private bool UpdatePhoto(AdventureSession a, bool blocked)
        {
            if (!_photo.Active)
            {
                bool asked = _book != null && _book.TakePhotoModeRequest();
                bool calm = !blocked && _screens.Open == AdventureScreens.Panel.None && a.Dialogue == null && a.CardTable == null && !TalentsOpen && !_paused
                    && !a.MustContinue && !(_stage != null && _stage.Blocking) && _homeCarry == null && !a.ChronicleOpen;   // V3.24.2 : ni la chronique du Bourg ouverte
                asked |= calm && Input.GetKeyDown(PhotoKeyCode);
                if (!blocked) a.WatchViewpoints();   // un message discret en arrivant à un point de vue dont la carte manque
                if (!asked || blocked) return false;
                if (!a.TryOpenPhotoMode()) return false;   // en combat : refusé, avec son message
                _screens.Close();
                _paused = false;
                _photo.Open(_camera.Camera);
                return true;
            }
            if (_photo.LeaveAsked(PhotoKeyCode) || a.PhotoModeRefusal != PostcardRefusal.None)
            {
                _photo.Close(_camera.Camera);
                _camera.Place();   // la caméra du jeu reprend sa place derrière le héros
                return true;
            }
            _photo.ReadSettings(_camera.Camera, _arena.Player);
            if (_photo.TakeAsked())
            {
                (double x, double z) = _photo.Aim(_camera.Camera);
                PostcardSpot spot = a.TakePhoto(x, z);
                foreach (string message in a.DrainMessages())
                {
                    _photo.Notice(message);
                    Say(message);
                }
                _photo.Capture(this, spot?.Id, (what, saved, copyError) => _photo.Notice(copyError != null
                    ? string.Format(a.Text("text.ui.v3243.saved_without_album"), what, copyError)   // la photo est là, seule la copie de l'album manque
                    : string.Format(a.Text(saved ? "text.ui.v3243.saved" : "text.ui.v3243.save_failed"), what)));
            }
            return true;
        }

        /// <summary>À la sortie de l'aventure : plus de mode photo.</summary>
        private void LeavePhoto()
        {
            if (_photo.Active) _photo.Close(_camera != null ? _camera.Camera : null);
        }
    }
}
