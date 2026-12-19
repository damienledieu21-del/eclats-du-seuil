using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.23.22 (décision de Damien du 19 décembre 2026, 0 h 45 : « un écran Troupe pour choisir qui suit le héros », plutôt qu'un bouton
    /// « Engager à la place de… » à la Guilde) : l'onglet « Troupe » du livre (touche G, ou l'onglet au doigt). En haut, les places prises
    /// sur les places ouvertes (« Places : 2/2 ») ; dessous, une carte par compagnon recruté ou mercenaire engagé (genre et rôle, nom,
    /// description, état : te suit, attend, à terre jusqu'à la halte) avec un bouton « Suivre » ou « Attendre ». Le motif d'un bouton grisé
    /// (places prises, à terre, combat en cours) est écrit sous lui ; le résultat du dernier geste s'écrit à la place de l'aide. Toute action
    /// passe par <see cref="AdventureSession.FollowCompanion"/> et <see cref="AdventureSession.WaitCompanion"/>, donc par le cœur.
    /// </summary>
    public sealed partial class AdventureBook
    {
        /// <summary>Cartes de la troupe par page : deux colonnes de cinq.</summary>
        private const int TroopRows = 5, TroopColumns = 2;

        /// <summary>Largeur et hauteur d'une carte de la troupe (celles du tableau de la Guilde, un peu plus hautes).</summary>
        /// <summary>Corps et largeur de l'aide (deux lignes au plus, sans rétrécir).</summary>
        internal const float TroopHintFont = 16f, TroopHintWidth = 1376f;

        private const float TroopCardWidth = 700f, TroopCardHeight = 98f, TroopCardStep = 108f, TroopTop = 236f;

        private UiText _troopSlots, _troopHint, _troopEmpty;
        private readonly List<ContractRow> _troopRows = new List<ContractRow>();
        private Pager _troopPager;
        private IReadOnlyList<TroopMember> _troopData = System.Array.Empty<TroopMember>();
        private string _troopNote;
        private float _troopNoteAt = -99f;

        private void BuildTroop(RectTransform page)
        {
            _troopSlots = Text(page, UiFace.Title, 30f, Color.white, TextAnchor.MiddleLeft, 62f, 170f, 600f, 36f, 0f, 0.5f, 3f);
            _troopSlots.Gold();
            // Relecture indépendante de la PR #394 : l'aide ne rétrécit pas (au téléphone, le plancher de 55 % la rendait minuscule) ; corps
            // 16, deux lignes au plus dans 1 376 (TroopHintFont, TroopHintWidth : testé), retour à la ligne.
            _troopHint = Text(page, UiFace.Body, TroopHintFont, UiKit.Muted, TextAnchor.UpperLeft, 62f, 194f, TroopHintWidth, 40f, 0f, 0f);
            _troopHint.Wrap();
            _troopEmpty = Text(page, UiFace.Body, 20f, UiKit.Muted, TextAnchor.MiddleCenter, 750f, 460f, 1100f, 80f, 0.5f, 0.5f);
            _troopEmpty.Wrap();
            for (int i = 0; i < TroopRows * TroopColumns; i++)
            {
                int index = i;
                float x = 40f + (i / TroopRows) * (TroopCardWidth + 20f), y = TroopTop + (i % TroopRows) * TroopCardStep;
                ContractRow row = MakeContractRow(page, x, y, TroopCardWidth, TroopCardHeight, () => TroopAction(index));
                FitGuildCard(row, TroopCardWidth, TroopCardHeight);   // texte arrêté avant la colonne du bouton, note sous le bouton
                ShowBar(row, false);
                UiKit.Show(row.Row, false);
                _troopRows.Add(row);
            }
            _troopPager = new Pager(page, TroopRows * TroopColumns, 750f, 818f, 30f);
        }

        private void TroopAction(int index)
        {
            int at = (_troopPager != null ? _troopPager.First : 0) + index;
            if (_session == null || at >= _troopData.Count) return;
            TroopMember m = _troopData[at];
            if (m.Following) _session.WaitCompanion(m.Id);
            else _session.FollowCompanion(m.Id);
            // Comme au tableau de la Guilde (V3.23.21) : les annonces du HUD passent sous le livre ouvert ; le résultat s'écrit ici aussi.
            _troopNote = _session.TroopNote;
            _troopNoteAt = Time.unscaledTime;
            Debug.Log("Troupe : « " + (m.Following ? "Attendre" : "Suivre") + " » sur « " + m.Name + " » → " + (_troopNote ?? "sans réponse"));   // V3.23.24
        }

        /// <summary>Une image de l'écran Troupe.</summary>
        private void RefreshTroop(AdventureSession a)
        {
            _title.Value = a.Text("text.ui.v32322.troop.title");
            _subtitle.Value = a.Text("text.ui.v32322.troop.subtitle");
            _troopData = a.Troop();   // gardée dans la session tant que la troupe et le combat ne changent pas
            _troopSlots.Value = a.TroopSlotsText;
            bool noted = _troopNote != null && Time.unscaledTime - _troopNoteAt < MercenaryNoteSeconds;
            _troopHint.Value = noted ? _troopNote : a.Text("text.ui.v32322.troop.hint");
            _troopHint.Color = noted ? UiKit.Dawn : UiKit.Muted;
            _troopEmpty.Value = _troopData.Count == 0 ? a.Text("text.ui.v32322.troop.empty") : "";
            _troopPager.Refresh(_troopData.Count);
            for (int i = 0; i < _troopRows.Count; i++)
            {
                ContractRow row = _troopRows[i];
                int at = _troopPager.First + i;
                bool used = at < _troopData.Count;
                UiKit.Show(row.Row, used);
                if (!used) continue;
                TroopMember m = _troopData[at];
                row.Kind.Value = m.Kind;
                row.Name.Value = m.Name;
                row.Objective.Value = m.Summary;
                row.Reward.Value = m.StateText;
                row.Reward.Color = m.State == TroopState.Down ? UiKit.Danger : m.State == TroopState.Follows ? UiKit.Teal : UiKit.Muted;
                ShowBar(row, false);
                row.Button.Text.Value = m.Action;
                row.Button.Enable(m.CanAct);
                row.Note.Value = m.Refusal ?? "";
            }
        }
    }
}
