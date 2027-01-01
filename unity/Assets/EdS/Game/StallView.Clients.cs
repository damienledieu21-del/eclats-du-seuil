using System.Collections.Generic;
using EdS.Data.Stalls;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.24.6e : les clients des étals d'artisan. À chaque vente en personne, un villageois arrive de la place à pied, s'arrête devant la table et
    /// la regarde, puis repart (<see cref="StallClients"/>, portable et testé). Il est habillé comme les habitants
    /// (<c>SpaceView.DressResident</c>) : le modèle du kit des villageois, sinon le personnage du catalogue de son métier ; une capsule seulement
    /// quand le jeu n'a aucun personnage. Ses places sont prises sur le plafond des habitants. Affichage seulement, aucun obstacle.
    /// </summary>
    public sealed partial class StallView
    {
        private sealed class ClientBody
        {
            public StallClient Data;
            public bool Speaks;
            public ArtisanStall At;
            public StallPaths Paths;
            public Transform Body;
            public StyleBody Look;
            public float Height = 1f, Yaw;
            public bool Placed, Seen;
            public VillagerActivity Playing = (VillagerActivity)(-1);
            public readonly NearCameraHide Cut = new NearCameraHide();
        }

        private readonly List<ClientBody> _clients = new List<ClientBody>();
        private readonly List<StallVisit> _shown = new List<StallVisit>();   // V3.30.0 : la visite de chaque corps, au même rang que _clients
        private readonly List<int> _lanes = new List<int>();
        private bool _dressed;
        private Material _bare;   // la capsule, quand le jeu n'a aucun personnage

        /// <summary>Clients qui ont un corps en ce moment (pris sur le plafond des habitants, <c>SpaceView.ResidentsStep</c>).</summary>
        public static int ClientsShown { get; private set; }

        private void Clients(AdventureSession a, float deltaTime)
        {
            IReadOnlyList<StallVisit> visits = a.StallVisits;
            _dressed = false;
            if (visits.Count == 0 && _clients.Count == 0) return;
            for (int i = 0; i < _clients.Count; i++) _clients[i].Seen = false;
            double now = a.World.Zone.WorldTick + (a.Combat != null ? a.Combat.TickProgress : 0.0);
            int cap = StallClients.Cap(Application.isMobilePlatform ? DeviceTier.Phone : DeviceQuality.Tier);
            bool built = false;
            Camera camera = Camera.main;
            // Les plus récents d'abord : ce sont eux que l'on attend.
            for (int i = visits.Count - 1; i >= 0; i--)
            {
                // V3.30.0 (relecture indépendante) : un corps par visite, jamais par tick : l'écran de l'étal fige le monde, et deux clients hélés coup sur
                // coup arrivent au même tick. Celui qui marchande prend au besoin la place d'un client déjà servi.
                StallVisit visit = visits[i];
                string stall = visit.Stall;
                long tick = visit.Tick;
                int rank = StallClients.BodyFor(_shown, visit, cap);
                if (rank < 0) continue;
                ClientBody c = rank < _shown.Count && ReferenceEquals(_shown[rank], visit) ? _clients[rank] : null;
                if (c == null)
                {
                    if (built || now < tick) continue;
                    StallClient data = visit.Client;
                    if (!(Near(stall) is Stand stand)) continue;
                    // Les chemins de l'étal, calculés une fois, au premier client.
                    if (!(stand.Paths is StallPaths paths)) stand.Paths = paths = StallClients.Paths(stand.Def, a.Map.Obstacles, a.StallsBook.Stalls);
                    if (now >= tick + StallClients.Duration(data, paths, visit.Stay) * TicksPerSecond) continue;
                    if (rank < _clients.Count) Remove(rank);
                    _lanes.Clear();
                    for (int k = 0; k < _clients.Count; k++)
                        if (_shown[k].Stall == stall) _lanes.Add(_clients[k].Data.Lane);
                    c = Dress(StallClients.Seat(data, _lanes), stand.Def);
                    c.Paths = paths;
                    _clients.Add(c);
                    _shown.Add(visit);
                    built = _dressed = true;   // un corps habillé au plus par image
                }
                c.Seen = Place(c, visit, (now - tick) / TicksPerSecond, deltaTime, a, camera);
            }
            for (int i = _clients.Count - 1; i >= 0; i--)
                if (!_clients[i].Seen) Remove(i);
            ClientsShown = _clients.Count;
        }

        private const double TicksPerSecond = 20.0;   // tick logique de 50 ms

        private void Remove(int rank)
        {
            if (_clients[rank].Body != null) Object.Destroy(_clients[rank].Body.gameObject);
            _clients.RemoveAt(rank);
            _shown.RemoveAt(rank);
        }

        private Stand Near(string stall)
        {
            foreach (Stand s in _stands)
                if (s.Def.Id == stall) return s.Near ? s : null;
            return null;
        }

        private ClientBody Dress(StallClient data, ArtisanStall at)
        {
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = data.Id;
            Object.Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(_root.transform, false);
            body.transform.localScale = new Vector3(0.8f, 1f, 0.8f);
            // Les règles des habitants : le kit s'il est prêt, sinon le personnage du catalogue à son nom, sinon celui de son métier.
            StyleCatalog catalog = StyleCatalog.Loaded;
            VillagerModel kit = VillagerKit.Of(data.Model);
            StyleBody look = kit != null && VillagerKitLook.Prefab(kit) != null
                ? StyleLook.DressVillager(body, kit, (float)VillagerKit.FitHeight(kit, data.Scale), data.Id, data.Outfit) : null;
            if (look == null)
                look = StyleLook.Dress(body, StyleSlot.Character, catalog != null && catalog.Character(data.Model) != null ? data.Model : data.Character, 1.8f, data.Id);
            if (look == null)
            {
                if (_bare == null) _bare = ArenaView.MakeMaterial(new Color(0.42f, 0.38f, 0.34f));
                body.GetComponent<Renderer>().sharedMaterial = _bare;
            }
            else look.Rest(true);   // V3.25.7
            float size = (float)data.Scale * (1f + 0.01f * (StyleRules.Variant(data.Id, 11) - 5));
            body.transform.localScale = body.transform.localScale * size;
            return new ClientBody { Data = data, At = at, Body = body.transform, Look = look, Height = size };
        }

        /// <summary>Pose le client à sa place du moment ; faux quand sa visite est finie.</summary>
        private bool Place(ClientBody c, StallVisit visit, double seconds, float deltaTime, AdventureSession a, Camera camera)
        {
            StallStay stay = visit.Stay;
            StallClientPose pose = StallClients.At(c.Data, c.Paths, seconds, stay);
            c.Speaks = visit.Bubble != null && StallClients.Speaks(c.Data, c.Paths, seconds, stay, pose);
            if (!pose.Shown || a.StallsBook == null || c.At.Zone != _zone) return false;
            float fx = c.At.Facing.X.Raw / 10000f, fz = c.At.Facing.Z.Raw / 10000f, x0 = c.At.At.X.Raw / 10000f, z0 = c.At.At.Z.Raw / 10000f;
            (double wx, double wz) = StallClients.World(c.At, pose.X, pose.Z);
            float x = (float)wx, z = (float)wz;
            c.Body.position = new Vector3(x, c.Height + StyleWorld.StandHeight(x, z), z);
            float aim = (float)(pose.Yaw + StyleRules.FaceYaw(0, 0, fx, fz));
            if (!c.Placed) c.Yaw = aim;
            else if (deltaTime > 0f) c.Yaw = (float)Locomotion.TurnStep(c.Yaw, aim, pose.Moving ? 200.0 : 120.0, 0.15, deltaTime);
            c.Placed = true;
            c.Body.rotation = Quaternion.Euler(0f, c.Yaw, 0f);
            if (c.Look != null)
            {
                // Jeu figé (fenêtre ouverte, pause) : il ne marche pas sur place.
                VillagerActivity play = pose.Moving && !(deltaTime > 0f) ? VillagerActivity.Idle : StallClients.Gesture(pose, c.Speaks);   // V3.30.0 : il parle, il hésite
                if (play != c.Playing)
                {
                    c.Playing = play;
                    c.Look.Loop(play, StyleRules.Variant(c.Data.Id, 97));
                    // À la table, sa tête suit les pièces en vente ; en marche, son regard est libre.
                    if (pose.Moving) c.Look.Watch(null);
                    else
                    {
                        const float over = (float)StallClients.WatchZ;
                        c.Look.Watch(new Vector3(x0 + over * fx, StyleWorld.StandHeight(x0, z0) + (float)StallClients.WatchY, z0 + over * fz));
                    }
                }
                if (play == VillagerActivity.Walk) c.Look.Pace((float)(StallClients.Speed * c.Data.Pace));
            }
            // Comme un habitant : il ne se dessine plus quand il cache le héros à la caméra.
            if (camera != null && a.TryPlayerPosition(out double px, out double pz))
            {
                Vector3 eye = camera.transform.position;
                float y = c.Body.position.y;
                c.Cut.Update(c.Body, !CameraRules.HidesHero(eye.x, eye.y, eye.z, px, StyleWorld.StandHeight((float)px, (float)pz) + 1.5f, pz, x, z,
                    CameraRules.PasserRadius, y + c.Height), Time.time);
            }
            return true;
        }

        /// <summary>V3.30.0 : ce que disent les clients proches, au-dessus de leur tête (mêmes bulles que les habitants).</summary>
        public void Bubbles(Camera camera, Vector3 player, HudView hud)
        {
            if (camera == null || hud == null || hud.Speaker != null || hud.Presence.Staged) return;
            for (int i = 0; i < _clients.Count; i++)
            {
                ClientBody c = _clients[i];
                if (!c.Speaks || c.Body == null) continue;
                Vector3 at = c.Body.position;
                float dx = at.x - player.x, dz = at.z - player.z;
                if (dx * dx + dz * dz > 18f * 18f) continue;
                hud.Label(camera.WorldToScreenPoint(at + Vector3.up * (1.3f * c.Height)), _shown[i].Bubble, new Color(1f, 0.95f, 0.82f), NameRole.Speech, distance: Mathf.Sqrt(dx * dx + dz * dz));
            }
        }

        /// <summary>V3.25.7 : où sont montrés les clients des étals.</summary>
        public void ClientsAt(List<(double X, double Z)> into)
        {
            foreach (ClientBody c in _clients)
                if (c.Body != null) into.Add((c.Body.position.x, c.Body.position.z));
        }

        /// <summary>Tous les clients partis (zone quittée, aventure fermée).</summary>
        private void Dismiss()
        {
            foreach (ClientBody c in _clients)
                if (c.Body != null) Object.Destroy(c.Body.gameObject);
            _clients.Clear();
            _shown.Clear();
            ClientsShown = 0;
            if (_bare != null) Object.Destroy(_bare);
            _bare = null;
        }
    }
}
