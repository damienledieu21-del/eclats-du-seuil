using System.Collections.Generic;
using EdS.Runtime;
using EdS.World;
using UnityEngine;
using UnityEngine.UI;

namespace EdS.Game
{
    /// <summary>
    /// V3.20 (forge poussée) : l'écran de la forge, ouvert depuis l'atelier (bouton « Forge poussée ») à la forge de Maëlle, chez Ysarn dans les
    /// hautes pierres ou au cœur du Seuil. À gauche, les pièces (portées puis du sac) ; au milieu, la pièce choisie et son amélioration (chance,
    /// prix, matériaux, aides qui montent la chance, avertissement si un échec fait perdre un niveau : il faut alors confirmer d'un second
    /// clic) ; à droite, les pierres serties (retirer intacte contre de l'or, ou briser : second clic), les pierres du sac (sertir), la rune
    /// gravée (effacer : second clic) et les runes du sac (graver ; remplacer une rune demande un second clic). Tout passe par
    /// <see cref="AdventureSession"/> : le cœur juge et tire ; un refus ne change rien et sa raison s'affiche dans les messages du jeu.
    /// </summary>
    public sealed partial class AdventureBook
    {
        // Revue Codex de la PR #367 : lignes et pages en règle pure (ForgePages, testée) ; pierres et runes du sac se feuillettent.
        private const int ForgeRows = ForgePages.PieceRows, GemRows = ForgePages.GemRows, RuneRows = ForgePages.RuneRows, SocketRows = ForgePages.SocketRows,
            AidRows = ForgePages.AidRows;

        private readonly List<(RectTransform Row, UiText Name, UiButton Act)> _fpPieces = new List<(RectTransform, UiText, UiButton)>();
        private readonly List<(RectTransform Row, UiText Name, UiButton Less, UiButton More)> _fpAids = new List<(RectTransform, UiText, UiButton, UiButton)>();
        private readonly List<(RectTransform Row, UiText Name, UiButton Keep, UiButton Break)> _fpSockets = new List<(RectTransform, UiText, UiButton, UiButton)>();
        private readonly List<(RectTransform Row, UiText Name, UiButton Act)> _fpGems = new List<(RectTransform, UiText, UiButton)>();
        private readonly List<(RectTransform Row, UiText Name, UiButton Act)> _fpRunes = new List<(RectTransform, UiText, UiButton)>();
        private readonly Dictionary<string, int> _fpAidCounts = new Dictionary<string, int>();
        private IReadOnlyList<ForgePieceLine> _fpLines = new ForgePieceLine[0];
        private IReadOnlyList<(string Item, string Text, int Count)> _fpGemLines = new (string, string, int)[0];
        private IReadOnlyList<(string Item, string Text, int Count)> _fpRuneLines = new (string, string, int)[0];
        private IReadOnlyList<(string Item, string Name, int ChancePercent, int Max, int Have)> _fpAidLines = new (string, string, int, int, int)[0];
        private ForgePieceLine _fpSelected;
        private bool _fpLost;   // la pièce choisie n'est plus là : rien n'est choisi d'office à sa place (jamais un autre exemplaire)
        private ForgeConfirmation _fpArmed;   // confirmation en attente, liée à l'état exact présenté (ForgeConfirmation)
        private int _fpOffset, _fpGemOffset, _fpRuneOffset;
        private UiText _fpGemPage, _fpRunePage;
        private UiButton _fpGemPrevious, _fpGemNext, _fpRunePrevious, _fpRuneNext;
        private UiText _fpPiecesTitle, _fpName, _fpInfo, _fpUpgradeTitle, _fpUpgrade, _fpWarn, _fpSocketsTitle, _fpGemsTitle, _fpRuneTitle, _fpRune, _fpRunesTitle, _fpActive;
        private UiButton _fpMore, _fpUpgradeButton, _fpErase, _craftForgeMore;

        private (RectTransform, UiText, UiButton) ForgeRow(RectTransform page, string name, float x, float y, float width, float button, System.Action click)
        {
            RectTransform row = UiKit.Node(page, name);
            UiKit.Place(row, new Vector2(x, y), new Vector2(width, 46f), Vector2.zero);
            Image back = UiKit.Image(row, "Fond", UiKit.Sprite("bouton_sobre", 12f), new Color(1f, 1f, 1f, 0.55f), Image.Type.Sliced);
            UiKit.Fill(back.rectTransform);
            UiText label = Text(row, UiFace.Bold, 14f, UiKit.Ink, TextAnchor.MiddleLeft, 12f, 23f, width - button - 24f, 40f, 0f, 0.5f);
            label.Wrap();
            label.ShrinksToFit = true;
            UiButton act = UiKit.Button(row, "Agir", "bouton", "", UiFace.Bold, 13f, new Color(0.1f, 0.05f, 0.02f), click);
            UiKit.Place(act.Rect, new Vector2(width - 6f, 23f), new Vector2(button, 34f), new Vector2(1f, 0.5f));
            return (row, label, act);
        }

        /// <summary>Le bouton « Forge poussée » de l'atelier (à la forge, chez le graveur, au cœur du Seuil).</summary>
        private void BuildCraftForgeButton(RectTransform page)
        {
            _craftForgeMore = UiKit.Button(page, "Forge poussée", "bouton", "", UiFace.Bold, 15f, new Color(0.1f, 0.05f, 0.02f),
                () => _pendingForgePanel = true);
            UiKit.Place(_craftForgeMore.Rect, new Vector2(1120f, 836f), new Vector2(260f, 40f), new Vector2(1f, 0.5f));
        }

        private bool _pendingForgePanel;

        private void BuildUpgrades(RectTransform page)
        {
            _fpPiecesTitle = Text(page, UiFace.Bold, 15f, UiKit.Muted, TextAnchor.MiddleLeft, 60f, 168f, ListWidth, 20f, 0f, 0.5f, 14f, true);
            for (int i = 0; i < ForgeRows; i++)
            {
                int index = i;
                _fpPieces.Add(ForgeRow(page, "Pièce", 60f, 190f + i * 54f, ListWidth, 110f, () => SelectForgePiece(index)));
            }
            _fpMore = UiKit.Button(page, "Suivantes", "bouton_sobre", "", UiFace.Bold, 14f, UiKit.Ink,
                () => { _fpOffset = KeyBindings.NextPage(_fpOffset, _fpLines.Count, ForgeRows); _fpArmed = null; });
            UiKit.Place(_fpMore.Rect, new Vector2(60f + ListWidth, 760f), new Vector2(160f, 36f), new Vector2(1f, 0.5f));

            // La pièce choisie et son amélioration.
            _fpName = Text(page, UiFace.Title, 24f, Color.white, TextAnchor.MiddleLeft, PlacedX, 186f, ListWidth, 30f, 0f, 0.5f, 2f);
            _fpName.Gold();
            _fpName.ShrinksToFit = true;
            _fpInfo = Text(page, UiFace.Body, 15f, UiKit.Ink, TextAnchor.UpperLeft, PlacedX, 208f, ListWidth, 96f, 0f, 0f);
            _fpInfo.Wrap();
            _fpInfo.ShrinksToFit = true;
            _fpUpgradeTitle = Text(page, UiFace.Bold, 15f, UiKit.Muted, TextAnchor.MiddleLeft, PlacedX, 318f, ListWidth, 20f, 0f, 0.5f, 14f, true);
            _fpUpgrade = Text(page, UiFace.Body, 15f, UiKit.Ink, TextAnchor.UpperLeft, PlacedX, 334f, ListWidth, 170f, 0f, 0f);
            _fpUpgrade.Wrap();
            _fpUpgrade.ShrinksToFit = true;
            for (int i = 0; i < AidRows; i++)
            {
                int index = i;
                RectTransform row = UiKit.Node(page, "Aide");
                UiKit.Place(row, new Vector2(PlacedX, 512f + i * 40f), new Vector2(ListWidth, 38f), Vector2.zero);
                UiText label = Text(row, UiFace.Body, 14f, UiKit.Ink, TextAnchor.MiddleLeft, 0f, 20f, ListWidth - 110f, 38f, 0f, 0.5f);
                label.Wrap();
                label.ShrinksToFit = true;
                UiButton less = UiKit.Button(row, "Moins", "bouton_sobre", "−", UiFace.Bold, 18f, UiKit.Ink, () => ChangeAid(index, -1));
                UiKit.Place(less.Rect, new Vector2(ListWidth - 56f, 20f), new Vector2(46f, 34f), new Vector2(1f, 0.5f));
                UiButton more = UiKit.Button(row, "Plus", "bouton_sobre", "+", UiFace.Bold, 18f, UiKit.Ink, () => ChangeAid(index, 1));
                UiKit.Place(more.Rect, new Vector2(ListWidth, 20f), new Vector2(46f, 34f), new Vector2(1f, 0.5f));
                _fpAids.Add((row, label, less, more));
            }
            _fpWarn = Text(page, UiFace.Bold, 15f, UiKit.Danger, TextAnchor.UpperLeft, PlacedX, 676f, ListWidth, 60f, 0f, 0f);
            _fpWarn.Wrap();
            _fpWarn.ShrinksToFit = true;
            _fpUpgradeButton = UiKit.Button(page, "Améliorer", "bouton", "", UiFace.Bold, 16f, new Color(0.1f, 0.05f, 0.02f), UpgradeSelected);
            UiKit.Place(_fpUpgradeButton.Rect, new Vector2(PlacedX + ListWidth, 760f), new Vector2(260f, 42f), new Vector2(1f, 0.5f));

            // Pierres serties, pierres du sac, rune gravée, runes du sac.
            _fpSocketsTitle = Text(page, UiFace.Bold, 15f, UiKit.Muted, TextAnchor.MiddleLeft, ChestX, 168f, ChestWidth, 20f, 0f, 0.5f, 14f, true);
            for (int i = 0; i < SocketRows; i++)
            {
                int index = i;
                // V3.23.10 (essai en jeu du 15 décembre 2026 : « Retirer · 1 argent 80 cuivre » passait sous « Briser » et sortait du cadre) :
                // le nom, « Briser », puis « Retirer » et son prix abrégé sur deux lignes, côte à côte dans la ligne (ForgeLayout, testée).
                var row = ForgeRow(page, "Emplacement", ChestX, 190f + i * 50f, ChestWidth, (float)ForgeLayout.RemoveWidth, () => UnsocketSelected(index, true));
                UiKit.Place(row.Item3.Rect, new Vector2((float)(ForgeLayout.SocketRowWidth - ForgeLayout.Margin), 23f),
                    new Vector2((float)ForgeLayout.RemoveWidth, (float)ForgeLayout.ButtonHeight), new Vector2(1f, 0.5f));
                row.Item3.Text.Size = (float)ForgeLayout.RemoveFont;
                row.Item3.Text.ShrinksToFit = true;
                UiButton broken = UiKit.Button(row.Item1, "Briser", "bouton_sobre", "", UiFace.Bold, (float)ForgeLayout.BreakFont, UiKit.Ink,
                    () => UnsocketSelected(index, false));
                UiKit.Place(broken.Rect, new Vector2((float)ForgeLayout.BreakLeft(ForgeLayout.SocketRowWidth), 23f),
                    new Vector2((float)ForgeLayout.BreakWidth, (float)ForgeLayout.ButtonHeight), new Vector2(0f, 0.5f));
                broken.Text.ShrinksToFit = true;
                row.Item2.Rect.sizeDelta = new Vector2((float)ForgeLayout.NameWidth(ForgeLayout.SocketRowWidth), row.Item2.Rect.sizeDelta.y);
                _fpSockets.Add((row.Item1, row.Item2, row.Item3, broken));
            }
            _fpGemsTitle = Text(page, UiFace.Bold, 15f, UiKit.Muted, TextAnchor.MiddleLeft, ChestX, 352f, ChestWidth - 150f, 20f, 0f, 0.5f, 14f, true);
            _fpGemsTitle.ShrinksToFit = true;
            (_fpGemPrevious, _fpGemPage, _fpGemNext) = ForgePager(page, 352f, step => _fpGemOffset = ForgePages.Turn(_fpGemOffset, _fpGemLines.Count, GemRows, step));
            for (int i = 0; i < GemRows; i++)
            {
                int index = i;
                _fpGems.Add(ForgeRow(page, "Pierre du sac", ChestX, 372f + i * 50f, ChestWidth, 130f, () => SocketSelected(index)));
            }
            _fpRuneTitle = Text(page, UiFace.Bold, 15f, UiKit.Muted, TextAnchor.MiddleLeft, ChestX, 584f, ChestWidth, 20f, 0f, 0.5f, 14f, true);
            _fpRune = Text(page, UiFace.Body, 14f, UiKit.Ink, TextAnchor.UpperLeft, ChestX, 598f, ChestWidth - 130f, 44f, 0f, 0f);
            _fpRune.Wrap();
            _fpRune.ShrinksToFit = true;
            _fpErase = UiKit.Button(page, "Effacer", "bouton_sobre", "", UiFace.Bold, 13f, UiKit.Ink, EraseSelected);
            UiKit.Place(_fpErase.Rect, new Vector2(ChestX + ChestWidth, 616f), new Vector2(120f, 34f), new Vector2(1f, 0.5f));
            _fpRunesTitle = Text(page, UiFace.Bold, 15f, UiKit.Muted, TextAnchor.MiddleLeft, ChestX, 656f, ChestWidth - 150f, 20f, 0f, 0.5f, 14f, true);
            _fpRunesTitle.ShrinksToFit = true;
            (_fpRunePrevious, _fpRunePage, _fpRuneNext) = ForgePager(page, 656f, step => _fpRuneOffset = ForgePages.Turn(_fpRuneOffset, _fpRuneLines.Count, RuneRows, step));
            for (int i = 0; i < RuneRows; i++)
            {
                int index = i;
                _fpRunes.Add(ForgeRow(page, "Rune du sac", ChestX, 676f + i * 50f, ChestWidth, 130f, () => EngraveSelected(index)));
            }
            _fpActive = Text(page, UiFace.Body, 13f, UiKit.Teal, TextAnchor.UpperLeft, 60f, 800f, 1380f, 40f, 0f, 0f);
            _fpActive.Wrap();
            _fpActive.ShrinksToFit = true;
        }

        /// <summary>Flèches et « 1 / n » d'une liste de la colonne de droite, sur la ligne de son titre (à droite).</summary>
        private (UiButton, UiText, UiButton) ForgePager(RectTransform page, float y, System.Action<int> turn)
        {
            UiButton previous = UiKit.Button(page, "Précédentes", "bouton_sobre", "‹", UiFace.Bold, 18f, UiKit.Ink, () => { turn(-1); _fpArmed = null; });
            UiKit.Place(previous.Rect, new Vector2(ChestX + ChestWidth - 104f, y), new Vector2(40f, 28f), new Vector2(1f, 0.5f));
            UiText label = Text(page, UiFace.Bold, 14f, UiKit.Muted, TextAnchor.MiddleCenter, ChestX + ChestWidth - 82f, y, 56f, 24f, 0.5f, 0.5f);
            UiButton next = UiKit.Button(page, "Suivantes", "bouton_sobre", "›", UiFace.Bold, 18f, UiKit.Ink, () => { turn(1); _fpArmed = null; });
            UiKit.Place(next.Rect, new Vector2(ChestX + ChestWidth, y), new Vector2(40f, 28f), new Vector2(1f, 0.5f));
            return (previous, label, next);
        }

        /// <summary>Flèches et numéro de page d'une liste : montrés seulement quand elle dépasse une page.</summary>
        private static void ShowForgePager(UiButton previous, UiText label, UiButton next, int offset, int count, int rows)
        {
            bool more = count > rows;
            UiKit.Show(previous.Rect, more);
            UiKit.Show(next.Rect, more);
            UiKit.Show(label.Rect, more);
            label.Value = ForgePages.Label(offset, count, rows);
        }

        private void SelectForgePiece(int row)
        {
            int i = _fpOffset + row;
            if (i >= _fpLines.Count) return;
            _fpSelected = _fpLines[i];
            _fpLost = false;
            _fpAidCounts.Clear();
            _fpArmed = null;
            _fpGemOffset = _fpRuneOffset = 0;
        }

        private void ChangeAid(int row, int step)
        {
            if (row >= _fpAidLines.Count) return;
            var aid = _fpAidLines[row];
            int now = _fpAidCounts.TryGetValue(aid.Item, out int n) ? n : 0;
            int next = Mathf.Clamp(now + step, 0, Mathf.Min(aid.Max, aid.Have));
            if (next == 0) _fpAidCounts.Remove(aid.Item);
            else _fpAidCounts[aid.Item] = next;
            _fpArmed = null;
        }

        /// <summary>
        /// Une action dangereuse demande un second clic : le premier l'arme (et l'écran dit ce qui sera perdu), le second la fait, seulement si
        /// l'état présenté n'a pas changé (même instance, même niveau, même pierre ou rune visée, même palier et mêmes aides : ForgeConfirmation).
        /// </summary>
        private bool Confirmed(ForgeConfirmation asked) => ForgeConfirmation.Confirm(ref _fpArmed, asked);

        /// <summary>Vrai si l'écran montre cette action comme armée (second clic attendu).</summary>
        private bool Armed(ForgeConfirmation candidate) => candidate.Same(_fpArmed);

        private bool ArmedAction(ForgeRiskAction action) => _fpArmed != null && _fpArmed.Action == action;

        private void UpgradeSelected()
        {
            if (_session == null || _fpSelected == null) return;
            UpgradePlan plan = _session.ForgePlan(_fpSelected, _fpAidCounts);
            if (plan == null) return;
            if (plan.Risky && !Confirmed(ForgeConfirmation.Upgrade(_fpSelected.Stack, plan, _fpAidCounts))) return;
            ForgeRefusal done = _session.UpgradePiece(_fpSelected, _fpAidCounts, plan.Risky);
            _fpAidCounts.Clear();
            Reselect(done);
        }

        private void UnsocketSelected(int index, bool keep)
        {
            if (_session == null || _fpSelected == null) return;
            if (!keep && !Confirmed(ForgeConfirmation.Break(_fpSelected.Stack, index))) return;
            Reselect(_session.UnsocketGem(_fpSelected, index, keep));
        }

        private void SocketSelected(int row)
        {
            int i = ForgePages.Index(_fpGemOffset, _fpGemLines.Count, GemRows, row);
            if (_session == null || _fpSelected == null || i < 0) return;
            Reselect(_session.SocketGem(_fpSelected, _fpGemLines[i].Item));
        }

        private void EngraveSelected(int row)
        {
            int i = ForgePages.Index(_fpRuneOffset, _fpRuneLines.Count, RuneRows, row);
            if (_session == null || _fpSelected == null || i < 0) return;
            bool replace = _fpSelected.Stack.Rune != null;
            if (replace && !Confirmed(ForgeConfirmation.Replace(_fpSelected.Stack, _fpRuneLines[i].Item))) return;
            Reselect(_session.EngraveRune(_fpSelected, _fpRuneLines[i].Item, replace));
        }

        private void EraseSelected()
        {
            if (_session == null || _fpSelected == null || _fpSelected.Stack.Rune == null) return;
            if (!Confirmed(ForgeConfirmation.Erase(_fpSelected.Stack))) return;
            Reselect(_session.EraseRune(_fpSelected));
        }

        /// <summary>
        /// Après une opération, la pièce choisie est l'instance réellement travaillée (revue Codex de la PR #367), retrouvée par son identité
        /// (AdventureSession.Reselect) : jamais un autre exemplaire du même objet, même quand une pile de matériaux épuisée a décalé le sac.
        /// </summary>
        private void Reselect(ForgeRefusal done)
        {
            _fpArmed = null;   // après toute opération (faite ou refusée), plus aucune confirmation en attente
            if (_session == null || _fpSelected == null) return;
            _fpSelected = _session.Reselect(_fpSelected, done == ForgeRefusal.None);
            _fpLost = _fpSelected == null;
        }

        /// <summary>Une image de l'écran de la forge poussée.</summary>
        private void RefreshUpgrades(AdventureSession a)
        {
            if (!a.CanOpenForge)
            {
                _request = Request.Close;
                return;
            }
            if (_tipAnchor != null) ClearTip();
            bool anvil = a.AtForgeAnvil, engraver = a.AtEngraver;
            _title.Value = a.Text("text.ui.forge.panel_title");
            _subtitle.Value = a.Text(anvil ? "text.ui.forge.panel_hint_anvil" : "text.ui.forge.panel_hint_engraver");
            _fpLines = a.ForgePieces;
            if (_fpOffset >= _fpLines.Count) _fpOffset = 0;
            if (_fpSelected != null)
            {
                _fpSelected = a.Reselect(_fpSelected, false, _fpLines);
                _fpLost = _fpSelected == null;
            }
            if (_fpSelected == null && !_fpLost && _fpLines.Count > 0) _fpSelected = _fpLines[0];
            _fpArmed = ForgeConfirmation.Keep(_fpArmed, _fpSelected != null ? _fpSelected.Stack : null);   // autre pièce ou pièce changée : rien d'armé
            _fpPiecesTitle.Value = a.Text("text.ui.forge.pieces");
            for (int i = 0; i < ForgeRows; i++)
            {
                int k = _fpOffset + i;
                var row = _fpPieces[i];
                UiKit.Show(row.Row, k < _fpLines.Count);
                if (k >= _fpLines.Count) continue;
                ForgePieceLine line = _fpLines[k];
                row.Name.Value = line.Slot != null ? string.Format(a.Text("text.ui.forge.worn"), line.Name) : line.Name;
                row.Name.Color = _fpSelected != null && line.Same(_fpSelected) ? UiKit.Dawn : UiKit.Ink;
                row.Act.Text.Value = a.Text("text.ui.forge.choose");
            }
            UiKit.Show(_fpMore.Rect, _fpLines.Count > ForgeRows);
            _fpMore.Text.Value = a.Text("text.ui.home.more");
            _fpActive.Value = a.ActiveRuneLines.Count == 0 ? a.Text("text.ui.forge.no_active_rune")
                : a.Text("text.ui.forge.active_runes") + " " + string.Join("  ·  ", a.ActiveRuneLines);

            ForgePieceLine piece = _fpSelected;
            bool has = piece != null;
            _fpName.Value = has ? piece.Name : a.Text("text.ui.forge.none");
            _fpInfo.Value = has ? string.Format(a.Text("text.ui.forge.info"), piece.Stack.Upgrade, a.World.Forge.MaxLevel, piece.Stack.Gems.Count, piece.Sockets,
                piece.TakesRune ? (piece.Stack.Rune != null ? a.ItemNameOf(piece.Stack.Rune) : a.Text("text.ui.forge.rune_free")) : a.Text("text.ui.forge.rune_none")) : "";

            // Amélioration (à la forge seulement).
            UpgradePlan plan = has && anvil ? a.ForgePlan(piece, _fpAidCounts) : null;
            _fpUpgradeTitle.Value = a.Text("text.ui.forge.upgrade_title");
            _fpAidLines = a.ForgeAids;
            if (!anvil) _fpUpgrade.Value = a.Text("text.ui.forge.anvil_only");
            else if (!has) _fpUpgrade.Value = "";
            else if (plan == null) _fpUpgrade.Value = string.Format(a.Text("text.ui.forge.max"), a.World.Forge.MaxLevel);
            else
            {
                var parts = new List<string>();
                parts.Add(string.Format(a.Text("text.ui.forge.plan"), plan.From, plan.To, plan.ChancePercent, plan.BaseChancePercent, a.PriceText(plan)));
                foreach (var m in plan.Materials)
                    parts.Add(string.Format(a.Text(m.Have >= m.Count ? "text.ui.forge.material_ok" : "text.ui.forge.material_missing"), a.ItemNameOf(m.Item), m.Have, m.Count));
                if (plan.Refund.Count > 0) parts.Add(a.Text("text.ui.forge.refund_note"));
                _fpUpgrade.Value = string.Join("\n", parts);
            }
            for (int i = 0; i < _fpAids.Count; i++)
            {
                var row = _fpAids[i];
                bool shown = anvil && plan != null && i < _fpAidLines.Count;
                UiKit.Show(row.Row, shown);
                if (!shown) continue;
                var aid = _fpAidLines[i];
                int n = _fpAidCounts.TryGetValue(aid.Item, out int c) ? c : 0;
                row.Name.Value = string.Format(a.Text("text.ui.forge.aid"), aid.Name, aid.ChancePercent, n, Mathf.Min(aid.Max, aid.Have));
                row.Less.Enable(n > 0);
                row.More.Enable(n < Mathf.Min(aid.Max, aid.Have));
            }
            _fpWarn.Value = plan != null && plan.Risky
                ? string.Format(a.Text(has && Armed(ForgeConfirmation.Upgrade(piece.Stack, plan, _fpAidCounts)) ? "text.ui.forge.risk_armed" : "text.ui.forge.risk"), plan.OnFailure) : "";
            UiKit.Show(_fpUpgradeButton.Rect, anvil && plan != null);
            _fpUpgradeButton.Text.Value = a.Text(has && plan != null && plan.Risky && Armed(ForgeConfirmation.Upgrade(piece.Stack, plan, _fpAidCounts))
                ? "text.ui.forge.confirm" : "text.ui.forge.upgrade");
            _fpUpgradeButton.Enable(plan != null && a.Money >= plan.Money);

            // Pierres serties et pierres du sac (à la forge).
            _fpSocketsTitle.Value = has ? string.Format(a.Text("text.ui.forge.sockets"), piece.Stack.Gems.Count, piece.Sockets) : "";
            for (int i = 0; i < _fpSockets.Count; i++)
            {
                var row = _fpSockets[i];
                bool shown = has && i < piece.Sockets;
                UiKit.Show(row.Row, shown);
                if (!shown) continue;
                bool full = i < piece.Stack.Gems.Count;
                row.Name.Value = full ? a.GemText(piece.Stack.Gems[i]) : a.Text("text.ui.forge.socket_free");
                UiKit.Show(row.Keep.Rect, full && anvil);
                UiKit.Show(row.Break.Rect, full && anvil);
                if (!full) continue;
                row.Keep.Text.Value = a.RemoveButtonText(piece.Stack.Gems[i]);   // V3.23.10 : « Retirer », puis le prix abrégé
                row.Break.Text.Value = a.Text(Armed(ForgeConfirmation.Break(piece.Stack, i)) ? "text.ui.forge.confirm_short" : "text.ui.forge.break");
            }
            _fpGemLines = has && anvil ? a.GemsFor(piece) : new (string, string, int)[0];
            _fpGemsTitle.Value = anvil ? string.Format(a.Text("text.ui.forge.gems_bag"), a.SocketPriceText) : a.Text("text.ui.forge.gems_anvil_only");
            bool room = has && piece.Stack.Gems.Count < piece.Sockets;
            _fpGemOffset = ForgePages.Clamp(_fpGemOffset, _fpGemLines.Count, GemRows);
            ShowForgePager(_fpGemPrevious, _fpGemPage, _fpGemNext, _fpGemOffset, _fpGemLines.Count, GemRows);
            for (int r = 0; r < _fpGems.Count; r++)
            {
                var row = _fpGems[r];
                int i = ForgePages.Index(_fpGemOffset, _fpGemLines.Count, GemRows, r);
                UiKit.Show(row.Row, i >= 0);
                if (i < 0) continue;
                row.Name.Value = _fpGemLines[i].Count > 1 ? _fpGemLines[i].Text + " ×" + _fpGemLines[i].Count : _fpGemLines[i].Text;
                row.Act.Text.Value = a.Text("text.ui.forge.socket");
                row.Act.Enable(room);
            }

            // Rune gravée et runes du sac (chez le graveur ou au cœur du Seuil).
            _fpRuneTitle.Value = a.Text("text.ui.forge.rune_title");
            _fpRune.Value = !has ? "" : !piece.TakesRune ? a.Text("text.ui.forge.rune_none")
                : piece.Stack.Rune != null ? a.RuneText(piece.Stack.Rune) : a.Text("text.ui.forge.rune_free");
            UiKit.Show(_fpErase.Rect, has && engraver && piece.Stack.Rune != null);
            _fpErase.Text.Value = a.Text(has && Armed(ForgeConfirmation.Erase(piece.Stack)) ? "text.ui.forge.confirm_short" : "text.ui.forge.erase");
            _fpRuneLines = has && engraver && piece.TakesRune ? a.RunesInBag : new (string, string, int)[0];
            _fpRunesTitle.Value = engraver ? string.Format(a.Text("text.ui.forge.runes_bag"), a.RunePriceText) : a.Text("text.ui.forge.engraver_only");
            _fpRuneOffset = ForgePages.Clamp(_fpRuneOffset, _fpRuneLines.Count, RuneRows);
            ShowForgePager(_fpRunePrevious, _fpRunePage, _fpRuneNext, _fpRuneOffset, _fpRuneLines.Count, RuneRows);
            for (int r = 0; r < _fpRunes.Count; r++)
            {
                var row = _fpRunes[r];
                int i = ForgePages.Index(_fpRuneOffset, _fpRuneLines.Count, RuneRows, r);
                UiKit.Show(row.Row, i >= 0);
                if (i < 0) continue;
                row.Name.Value = _fpRuneLines[i].Count > 1 ? _fpRuneLines[i].Text + " ×" + _fpRuneLines[i].Count : _fpRuneLines[i].Text;
                bool armed = piece.Stack.Rune != null && Armed(ForgeConfirmation.Replace(piece.Stack, _fpRuneLines[i].Item));
                row.Act.Text.Value = a.Text(armed ? "text.ui.forge.confirm_short" : piece.Stack.Rune != null ? "text.ui.forge.replace" : "text.ui.forge.engrave");
            }
            if (ArmedAction(ForgeRiskAction.Replace) && has) _fpWarn.Value = a.Text("text.ui.forge.replace_warning");
            if (ArmedAction(ForgeRiskAction.Break) && has) _fpWarn.Value = a.Text("text.ui.forge.break_warning");
            if (ArmedAction(ForgeRiskAction.Erase) && has) _fpWarn.Value = a.Text("text.ui.forge.erase_warning");
        }

        /// <summary>Le bouton « Forge poussée » de l'atelier : visible là où l'écran peut s'ouvrir.</summary>
        private void RefreshCraftForgeButton(AdventureSession a)
        {
            bool here = a.CanOpenForge;
            UiKit.Show(_craftForgeMore.Rect, here);
            _craftForgeMore.Text.Value = a.Text("text.ui.forge.open");
            // Le texte des métiers laisse la place aux boutons de la forge.
            _craftProfessions.Rect.sizeDelta = new Vector2(here || a.CanRepairAtForge ? 620f : 1180f, _craftProfessions.Rect.sizeDelta.y);
        }

        /// <summary>L'écran demandé par le bouton de l'atelier, pris une seule fois par le jeu.</summary>
        public bool TakeForgePanelRequest()
        {
            bool asked = _pendingForgePanel;
            _pendingForgePanel = false;
            if (asked) _fpLost = false;   // à l'ouverture, la pièce choisie est gardée si elle est là, sinon la première
            return asked;
        }
    }
}
