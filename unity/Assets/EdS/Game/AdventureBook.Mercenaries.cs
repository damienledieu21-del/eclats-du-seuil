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
                ContractRow row = MakeContractRow(page, 740f, 192f + i * 100f, 700f, 92f, () => MercenaryAction(index));
                UiKit.Show(row.Row, false);
                _mercRows.Add(row);
            }
        }

        private void MercenaryAction(int index)
        {
            if (_session == null || index >= _mercData.Count) return;
            MercenaryOffer m = _mercData[index];
            if (m.Hired) _session.DismissMercenary(m.Id);
            else _session.HireMercenary(m.Id);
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
            if (_boardHint != null) _boardHint.Value = _mercShown ? a.Text("text.ui.v32310.mercenaries_hint") : a.Text("text.ui.guild.board_hint");
            foreach (ContractRow row in _boardRows) if (_mercShown) UiKit.Show(row.Row, false);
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
                UiKit.Show(row.Bar, false);
                row.Button.Text.Value = a.Text(m.Hired ? "text.ui.v323.companion.dismiss" : "text.ui.v323.companion.hire");
                row.Button.Enable(m.Hired || m.Refusal == null);
                row.Note.Value = m.Hired ? "" : m.Refusal ?? "";
            }
        }
    }
}
