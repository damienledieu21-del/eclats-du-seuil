using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.22 : l'arène du camp (la Fosse) dans le grand panneau de l'aventure. Il s'ouvre en parlant à son maître (F) : à gauche, le nom de
    /// l'arène, le bilan (épreuves réussies, victoires), la manche en cours (Abandonner), le tableau de chasse des rares nommées ; à droite, les
    /// épreuves (Entrer, Réclamer une récompense due, grisé avec la raison) ; en bas, le bouton Parler (son dialogue). Tout passe par
    /// <see cref="AdventureSession"/> : un refus ne change rien et sa raison s'affiche dans les messages du jeu et, depuis la V3.23.24, dans
    /// le panneau lui-même (sous le nom de l'arène, 8 s).
    /// </summary>
    public sealed partial class AdventureBook
    {
        private const int ArenaRows = 6, RareRows = 8;

        private UiText _arenaName, _arenaSummary, _arenaRun, _arenaRaresTitle;
        private UiButton _arenaAbandon, _arenaTalk;
        private readonly List<ContractRow> _arenaRows = new List<ContractRow>();
        private readonly List<UiText> _arenaRares = new List<UiText>();
        private Pager _arenaPager, _rarePager;
        private IReadOnlyList<ArenaEntry> _arenaData = new ArenaEntry[0];

        private void BuildArena(RectTransform page)
        {
            _arenaName = Text(page, UiFace.Title, 40f, Color.white, TextAnchor.MiddleLeft, 60f, 196f, 620f, 52f, 0f, 0.5f, 3f);
            _arenaName.Gold();
            _arenaSummary = Text(page, UiFace.Bold, 17f, UiKit.Ink, TextAnchor.MiddleLeft, 60f, 244f, 640f, 24f, 0f, 0.5f);
            _arenaRun = Text(page, UiFace.Body, 17f, UiKit.Dawn, TextAnchor.UpperLeft, 60f, 276f, 620f, 48f, 0f, 0f);
            _arenaRun.Wrap();
            _arenaAbandon = UiKit.Button(page, "Abandonner", "bouton_sobre", "", UiFace.Bold, 15f, UiKit.Ink, AbandonArena);
            UiKit.Place(_arenaAbandon.Rect, new Vector2(60f, 330f), new Vector2(260f, 40f), new Vector2(0f, 0f));

            _arenaRaresTitle = Text(page, UiFace.Bold, 15f, UiKit.Muted, TextAnchor.MiddleLeft, 60f, 400f, 620f, 20f, 0f, 0.5f, 14f, true);
            _rarePager = new Pager(page, RareRows, 600f, 400f, 26f);
            for (int i = 0; i < RareRows; i++)
            {
                UiText line = Text(page, UiFace.Body, 15f, UiKit.Ink, TextAnchor.UpperLeft, 60f, 428f + i * 50f, 640f, 46f, 0f, 0f);
                line.Wrap();
                _arenaRares.Add(line);
            }

            Text(page, UiFace.Bold, 15f, UiKit.Muted, TextAnchor.MiddleLeft, 740f, 168f, 480f, 20f, 0f, 0.5f, 14f, true).Value = "Épreuves";
            _arenaPager = new Pager(page, ArenaRows, 1300f, 168f, 30f);
            for (int i = 0; i < ArenaRows; i++)
            {
                int index = i;
                ContractRow row = MakeContractRow(page, 740f, 192f + i * 100f, 700f, ArenaCardHeight, () => ArenaRow(index));
                FitArenaCard(row, 700f);
                _arenaRows.Add(row);
            }
            _arenaTalk = UiKit.Button(page, "Parler", "bouton_sobre", "", UiFace.Bold, 16f, UiKit.Ink, () => _session?.TalkToArenaMaster());
            UiKit.Place(_arenaTalk.Rect, new Vector2(1440f, 834f), new Vector2(200f, 44f), new Vector2(1f, 0.5f));
        }

        private const float ArenaCardHeight = 98f;

        /// <summary>
        /// V3.23.4 (essai joué du 14 décembre 2026 : « Première victoire : … Ensuite, une fois par jour : … » passait sous le bouton « Entrer dans la
        /// Fosse ») : sur une seule ligne sans retour, la récompense débordait de la carte. Les conditions et la récompense s'arrêtent maintenant
        /// avant la colonne de la note et du bouton (<see cref="BookLayout.CardTextWidth"/>), reviennent à la ligne (deux lignes chacune, corps 13)
        /// et rétrécissent au besoin plutôt que de déborder ; 4 de marge en bas de la carte.
        /// </summary>
        private static void FitArenaCard(ContractRow row, float cardWidth)
        {
            float width = (float)BookLayout.CardTextWidth(cardWidth);
            UiKit.Place(row.Kind.Rect, new Vector2(14f, 11f), new Vector2(300f, 14f), new Vector2(0f, 0.5f));
            UiKit.Place(row.Name.Rect, new Vector2(14f, 29f), new Vector2(width, 22f), new Vector2(0f, 0.5f));
            UiKit.Place(row.Objective.Rect, new Vector2(14f, 53f), new Vector2(width, 26f), new Vector2(0f, 0.5f));
            UiKit.Place(row.Reward.Rect, new Vector2(14f, 80f), new Vector2(width, 28f), new Vector2(0f, 0.5f));
            row.Objective.ShrinksToFit = true;
            row.Objective.Size = 13f;
            row.Reward.ShrinksToFit = true;
            row.Reward.Size = 13f;
            // V3.23.14 (essai du 17 décembre 2026 : la 2e ligne de « Réussissez d'abord l'épreuve précédente. » était coupée) : la note prend
            // toute la place sous le bouton (BookLayout.CardNoteTop, CardNoteHeight), corps 13, et rétrécit au besoin.
            float noteHeight = (float)BookLayout.CardNoteHeight(ArenaCardHeight);
            UiKit.Place(row.Note.Rect, new Vector2(cardWidth - 14f, (float)BookLayout.CardNoteTop + noteHeight / 2f),
                new Vector2((float)BookLayout.CardNoteWidth, noteHeight), new Vector2(1f, 0.5f));
            row.Note.Size = (float)BookLayout.CardNoteFont;
            row.Note.ShrinksToFit = true;
        }

        /// <summary>Le bouton d'une épreuve : réclamer une récompense due, sinon entrer dans la Fosse.</summary>
        private void ArenaRow(int row)
        {
            int index = _arenaPager.First + row;
            if (_session == null || index >= _arenaData.Count) return;
            ArenaEntry e = _arenaData[index];
            bool done = e.Owed ? _session.ClaimArena(e.Id) : _session.StartArena(e.Id);
            // V3.23.24 (essai du 19 décembre 2026, 14 h 30 : trois clics sur « Entrer dans la Fosse », rien) : le clic arrivé ici est écrit
            // dans Player.log avec son résultat, et un refus s'écrit dans le panneau (les annonces du HUD passent sous le livre ouvert).
            Debug.Log("Fosse : « " + _session.Text(e.Owed ? "text.ui.v322.arena.claim" : "text.ui.v322.arena.start") + " » sur « " + e.Name + " » → "
                + (done ? (e.Owed ? "récompense réclamée" : "épreuve commencée") : "refusé : " + (_session.ArenaNote ?? "sans motif")));
            _arenaNote = done ? null : _session.ArenaNote ?? "";
            _arenaNoteAt = Time.unscaledTime;
        }

        /// <summary>V3.23.24 : combien de secondes le motif du dernier refus de la Fosse reste écrit dans le panneau.</summary>
        private const float ArenaNoteSeconds = 8f;

        private string _arenaNote;
        private float _arenaNoteAt = -99f;

        /// <summary>V3.23.24 (relecture indépendante de la PR #396) : le motif d'un refus ne survit pas au panneau fermé.</summary>
        private void ForgetArenaNote() => _arenaNote = null;

        /// <summary>V3.23.24 : « Abandonner » ; un refus s'écrit dans le panneau, comme pour les épreuves.</summary>
        private void AbandonArena()
        {
            if (_session == null || _session.AbandonArena()) return;
            _arenaNote = _session.ArenaNote ?? "";
            _arenaNoteAt = Time.unscaledTime;
        }

        /// <summary>Une image du panneau de l'arène ouvert.</summary>
        private void RefreshArena(AdventureSession a)
        {
            if (!a.ArenaOpen) return;
            _title.Value = a.Text("text.ui.v322.arena.title");
            _subtitle.Value = a.Text("text.npc.maitresse_arene.name");
            _arenaName.Value = a.ArenaTitle;
            _arenaSummary.Value = a.ArenaSummary;
            string run = a.ArenaHud;
            // V3.23.24 : le motif du dernier refus (entrer, réclamer, abandonner) se lit ici 8 s, à la place de la manche en cours.
            bool noted = _arenaNote != null && Time.unscaledTime - _arenaNoteAt < ArenaNoteSeconds;
            _arenaRun.Value = noted ? _arenaNote : run ?? "";
            _arenaRun.Color = noted ? UiKit.Rose : UiKit.Dawn;
            UiKit.Show(_arenaAbandon.Rect, run != null);
            _arenaAbandon.Text.Value = a.Text("text.ui.v322.arena.abandon");

            IReadOnlyList<RareEntry> rares = a.RareEntries();
            _arenaRaresTitle.Value = a.Text("text.ui.v322.rares.title");
            _rarePager.Refresh(rares.Count);
            for (int i = 0; i < _arenaRares.Count; i++)
            {
                int index = _rarePager.First + i;
                bool used = index < rares.Count;
                UiKit.Show(_arenaRares[i].Rect, used);
                if (!used) continue;
                RareEntry r = rares[index];
                _arenaRares[i].Value = r.Name + " — " + r.Epithet + " · " + a.Text(r.Slain ? "text.ui.v322.rares.slain" : "text.ui.v322.rares.wanted") + "\n" + r.Text;
                _arenaRares[i].Color = r.Slain ? UiKit.Muted : UiKit.Ink;
            }

            _arenaData = a.ArenaEntries();
            _arenaPager.Refresh(_arenaData.Count);
            for (int i = 0; i < _arenaRows.Count; i++)
            {
                ContractRow row = _arenaRows[i];
                int index = _arenaPager.First + i;
                bool used = index < _arenaData.Count;
                UiKit.Show(row.Row, used);
                if (!used) continue;
                ArenaEntry e = _arenaData[index];
                string state = a.Text(e.State == ArenaEntryState.Cleared ? "text.ui.v322.arena.cleared"
                    : e.State == ArenaEntryState.Open ? "text.ui.v322.arena.open" : "text.ui.v322.arena.closed");
                row.Kind.Value = e.Kind + " · " + state + (e.Owed ? " · " + a.Text("text.ui.v322.arena.owed") : "");
                row.Name.Value = e.Name;
                row.Objective.Value = e.Terms;
                row.Reward.Value = e.Reward;
                ShowBar(row, false);
                row.Button.Text.Value = a.Text(e.Owed ? "text.ui.v322.arena.claim" : "text.ui.v322.arena.start");
                row.Button.Enable(e.Owed || e.CanStart);
                row.Note.Value = e.Note;   // V3.23.3 : le motif d'un refus se lit même sur une épreuve déjà réussie
            }
            _arenaTalk.Text.Value = a.Text("text.ui.v322.arena.talk");
        }
    }
}
