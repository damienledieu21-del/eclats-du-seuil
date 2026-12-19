using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace EdS.Game
{
    /// <summary>
    /// V3.23 (chantier 29 du plan alpha) : les mercenaires de la Guilde, au tableau de la maîtresse de guilde. Un bouton « Mercenaires »
    /// remplace les contrats du jour par les six mercenaires (rôle, rang demandé, paie) : « Engager » (paie retirée, il rejoint la troupe et
    /// suit le personnage dès la session en cours) ou « Renvoyer ». Le motif d'un refus s'affiche sur la ligne.
    /// </summary>
    public sealed partial class AdventureBook
    {
        private UiButton _mercToggle;
        private bool _mercShown;
        private readonly List<ContractRow> _mercRows = new List<ContractRow>();
        private IReadOnlyList<MercenaryOffer> _mercData = System.Array.Empty<MercenaryOffer>();

        private void BuildMercenaries(RectTransform page)
        {
            _mercToggle = UiKit.Button(page, "Mercenaires", "bouton_sobre", "", UiFace.Bold, 16f, UiKit.Ink, () => _mercShown = !_mercShown);
            UiKit.Place(_mercToggle.Rect, new Vector2(1220f, 834f), new Vector2(200f, 44f), new Vector2(1f, 0.5f));
            for (int i = 0; i < BoardRows; i++)
            {
                int index = i;
                ContractRow row = MakeContractRow(page, 740f, 192f + i * 100f, 700f, MercenaryCardHeight, () => MercenaryAction(index));
                FitGuildCard(row, 700f, MercenaryCardHeight);   // V3.23.21 : la description reste dans la carte
                UiKit.Show(row.Row, false);
                _mercRows.Add(row);
            }
        }

        /// <summary>V3.23.21 : hauteur d'une carte de mercenaire ou de contrat du tableau (six cartes tous les 100).</summary>
        private const float MercenaryCardHeight = 92f;

        /// <summary>V3.23.21 : combien de secondes le résultat du dernier « Engager » ou « Renvoyer » reste écrit sous les cartes.</summary>
        private const float MercenaryNoteSeconds = 8f;

        private string _mercNote;
        private float _mercNoteAt = -99f;

        private void MercenaryAction(int index)
        {
            if (_session == null || index >= _mercData.Count) return;
            MercenaryOffer m = _mercData[index];
            if (m.Hired) _session.DismissMercenary(m.Id);
            else _session.HireMercenary(m.Id);
            // V3.23.21 (essai du 19 décembre 2026 : « Engager » ne disait rien) : les annonces du HUD passent sous les écrans ouverts ; le
            // résultat (accord ou motif du refus) s'écrit aussi dans le tableau, à la place de l'aide, quelques secondes.
            _mercNote = _session.MercenaryNote;
            _mercNoteAt = Time.unscaledTime;
            // V3.23.24 (essai du 19 décembre 2026 : « Engager » sans effet visible) : le clic arrivé ici est écrit dans Player.log, avec son résultat.
            Debug.Log("Guilde : « " + (m.Hired ? "Renvoyer" : "Engager") + " » sur « " + m.Name + " » → " + (_mercNote ?? "sans réponse"));
        }

        /// <summary>
        /// V3.23.21 (essai du 19 décembre 2026 : la description de Nahla Serein sortait de sa carte, sous le bouton) : comme les cartes de la
        /// Fosse (V3.23.4), le texte d'une carte du tableau (mercenaires et contrats) s'arrête avant la colonne du bouton et de la note
        /// (<see cref="BookLayout.CardTextWidth"/>), revient à la ligne (deux lignes pour la description, corps 13) et rétrécit au besoin ;
        /// la note prend la place sous le bouton.
        /// </summary>
        private static void FitGuildCard(ContractRow row, float cardWidth, float cardHeight)
        {
            float width = (float)BookLayout.CardTextWidth(cardWidth);
            UiKit.Place(row.Kind.Rect, new Vector2(14f, 11f), new Vector2(300f, 14f), new Vector2(0f, 0.5f));
            UiKit.Place(row.Name.Rect, new Vector2(14f, 29f), new Vector2(width, 22f), new Vector2(0f, 0.5f));
            UiKit.Place(row.Objective.Rect, new Vector2(14f, 55f), new Vector2(width, 30f), new Vector2(0f, 0.5f));
            UiKit.Place(row.Reward.Rect, new Vector2(14f, 80f), new Vector2(width, 16f), new Vector2(0f, 0.5f));
            row.Objective.ShrinksToFit = true;
            row.Objective.Size = 13f;
            row.Reward.ShrinksToFit = true;
            row.Reward.Size = 13f;
            float noteHeight = (float)BookLayout.CardNoteHeight(cardHeight);
            UiKit.Place(row.Note.Rect, new Vector2(cardWidth - 14f, (float)BookLayout.CardNoteTop + noteHeight / 2f),
                new Vector2((float)BookLayout.CardNoteWidth, noteHeight), new Vector2(1f, 0.5f));
            row.Note.Size = (float)BookLayout.CardNoteFont;
            row.Note.ShrinksToFit = true;
        }

        private void RefreshMercenaries(AdventureSession a)
        {
            if (_mercToggle == null) return;
            bool any = a.Companions != null;
            UiKit.Show(_mercToggle.Rect, any);
            if (!any) _mercShown = false;
            _mercToggle.Text.Value = _mercShown ? a.Text("text.ui.guild.title") : a.Text("text.ui.v323.companion.board");
            // V3.23.10 (essai en jeu du 15 décembre 2026 : « Contrats du jour » restait au-dessus des mercenaires) : le titre de la colonne,
            // les pages et l'aide des contrats suivent l'onglet.
            if (_boardColumnTitle != null) _boardColumnTitle.Value = a.Text(_mercShown ? "text.ui.v323.companion.board" : "text.ui.guild.board");
            if (_mercShown) _boardPager?.Hide();
            bool noted = _mercShown && _mercNote != null && Time.unscaledTime - _mercNoteAt < MercenaryNoteSeconds;
            if (_boardHint != null) _boardHint.Value = noted ? _mercNote : _mercShown ? a.Text("text.ui.v32310.mercenaries_hint") : a.Text("text.ui.guild.board_hint");
            foreach (ContractRow row in _boardRows) if (_mercShown) UiKit.Show(row.Row, false);   // (V3.23.21 : RefreshGuild ne les montre plus sous les mercenaires)
            _mercData = _mercShown ? a.Mercenaries() : System.Array.Empty<MercenaryOffer>();   // gardés par tick dans la session (pas de liste neuve par image)
            for (int i = 0; i < _mercRows.Count; i++)
            {
                ContractRow row = _mercRows[i];
                bool used = _mercShown && i < _mercData.Count;
                UiKit.Show(row.Row, used);
                if (!used) continue;
                MercenaryOffer m = _mercData[i];
                row.Kind.Value = string.Format(a.Text("text.ui.v323.companion.role_rank"), m.Role, m.Rank);
                row.Name.Value = m.Name;
                row.Objective.Value = m.Summary;
                row.Reward.Value = string.Format(a.Text("text.ui.v323.companion.price"), m.Price);
                ShowBar(row, false);
                row.Button.Text.Value = a.Text(m.Hired ? "text.ui.v323.companion.dismiss" : "text.ui.v323.companion.hire");
                row.Button.Enable(m.Hired || m.Refusal == null);
                row.Note.Value = m.Hired ? "" : m.Refusal ?? "";
            }
        }
    }
}
