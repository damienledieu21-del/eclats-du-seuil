using System;
using System.Collections.Generic;
using EdS.Domain.Numerics;
using EdS.Domain.Space;
using EdS.World;

namespace EdS.Runtime
{
    /// <summary>V3.24.3 : une carte postale de l'album, telle que le livre la montre.</summary>
    public sealed class PostcardEntry
    {
        public string Id { get; }

        /// <summary>Nom de la carte (« La cascade gelée »), même absente de l'album (l'album montre ce qui manque, sans dire où).</summary>
        public string Name { get; }

        /// <summary>Légende de la carte, une fois à l'album ; vide avant.</summary>
        public string Caption { get; }

        /// <summary>Indice, tant que la carte manque ; vide après.</summary>
        public string Clue { get; }

        /// <summary>Illustration fixe (peinture livrée) : nom du fichier (<see cref="PhotoRules.PaintingPath"/>).</summary>
        public string Painting { get; }

        public bool Found { get; }

        public PostcardEntry(string id, string name, string caption, string clue, string painting, bool found)
        {
            Id = id;
            Name = name;
            Caption = caption;
            Clue = clue;
            Painting = painting;
            Found = found;
        }
    }

    /// <summary>V3.24.3 : l'album des cartes postales (toutes, dans l'ordre de la liste) et le compte.</summary>
    public sealed class PostcardAlbum
    {
        public IReadOnlyList<PostcardEntry> Cards { get; }
        public int Found { get; }
        public int Total => Cards.Count;

        public PostcardAlbum(IReadOnlyList<PostcardEntry> cards, int found)
        {
            Cards = cards;
            Found = found;
        }
    }

    public sealed partial class AdventureSession
    {
        private string? _postcardHinted;

        /// <summary>V3.24.3 : le mode photo peut s'ouvrir maintenant (hors combat, héros présent), sinon le motif.</summary>
        public PostcardRefusal PhotoModeRefusal => World.PhotoModeRefusal;

        /// <summary>V3.24.3 : ouvre le mode photo s'il le peut, sinon dit pourquoi (en combat…) ; rend vrai s'il s'ouvre.</summary>
        public bool TryOpenPhotoMode()
        {
            PostcardRefusal why = PhotoModeRefusal;
            if (why == PostcardRefusal.None) return true;
            if (PhotoRules.RefusalKey(why) is string key) Say(key);
            return false;
        }

        /// <summary>V3.24.3 : l'album, recalculé à chaque appel (vingt-deux cartes au plus : rien de coûteux).</summary>
        public PostcardAlbum Album()
        {
            var cards = new List<PostcardEntry>(Postcards.All.Count);
            int found = 0;
            foreach (PostcardSpot s in Postcards.All)
            {
                bool has = World.HasPostcard(s.Id);
                if (has) found++;
                cards.Add(new PostcardEntry(s.Id, Text(s.NameKey), has ? Text(s.CaptionKey) : "", has ? "" : Text(s.ClueKey), s.Painting, has));
            }
            return new PostcardAlbum(cards, found);
        }

        /// <summary>
        /// V3.24.3 : une photo vient d'être prise, l'objectif tourné vers (<paramref name="aimX"/>, <paramref name="aimZ"/>) au sol. Le cœur juge
        /// la carte postale (place, sens, moment, saison, temps) ; un message le dit : carte ajoutée, déjà là, ou ce qui manque au point de vue.
        /// Rend le point de vue dont la photo vaut la carte (null sinon) : l'affichage y range une copie de la photo, à côté de l'illustration.
        /// </summary>
        public PostcardSpot? TakePhoto(double aimX, double aimZ)
        {
            var aim = new GroundVector(Fixed.FromRaw(checked((long)Math.Round(Clamp(aimX) * 10000))), Fixed.FromRaw(checked((long)Math.Round(Clamp(aimZ) * 10000))));
            PostcardRefusal why = World.TakePostcard(aim, out PostcardSpot? spot, out bool added);
            if (why == PostcardRefusal.None && spot != null)
            {
                Say(added ? "text.ui.v3243.postcard_added" : "text.ui.v3243.postcard_again", Text(spot.NameKey));
                if (added)
                {
                    PostcardAlbum album = Album();
                    if (album.Found == album.Total) Say("text.ui.v3243.album_complete");
                }
                return spot;
            }
            if (PhotoRules.RefusalKey(why) is string key) Say(key);
            return null;
        }

        private static double Clamp(double v) => double.IsNaN(v) ? 0.0 : Math.Max(-1000.0, Math.Min(1000.0, v));

        /// <summary>
        /// V3.24.3 : en arrivant à un point de vue dont la carte manque à l'album, un message discret, une fois par passage (rien hors des
        /// points de vue, rien pour une carte déjà là). À appeler à chaque image ; ne change rien à la partie.
        /// </summary>
        public void WatchViewpoints()
        {
            PostcardSpot? here = World.PostcardSpotHere;
            string? id = here?.Id;
            if (id == _postcardHinted) return;
            _postcardHinted = id;
            if (here != null && !World.HasPostcard(here.Id)) Say("text.ui.v3243.viewpoint_here");
        }
    }
}
