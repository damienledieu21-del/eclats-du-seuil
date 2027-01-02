using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.30.1 (les villageois se souviennent, décisions de Damien du 1er janvier 2027) : les bribes de conversation surprises en passant
    /// (<see cref="RumorWhispers"/> : une à la fois près du héros, un temps mort entre deux, on se tait quand il approche), entre deux habitants
    /// dehors ou deux PNJ dans la salle de l'auberge ; les têtes qui se tournent et le salut de ceux qui ont entendu parler de lui. Les règles et les
    /// mots sont dans le cœur (<see cref="AdventureSession"/>, partie « Rumors ») ; rien n'est cherché entre deux bribes.
    /// </summary>
    public sealed partial class SpaceView
    {
        /// <summary>Écart (m) de deux PNJ qui bavardent dans une salle.</summary>
        private const float RoomTalkRange = 6f;

        /// <summary>Hauteur (m) d'une bulle au-dessus du sol d'une salle.</summary>
        private const float RoomBubbleHeight = 2.45f;

        /// <summary>Gardés d'une vue à l'autre : en repassant une porte, la conversation suivante n'est pas la première.</summary>
        private static AdventureSession _rumors;
        private static RumorWhispers _whispers;

        private RumorStage _rumorStage;
        private bool _rumorsHere;   // cette vue est celle de l'aventure (pas l'arène d'entraînement)
        private float _rumorLookAt;
        private bool _rumorSilent = true, _rumorCovered;
        private string _roomSpeaker, _roomBubble;
        private float _roomBubbleUntil;

        /// <summary>
        /// L'aventure dont on parle (EdsGame, à chaque image ; rien n'est refait tant que c'est la même). <paramref name="covered"/> : une fenêtre
        /// de l'affichage couvre le jeu (livre, carte, talents, photo, pause, chargement) : personne ne parle derrière.
        /// </summary>
        public void Rumors(AdventureSession adventure, bool covered)
        {
            if (covered) _rumorSilent = true;
            _rumorCovered = covered;
            _rumorsHere = adventure != null;
            if (ReferenceEquals(_rumors, adventure)) return;
            _rumors = adventure;
            _whispers = adventure == null || adventure.RumorsBook == null ? null : new RumorWhispers(adventure.RumorTalk, adventure.RumorHush, adventure.HearLead);
        }

        /// <summary>Ceux qui bavardent autour du héros : les habitants montrés dehors, sinon les PNJ de la salle.</summary>
        private sealed class RumorStage : IWhisperStage
        {
            private readonly SpaceView _view;
            private readonly List<(string A, string B, double X, double Z)> _pairs = new List<(string, string, double, double)>();

            public RumorStage(SpaceView view) => _view = view;

            public int Pairs
            {
                get
                {
                    _pairs.Clear();
                    for (int i = 0; i < _view._lifeShown.Count; i++)
                        for (int j = i + 1; j < _view._lifeShown.Count; j++)
                            if (VillageLife.Chatting(_view._lifePoses[i], _view._lifePoses[j]))
                                Add(_view._lifeShown[i].Data.Id, _view._lifeShown[j].Data.Id, _view._lifeShown[i].Body.position.x, _view._lifeShown[i].Body.position.z,
                                    _view._lifeShown[j].Body.position.x, _view._lifeShown[j].Body.position.z);
                    IReadOnlyList<(string Id, double X, double Z)> room = _rumors.RumorPeople();
                    for (int i = 0; i < room.Count; i++)
                        for (int j = i + 1; j < room.Count; j++)
                            if (Near(room[i].X - room[j].X, room[i].Z - room[j].Z, RoomTalkRange)) Add(room[i].Id, room[j].Id, room[i].X, room[i].Z, room[j].X, room[j].Z);
                    return _pairs.Count;
                }
            }

            private void Add(string a, string b, double ax, double az, double bx, double bz) => _pairs.Add((a, b, (ax + bx) / 2, (az + bz) / 2));

            private static bool Near(double dx, double dz, double range) => dx * dx + dz * dz <= range * range;

            public void Pair(int index, out string first, out string second, out double x, out double z) => (first, second, x, z) = _pairs[index];

            public bool Together(string first, string second, out double x, out double z)
            {
                x = z = 0;
                if (!_view.SpeakerAt(first, out double ax, out double az) || !_view.SpeakerAt(second, out double bx, out double bz)) return false;
                x = (ax + bx) / 2;
                z = (az + bz) / 2;
                return Near(ax - bx, az - bz, RoomTalkRange + 1f);
            }
        }

        /// <summary>Où est montré celui qui parle (un habitant, ou un PNJ de la salle) ; faux s'il n'est plus là.</summary>
        private bool SpeakerAt(string id, out double x, out double z)
        {
            x = z = 0;
            if (_residentBodies.TryGetValue(id, out ResidentBody b))
            {
                if (b.Body == null || !b.Body.gameObject.activeSelf) return false;
                x = b.Body.position.x;
                z = b.Body.position.z;
                return true;
            }
            IReadOnlyList<(string Id, double X, double Z)> room = _rumors.RumorPeople();
            for (int i = 0; i < room.Count; i++)
                if (room[i].Id == id)
                {
                    x = room[i].X;
                    z = room[i].Z;
                    return true;
                }
            return false;
        }

        /// <summary>Chaque image, après les habitants : la bribe en cours avance, ou une autre commence.</summary>
        private void RumorsStep(Vector3 player)
        {
            if (!_rumorsHere || _rumors == null || _whispers == null) return;
            if (Time.time >= _rumorLookAt)
            {
                // Quatre fois par seconde : le silence (un combat se juge sur toute la zone), et qui a entendu parler de lui.
                _rumorLookAt = Time.time + 0.25f;
                _rumorSilent = _rumorCovered || _rumors.RumorsSilent;
                for (int i = 0; i < _lifeShown.Count; i++)
                    _lifeShown[i].Known = !_rumorSilent && _rumors.RumorKnownAt(_lifeShown[i].Body.position.x, _lifeShown[i].Body.position.z);
            }
            if (_rumorStage == null) _rumorStage = new RumorStage(this);
            if (!(_whispers.Step(Time.time, _rumorSilent, player.x, player.z, _rumorStage) is WhisperLine line)) return;
            if (_residentBodies.TryGetValue(line.Speaker, out ResidentBody b))
            {
                b.Bubble = RumorTeller.Bubble(line.Text);
                b.BubbleUntil = Time.time + (float)line.Seconds;
                if (b.Look != null && b.Playing != VillagerActivity.Talk)
                {
                    b.Playing = VillagerActivity.Talk;
                    b.Look.Loop(VillagerActivity.Talk, StyleRules.Variant(b.Data.Id, 97));
                }
                return;
            }
            _roomSpeaker = line.Speaker;
            _roomBubble = RumorTeller.Bubble(line.Text);
            _roomBubbleUntil = Time.time + (float)line.Seconds;
        }

        /// <summary>Il se tourne vers le héros : comme d'habitude, et de plus loin là où l'on parle de lui ; pas au milieu d'une bribe, tant qu'elle dure.</summary>
        private static bool TurnsToHero(ResidentBody b, LifePose still, float away) => (!Whispering(b) || _whispers.Hushed)
            && VillageLife.LooksAtPlayer(still, away, b.Known ? VillageLife.KnownRange : VillageLife.AttentionRange);

        private static bool Whispering(ResidentBody b) => _whispers != null && _whispers.Speaks(b.Data.Id);

        /// <summary>Le salut : ce qu'on a entendu dire du héros, sinon celui de tous les jours.</summary>
        private void Greet(ResidentBody b, float x, float z)
        {
            int turn = b.Greetings++;
            string known = _rumors != null && !_rumorSilent ? _rumors.RumorGreeting(b.Data.Id, x, z, turn) : null;
            if (known == null)
            {
                Say(b, VillageLife.Greeting(b.Data, (int)_lifeMinute, _lifeContext, turn));
                return;
            }
            b.Bubble = RumorTeller.Bubble(known);
            b.BubbleUntil = Time.time + BubbleSeconds + 0.6f;
        }

        /// <summary>La bulle d'un PNJ dans une salle.</summary>
        private void RoomBubble(Camera camera, Vector3 player, HudView hud)
        {
            if (_roomBubble == null || Time.time >= _roomBubbleUntil || _rumors == null || !SpeakerAt(_roomSpeaker, out double x, out double z)) return;
            float dx = (float)x - player.x, dz = (float)z - player.z;
            hud.Label(camera.WorldToScreenPoint(new Vector3((float)x, StyleWorld.StandHeight((float)x, (float)z) + RoomBubbleHeight, (float)z)), _roomBubble,
                new Color(1f, 0.95f, 0.82f), NameRole.Speech, distance: Mathf.Sqrt(dx * dx + dz * dz));
        }
    }
}
