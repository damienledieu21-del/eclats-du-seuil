using System.Collections.Generic;
using EdS.Runtime;
using EdS.World;
using UnityEngine;
using UnityEngine.UI;

namespace EdS.Game
{
    /// <summary>
    /// Sous-lot V1.1 : la carte (L) propose le voyage rapide vers un point sûr découvert. Une colonne à gauche de la carte peinte : un bouton
    /// par point sûr découvert (grisé là où l'on est, ou en plein combat, avec la raison), dans l'ordre des données. Le voyage passe par
    /// <see cref="AdventureSession.Travel"/> (sauvegarde, puis nouvelle session au point d'arrivée) ; réussi, le panneau se ferme.
    /// Relecture de la PR #72 : au-delà de sept points sûrs (une zone peut en avoir 32), des pages.
    /// </summary>
    public sealed partial class AdventureBook
    {
        private const int TravelButtons = 7;

        /// <summary>V3.27.1 : largeur d'un bouton de voyage : la colonne prend toute la marge à gauche de la carte peinte.</summary>
        private const float TravelWidth = 230f;

        private readonly List<UiButton> _travel = new List<UiButton>();
        private IReadOnlyList<TravelDestination> _destinations = new TravelDestination[0];
        private RectTransform _travelPanel;
        private UiText _travelTitle, _travelHint, _travelState;
        private Pager _travelPager;

        private void BuildTravel(RectTransform page)
        {
            _travelPanel = UiKit.Node(page, "Voyage rapide");
            UiKit.Place(_travelPanel, new Vector2(46f, 166f), new Vector2(TravelWidth + 32f, 620f), Vector2.zero);
            UiKit.Fill(UiKit.Image(_travelPanel, "Dalle", UiKit.WindowSprite(), new Color(1f, 1f, 1f, 0.92f), Image.Type.Sliced).rectTransform);
            _travelTitle = Text(_travelPanel, UiFace.Title, 20f, Color.white, TextAnchor.MiddleLeft, 18f, 30f, 210f, 26f, 0f, 0.5f, 2f);
            _travelTitle.Gold();
            _travelHint = Text(_travelPanel, UiFace.Body, 14f, UiKit.Muted, TextAnchor.UpperLeft, 18f, 50f, 204f, 40f, 0f, 0f);
            _travelHint.Wrap();
            for (int i = 0; i < TravelButtons; i++)
            {
                int index = i;
                UiButton go = UiKit.Button(_travelPanel, "Voyager", "bouton_sobre", "", UiFace.Bold, 14f, UiKit.Ink, () => Travel(index), () => RefuseTravel(index));
                UiKit.Place(go.Rect, new Vector2(TravelWidth / 2f + 16f, 104f + i * 50f), new Vector2(TravelWidth, 44f), new Vector2(0.5f, 0f));
                _travel.Add(go);
            }
            _travelPager = new Pager(_travelPanel, TravelButtons, TravelWidth / 2f + 16f, 104f + TravelButtons * 50f + 18f, 36f);
            _travelState = Text(_travelPanel, UiFace.Body, 14f, UiKit.Endurance, TextAnchor.UpperLeft, 18f, 510f, 204f, 90f, 0f, 0f);
            _travelState.Wrap();
        }

        /// <summary>
        /// V2.70 (revue Codex de la PR #284) : le message du refus d'un clic sur un voyage grisé est affiché dans la colonne du voyage, par-dessus
        /// rien d'autre : le livre (ordre 15) couvre les annonces du HUD (ordre 10). Il reste jusqu'au prochain clic ou à une page tournée.
        /// </summary>
        private string _travelNotice;

        /// <summary>
        /// V2.70 (essai joué du 30 novembre 2026, point 5 : « voyage rapide refusé sans explication ») : un clic sur un voyage grisé dit pourquoi
        /// (en combat, point pas découvert, déjà là), au lieu du seul son d'erreur.
        /// </summary>
        private void RefuseTravel(int row)
        {
            int index = _travelPager.First + row;
            if (_session == null || index >= _destinations.Count) return;
            TravelDestination d = _destinations[index];
            TravelRefusal refusal = _session.CanTravel(d.Zone, d.SafePoint);
            _travelNotice = refusal != TravelRefusal.None ? _session.Text("text.ui.travel." + refusal.ToString().ToLowerInvariant()) : null;
        }

        /// <summary>Bouton de rang <paramref name="row"/> de la page affichée.</summary>
        private void Travel(int row)
        {
            int index = _travelPager.First + row;
            if (_session == null || index >= _destinations.Count) return;
            _travelNotice = null;
            TravelDestination d = _destinations[index];
            // V3.05 (8e partie) (essai du 7 décembre 2026 : 0,7 s figé au clic avant l'écran de chargement) : le voyage est demandé au jeu,
            // qui met l'écran noir d'abord et voyage à l'image suivante (TakeTravel).
            if (_session.CanTravel(d.Zone, d.SafePoint) == TravelRefusal.None)
            {
                _travelChosen = d;
                _request = Request.Close;
            }
        }

        /// <summary>V3.05 (8e partie) : le voyage choisi, pris une seule fois par le jeu ; null sinon.</summary>
        public TravelDestination TakeTravel()
        {
            TravelDestination d = _travelChosen;
            _travelChosen = null;
            return d;
        }

        private TravelDestination _travelChosen;

        /// <summary>Une image de la colonne du voyage rapide : points sûrs découverts, et la raison si le voyage n'est pas possible.</summary>
        private void RefreshTravel(AdventureSession a)
        {
            _destinations = a.TravelDestinations();
            _travelTitle.Value = a.Text("text.ui.travel.title");
            _travelHint.Value = a.Text("text.ui.travel.hint");
            TravelRefusal blocked = TravelRefusal.None;
            _travelPager.Refresh(_destinations.Count);
            for (int i = 0; i < _travel.Count; i++)
            {
                int index = _travelPager.First + i;
                bool used = index < _destinations.Count;
                UiKit.Show(_travel[i].Rect, used);
                if (!used) continue;
                TravelDestination d = _destinations[index];
                TravelRefusal refusal = a.CanTravel(d.Zone, d.SafePoint);
                // Le point où l'on est (« Tu es ici ») est grisé sans raison affichée : seule une raison qui bloque les autres s'affiche.
                if (refusal != TravelRefusal.None && refusal != TravelRefusal.AlreadyHere && blocked == TravelRefusal.None) blocked = refusal;
                // V3.16 : le nom avec le niveau de départ du lieu ; V3.27.1 : sur deux lignes, à une taille qui tient dans le bouton.
                (string label, float size) = MapNames.Button(d.Name, a.TravelDetail(d), TravelWidth - 22f, 14f);
                _travel[i].Text.Size = size;
                _travel[i].Text.Value = label;
                _travel[i].Enable(refusal == TravelRefusal.None);
            }
            _travelState.Value = !string.IsNullOrEmpty(_travelNotice) ? _travelNotice
                : blocked == TravelRefusal.None ? "" : a.Text("text.ui.travel." + blocked.ToString().ToLowerInvariant());
        }
    }
}
