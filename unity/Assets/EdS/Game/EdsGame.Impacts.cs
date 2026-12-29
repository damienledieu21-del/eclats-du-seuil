using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.27.0 (« les coups qui font mal », chantier 3 validé par Damien le 29 décembre 2026) : chaque coup relevé par le combat
    /// (<see cref="ICombatClient.DrainImpacts"/>) se voit et s'entend : pause des deux corps, recul, éclair et éclats de la matière, caméra poussée
    /// dans le sens du coup, bord de l'écran, trois couches de son. Les règles sont dans <see cref="ImpactRules"/> ; ici, on les applique. En
    /// réseau, tout reste sur ce poste. Rien ne revient vers le moteur.
    /// </summary>
    public sealed partial class EdsGame
    {
        /// <summary>Un coup à montrer à l'instant <see cref="At"/> : ceux du héros attendent que son arme touche (<see cref="ImpactRules.ContactDelay"/>).</summary>
        private struct DueImpact
        {
            public Impact Hit;
            public ImpactForce Force;
            public ImpactMatter? Matter;
            public float At;
        }

        private const int MaxDue = 32;

        /// <summary>Un coup plus vieux (jeu resté sur un écran) ne se montre plus.</summary>
        private const float StaleAfter = 0.5f;

        private readonly List<Impact> _impacts = new List<Impact>(64);
        private readonly List<DueImpact> _due = new List<DueImpact>(MaxDue);
        private readonly FlashGate _flashes = new FlashGate();
        private readonly HurtEdges _edges = new HurtEdges();
        private ImpactAudio _impactAudio;
        private WeaponTrail _trail;
        private bool _trailTried, _edgeGuarded;
        private float _struckAt = float.NegativeInfinity;
        private int _heard, _particlesLeft;

        private ImpactAudio Impacts
        {
            get
            {
                if (_impactAudio == null && _camera != null)
                {
                    EnsureListener();
                    _impactAudio = new ImpactAudio(_camera.Camera.transform);
                }
                return _impactAudio;
            }
        }

        /// <summary>Une frappe du héros part : son geste, le souffle de son arme, sa traînée.</summary>
        private void SwingWeapon(string skillId, bool ultimate)
        {
            _struckAt = Time.time;
            double power = ImpactRules.Trail(skillId, ultimate);
            Impacts?.Swing(power);
            if (!_trailTried)
            {
                _trailTried = true;
                _trail = WeaponTrail.Create(_arena);
            }
            if (_trail != null) _trail.Begin(power * ImpactRules.Scale(ImpactSetting.Strength), Effects.Hot);
        }

        /// <summary>Un adversaire porte un coup de mêlée : le souffle de son arme, juste avant l'impact.</summary>
        private void HearSwing(string actor, string attackId)
        {
            if (StyleRules.AttackAnimation(attackId).Motion != StyleMotion.Attack || _arena.Player == null || !(_arena.Feet(actor) is Vector3 at)) return;
            Vector3 from = at - _arena.Player.position;
            float metres = new Vector2(from.x, from.z).magnitude;
            if (metres < ImpactRules.Far) Impacts?.SwingLater(ImpactRules.Loudness(metres), ImpactRules.Pan(from.x, from.z, _camera.Yaw), 0.3f);
        }

        /// <summary>Les coups des ticks de cette image sont lus, puis ceux dont c'est l'heure sont montrés ; à appeler avant les autres retours.</summary>
        private void TakeImpacts()
        {
            _combat.DrainImpacts(_impacts);
            foreach (Impact hit in _impacts) Queue(hit, null);
            if (HitTrial.Pending.Count > 0) TakeTrial();
            _heard = 0;
            _particlesLeft = Mathf.CeilToInt(ImpactRules.MaxFrameParticles * (Application.isMobilePlatform ? 0.5f : DeviceQuality.Scene.Particles));
            // Les coups du héros d'abord : ce qui est borné par image (éclair, voix, particules) leur revient.
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < _due.Count; i++)
                {
                    DueImpact due = _due[i];
                    if (due.At > Time.time || (Concerns(due.Hit) != (pass == 0))) continue;
                    _due.RemoveAt(i--);
                    if (Time.time - due.At <= StaleAfter) ShowImpact(due);
                }
        }

        /// <summary>À chaque image, après le placement des corps : ceux qui touchent le sol, et les bords de l'écran qui s'éteignent.</summary>
        private void SettleImpacts()
        {
            List<(Vector3 Feet, float Height)> landed = _arena.Reactions.Landed;
            for (int i = 0; i < landed.Count; i++)
            {
                Vector3 from = _arena.Player != null ? landed[i].Feet - _arena.Player.position : Vector3.zero;
                float metres = new Vector2(from.x, from.z).magnitude;
                if (metres > ImpactRules.Far) continue;
                _effects?.Landing(landed[i].Feet, landed[i].Height);
                Impacts?.Land(ImpactRules.Loudness(metres), ImpactRules.Pan(from.x, from.z, _camera.Yaw));
            }
            landed.Clear();
            _edges.Advance(Time.deltaTime);
            _hud?.Hurt(_edges, _edgeGuarded);
        }

        /// <summary>Autre partie ou autre combat : rien de l'ancien ne se montre dans le nouveau.</summary>
        private void ClearImpacts()
        {
            _impacts.Clear();
            _due.Clear();
            _edges.Clear();
        }

        private bool Concerns(in Impact hit) => hit.Source == _combat.PlayerId || hit.Target == _combat.PlayerId;

        private void Queue(in Impact hit, ImpactMatter? matter)
        {
            if (_due.Count >= MaxDue) _due.RemoveAt(0);
            // La chute part avec la mort, sans attendre le contact : son côté est choisi avant sa première image.
            if (hit.Lethal) _arena.Slay(hit.Target, new Vector3((float)hit.DirectionX, 0f, (float)hit.DirectionZ));
            bool mine = hit.Source == _combat.PlayerId;
            _due.Add(new DueImpact
            {
                Hit = hit,
                Force = ImpactRules.ForceOf(hit, hit.Target == _combat.PlayerId),
                Matter = matter,
                At = Time.time + (mine ? (float)ImpactRules.ContactDelay(HitTrial.Table, Time.time - _struckAt) : 0f),
            });
        }

        /// <summary>Attente et force du dernier coup reçu par <paramref name="id"/> à cette image, pour son nombre ; faux sans coup (dégât qui dure).</summary>
        private bool StruckNow(string id, out float delay, out ImpactForce force)
        {
            delay = 0f;
            force = ImpactForce.Light;
            bool struck = false;
            foreach (Impact hit in _impacts)
            {
                if (hit.Target != id) continue;
                struck = true;
                ImpactForce f = ImpactRules.ForceOf(hit, id == _combat.PlayerId);
                if (f > force) force = f;
                if (hit.Source == _combat.PlayerId) delay = (float)ImpactRules.ContactDelay(HitTrial.Table, Time.time - _struckAt);
            }
            return struck;
        }

        /// <summary>Un coup de cette image a-t-il tué <paramref name="id"/> ? (Un saignement peut finir ce qu'un coup du même tick a commencé.)</summary>
        private bool FelledNow(string id)
        {
            foreach (Impact hit in _impacts)
                if (hit.Lethal && hit.Target == id) return true;
            return false;
        }

        private void ShowImpact(in DueImpact due)
        {
            Impact hit = due.Hit;
            ImpactForce force = due.Force;
            bool onHero = hit.Target == _combat.PlayerId, byHero = hit.Source == _combat.PlayerId, mine = onHero || byHero;
            if (!(_arena.Feet(hit.Target) is Vector3 feet)) return;
            Vector3 away = mine || _arena.Player == null ? Vector3.zero : feet - _arena.Player.position;
            float metres = new Vector2(away.x, away.z).magnitude;
            if (metres > ImpactRules.Far) return;
            ImpactTable table = HitTrial.Table;
            ImpactStrength strength = ImpactSetting.Strength;
            Vector3 push = new Vector3((float)hit.DirectionX, 0f, (float)hit.DirectionZ);
            if (push.sqrMagnitude < 0.01f && _arena.Feet(hit.Source) is Vector3 from)
            {
                push = feet - from;   // combat sans positions : celles de l'écran
                push.y = 0f;
                push = push.normalized;
            }
            bool parried = hit.Guard == ImpactGuard.Parried;

            double pause = ImpactRules.PauseMs(table, force, hit.Guard, strength) / 1000.0;
            _arena.Hold(hit.Source, pause);
            _arena.Hold(hit.Target, pause);
            // Une parade parfaite renvoie le coup : c'est l'attaquant qui encaisse.
            string flung = parried ? hit.Source : hit.Target;
            float height = _arena.Height(flung);
            _arena.Fling(flung, parried ? -push : push, ImpactRules.LeanDegrees(table, force, hit.Guard, height, strength),
                ImpactRules.RecoilMetres(table, force, hit.Guard, height, strength));
            if (!hit.Lethal && !parried) _arena.Hurt(hit.Target, hit.Guard == ImpactGuard.Blocked);

            ImpactMatter body = due.Matter ?? ImpactRules.MatterOf(hit.Target, _arena.IsGhost(hit.Target)), matter = ImpactRules.Struck(body, hit.Guard);
            float flash = (float)ImpactRules.Scale(strength);
            bool lit = flash > 0f && (mine || metres < 12f) && _flashes.Ask(Time.time, ImpactRules.Vital(force, hit.Guard));
            if (lit && !parried)
                _arena.Flare(hit.Target, ImpactRules.Look(matter), (float)(table[ImpactValue.FlashPower] * ImpactRules.Scale(strength)
                    * (force == ImpactForce.Light || hit.Guard == ImpactGuard.Blocked ? 0.5 : 1)));
            _effects?.Strike(feet, _arena.Height(hit.Target), push, matter, force, hit.Guard, lit ? flash : 0f, ref _particlesLeft);
            if (byHero && force != ImpactForce.Light && _trail != null) _trail.Strengthen(ImpactRules.Scale(strength));

            _camera.Kick(parried ? -push : push, ImpactRules.KickMetres(table, hit, force, onHero, byHero, strength), table[ImpactValue.CameraSeconds],
                ImpactRules.FovDegrees(table, hit, force, onHero, byHero, strength));
            if (onHero && !parried)
            {
                _edgeGuarded = hit.Guard == ImpactGuard.Blocked;
                _edges.Hit(ImpactRules.Edges(push.x, push.z, _camera.Yaw), ImpactRules.EdgePower(table, force, hit.Guard, strength), table[ImpactValue.EdgeSeconds], Time.time);
            }

            if (_heard++ < ImpactRules.MaxHeard)
                Impacts?.Strike(matter, force, hit.Guard, ImpactRules.Loudness(metres), mine ? 0.4 * ImpactRules.Pan(push.x * (onHero ? -1f : 1f), push.z * (onHero ? -1f : 1f), _camera.Yaw)
                    : ImpactRules.Pan(away.x, away.z, _camera.Yaw));
            if (onHero && hit.Guard != ImpactGuard.Blocked && !parried) StyleLook.Play(Audio, StyleSound.Hurt, 0.45f);   // V2.54 : le héros encaisse
            if (ImpactRules.TellsBehind(hit, onHero, _combat.Player().View.Guarding) && _arena.Head(hit.Target) is Vector3 head)
                _floating.Add(new Floating { World = head + Vector3.up * 0.45f, Text = UiTexts.Get(ImpactRules.BehindText), Color = Labels.Behind, Born = Time.time });
        }

        /// <summary>Les coups demandés par l'éditeur (<see cref="HitTrial"/>), sur la bête affichée la plus proche.</summary>
        private void TakeTrial()
        {
            string nearest = null;
            float best = 30f * 30f;
            Vector3 hero = _arena.Player != null ? _arena.Player.position : Vector3.zero, toBeast = Vector3.forward;
            foreach (OtherState other in _combat.Others())
            {
                if (!other.IsEnemy || other.View.IsDead || !(_arena.Feet(other.Id) is Vector3 at)) continue;
                Vector3 d = at - hero;
                d.y = 0f;
                if (d.sqrMagnitude >= best) continue;
                best = d.sqrMagnitude;
                nearest = other.Id;
                toBeast = d.normalized;
            }
            Vector3 forward = Quaternion.Euler(0f, _camera.Yaw, 0f) * Vector3.forward;
            for (int i = 0; i < HitTrial.Pending.Count; i++)
            {
                HitTrial.Request request = HitTrial.Pending[i];
                if (request.At > Time.time) continue;
                HitTrial.Pending.RemoveAt(i--);
                if (nearest == null)
                {
                    Debug.Log("Essai des coups : aucune bête affichée à moins de 30 m.");
                    continue;
                }
                Impact hit = HitTrial.Of(request, _combat.PlayerId, nearest, toBeast, forward, out ImpactMatter? matter);
                Queue(hit, matter);
                Debug.Log("Essai des coups : " + request.Kind + (request.Side != null ? " (" + request.Side + ")" : "") + " · " + nearest + " · matières éclairées au dernier éclair : "
                    + _arena.Reactions.SlotsOf(request.Side != null ? _combat.PlayerId : nearest));
            }
        }
    }
}
