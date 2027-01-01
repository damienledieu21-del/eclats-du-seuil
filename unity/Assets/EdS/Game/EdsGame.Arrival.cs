using System;
using System.Collections.Generic;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>V3.27.1 (essai joué du 29 décembre 2026, défaut 9) : la fin de la pose du monde derrière l'écran titre (<see cref="ArrivalSettle"/>).</summary>
    public sealed partial class EdsGame
    {
        /// <summary>
        /// Pose ce que <see cref="RehearseShown"/> n'a pas fini, une image par morceau, puis dessine le monde dans les quatre directions derrière l'écran
        /// opaque. Le monde n'avance pas, rien n'est lu au clavier, aucun son.
        /// </summary>
        private IEnumerable<bool> SettleShown(AdventureSession a)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            double before = 0.0;
            int images = 0;
            bool pending = true;
            while (ArrivalSettle.More(pending, clock.Elapsed.TotalSeconds))
            {
                yield return true;
                images++;
                double now = clock.Elapsed.TotalSeconds;
                pending = SettleOnce(a, (float)(now - before));
                before = now;
            }
            Debug.Log("Pose finie derrière l'écran titre (V3.27.1) : " + images + " images, " + clock.ElapsedMilliseconds + " ms" + (pending ? ", il en reste" : ""));
            if (_camera == null) yield break;
            // Une image d'avance : Update découvre la caméra, puis cette suite la tourne juste avant le rendu.
            _warmRenders = ArrivalSettle.Directions;
            Transform eye = _camera.Camera.transform;
            Quaternion straight = eye.rotation;
            for (int i = 0; i < ArrivalSettle.Directions; i++)
            {
                yield return true;
                if (eye == null) yield break;
                eye.rotation = Quaternion.Euler(0f, ArrivalSettle.Turn(i), 0f) * straight;
            }
            yield return true;
            if (eye != null) eye.rotation = straight;
            FrameProbe.Mark("monde posé et dessiné dans les quatre directions");
        }

        /// <summary>
        /// V3.28.2 : pour une tournée de photos (<see cref="CountryTour"/>) : pose encore un morceau du monde autour de la caméra ; vrai tant qu'il en reste, ou que le
        /// lieu n'est pas encore là.
        /// </summary>
        internal bool PoseMore(float seconds) => _adventure == null || _arena == null || _combat == null || _markers == null || _camera == null || SettleOnce(_adventure, seconds);

        /// <summary>V3.28.2 : l'aventure en cours et sa caméra, pour les tournées ; null sans partie ouverte.</summary>
        internal AdventureSession TourAdventure => _adventure;
        internal CameraRig TourCamera => _camera;

        /// <summary>Un morceau de pose ; vrai tant qu'il en reste. Facultatif : une erreur est écrite et la première image vue fera le reste, comme avant.</summary>
        private bool SettleOnce(AdventureSession a, float seconds)
        {
            if (a == null || _arena == null || _combat == null || _markers == null || _camera == null) return false;
            var slice = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                Vector3 eye = _camera.Camera.transform.position;
                if (_chronicle == null) _chronicle = new ChronicleView();
                if (_stall == null) _stall = new StallView();
                if (_wedding == null) _wedding = new WeddingView();
                _chronicle.Sync(a, 0f);
                bool pending = true;
                while (ArrivalSettle.Slice(pending, slice.Elapsed.TotalMilliseconds))
                {
                    _stall.Sync(a, 0f);
                    _wedding.Sync(a, _markers, _arena, _combat, null, 0f, _stall);
                    _arena.SyncCrowd(a.World, _sectorCrowd, _combat, 0f);
                    pending = _arena.Settle(_combat, eye) | _wedding.Pending | _stall.Pending;
                }
                pending |= CountryView.Settle(eye, Math.Max(5.0, ArrivalSettle.SliceMs - slice.Elapsed.TotalMilliseconds));   // V3.29.2 : les collines
                if (_snowCover != null) _snowCover.Sync(seconds, a.Sheltered, _arena.DecorRoot, CellStreamView.CurrentRoot, _stall.SnowRoot, _wedding.SnowRoot);
                FrameProbe.Lap("démarrage : fin de la pose");
                return pending;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                return false;
            }
        }
    }
}
