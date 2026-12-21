using System.Collections.Generic;
using EdS.Data.Saves;
using EdS.Data.Zones;
using EdS.Runtime;
using EdS.World;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// Rendu de la météo (21 décembre 2026) : le champ de l'incendie. En été, sa pièce entière est semée (le blé des parcelles voisines, continué
    /// entre elles) : rien ne change d'un coup quand le feu prend. Chaque case se lit d'un coup d'œil (<see cref="FieldCellLook"/>) : blé debout ;
    /// roussi, des braises à son bord (le feu ira là) ; en feu (flammes, lueur, braises, panache qui se voit de loin) ; noire à chaumes calcinés ;
    /// mouillée et fumante (éteinte) ; ras et claire (fauchée). Le feu gagné, le champ garde ses traces jusqu'à la fin du jour du monde ;
    /// perdu, il est noir pendant les conséquences de l'événement.
    /// </summary>
    public sealed partial class MeteoView
    {
        private sealed class Cell
        {
            public Vector3 Center;
            public Mesh Ground;
            public Renderer GroundRenderer;
            public FireCellState State;
            public FieldCellLook Look = FieldCellLook.Wheat;
            public int Stage;
            public long Since;     // minute du monde où on l'a vue prendre feu
            public float SteamFor; // secondes de vapeur vive qui restent
        }

        private GameObject _field;
        private WorldEventFire _fieldData;
        private FieldWheat _wheat;
        private readonly List<Cell> _cells = new List<Cell>();
        private readonly List<Mesh> _fieldMeshes = new List<Mesh>();
        private readonly List<int> _burning = new List<int>(), _soaked = new List<int>();
        private readonly List<Vector3> _edges = new List<Vector3>();   // milieu et direction du bord entre une case en feu et une case menacée (par paires)
        private Light[] _fireLights = new Light[0];
        private AudioSource _crackle;
        private float _crackleBase;
        private float _flameDebt, _coreDebt, _smokeDebt, _emberDebt, _edgeDebt, _steamDebt;

        private WorldEventDefinition _fireEvent;
        private bool _aftermath, _season;
        private FieldFire _run;    // le dernier feu vu (gardé après sa fin : ses traces, le seau jeté)
        private long _runDay;

        private void SyncField(AdventureSession a, WorldSession w, bool outside, bool query, Vector3 camera, float deltaTime)
        {
            long day = w.Zone.Time.Day;
            if (query)
            {
                _fireEvent = outside ? w.FireEvent : null;
                _season = _fireEvent != null && w.FireSeasonOn(_fireEvent, day);
                _aftermath = _fireEvent != null && w.FieldFireNow == null && w.Aftermath(_fireEvent.Id);
            }
            FieldFire live = outside ? w.FieldFireNow : null;
            if (live != null)
            {
                _run = live;
                _runDay = day;
            }
            else if (_run != null && day != _runDay) _run = null;
            FieldFire shown = live ?? (outside && _run != null && _run.Outcome == EventOutcome.Won ? _run : null);
            bool black = shown == null && outside && _aftermath;
            WorldEventFire data = shown != null ? shown.Field : outside && _fireEvent != null && (_season || black) ? _fireEvent.Fire : null;
            if (data == null || !Near(data, camera))
            {
                if (_field != null) ForgetField();
                return;
            }
            if (_field == null || !ReferenceEquals(_fieldData, data)) BuildField(a, data);
            Read(shown, black);
            if (_wheat != null) _wheat.Draw(camera);
            Burn(live != null, deltaTime);
        }

        private bool Near(WorldEventFire data, Vector3 camera)
        {
            var area = MeteoLooks.Area(data);
            double dx = camera.x - (area.MinX + area.MaxX) / 2, dz = camera.z - (area.MinZ + area.MaxZ) / 2;
            double limit = _field != null ? MeteoLooks.FieldForgotten : MeteoLooks.FieldShown;
            return dx * dx + dz * dz < limit * limit;
        }

        private void BuildField(AdventureSession a, WorldEventFire data)
        {
            ForgetField();
            _fieldData = data;
            _field = new GameObject("Champ de l'incendie");
            _field.transform.SetParent(_root.transform, false);
            AdventureMap map = a.Map;
            _wheat = FieldWheat.Create(data, map != null ? map.AreaFields(map.Roads) : null);
            var area = MeteoLooks.Area(data);
            // Le blé et l'herbe du décor laissent la place au blé du champ (les mêmes touffes, aux mêmes places) ; sans blé au catalogue, rien à cacher.
            if (_wheat != null) FieldMask.Set((float)area.MinX, (float)area.MinZ, (float)area.MaxX, (float)area.MaxZ);
            float half = Raw(data.Cell) * 0.5f + (float)MeteoLooks.GroundOverlap;
            for (int i = 0; i < data.Cells; i++)
            {
                EdS.Domain.Space.GroundVector at = data.CenterOf(i);
                var c = new Cell { Center = StyleWorld.OnGround(new Vector3(Raw(at.X), 0f, Raw(at.Z))), State = FireCellState.Green };
                c.Ground = Patch("Sol de la case " + i, c.Center, half, _field.transform, out c.GroundRenderer);
                if (c.Ground != null) _fieldMeshes.Add(c.Ground);
                _cells.Add(c);
            }
            for (int i = 0; i < data.Wells.Count; i++) Well(i, StyleWorld.OnGround(new Vector3(Raw(data.Wells[i].X), 0f, Raw(data.Wells[i].Z))));
        }

        /// <summary>Un puits : celui de l'atelier (<c>puits_vallons</c>), sinon le puits fait par le code des bourgs ; un seau vide posé à côté.</summary>
        private void Well(int index, Vector3 at)
        {
            var well = new GameObject("puits " + index).transform;
            well.SetParent(_field.transform, false);
            well.position = at;
            StyleCatalog catalog = StyleCatalog.Loaded;
            BuildingLook own = catalog != null ? catalog.OwnBuilding("puits") : null;
            if (own != null && own.Model != null)
            {
                GameObject look = Object.Instantiate(own.Model, well, false);
                foreach (Collider c in look.GetComponentsInChildren<Collider>()) Object.Destroy(c);
                StyleLook.Ground(look, at.y - 0.03f);
            }
            else
            {
                var foot = new List<(double X, double Z)>();
                for (int k = 0; k < 8; k++) foot.Add((1.2 * System.Math.Cos((k + 0.5) * System.Math.PI / 4), 1.2 * System.Math.Sin((k + 0.5) * System.Math.PI / 4)));
                StyleBuildingShapes shapes = TownShapes.Building(StyleBuilding.Well, foot, "puits_champ_" + index, (0, 1), 2.5, 2.5, 2.5, 2.5);
                Material stone = Surface(StyleSurface.Stone, new Color(0.5f, 0.48f, 0.44f)), wood = Surface(StyleSurface.Wood, new Color(0.42f, 0.3f, 0.19f));
                foreach ((StyleMesh mesh, Material material, string name) in new[]
                    { (shapes.Stone, stone, "margelle"), (shapes.Wood, wood, "bois"), (shapes.Roof, wood, "toit"), (shapes.Dark, MaterialFor(new Color(0.045f, 0.05f, 0.06f)), "eau") })
                    if (mesh.Triangles.Count > 0) Shape(name, mesh, material, well, _fieldMeshes);
            }
            Transform pail = BucketLook(well, _fieldMeshes, out GameObject water);
            if (water != null) water.SetActive(false);
            float x = at.x + 1.35f, z = at.z + 0.5f;
            pail.position = new Vector3(x, StyleWorld.StandHeight(x, z), z);
        }

        /// <summary>Relit l'état des cases ; ne refait une allure qu'à un changement (état, voisinage du feu, palier de la case qui brûle).</summary>
        private void Read(FieldFire run, bool black)
        {
            bool changed = false;
            for (int i = 0; i < _cells.Count; i++)
            {
                Cell c = _cells[i];
                FireCellState state = run != null ? run.CellState(i) : black ? FireCellState.Burnt : FireCellState.Green;
                if (state != c.State)
                {
                    changed = true;
                    c.State = state;
                    if (state == FireCellState.Burning) c.Since = run.Minute;
                }
                else if (state == FireCellState.Burning && MeteoLooks.BurnStage(run.Minute - c.Since, run.Field.BurnMinutes) != c.Stage) changed = true;
            }
            if (!changed) return;
            _burning.Clear();
            _soaked.Clear();
            _edges.Clear();
            for (int i = 0; i < _cells.Count; i++)
            {
                Cell c = _cells[i];
                FieldCellLook look = MeteoLooks.Look(c.State, run != null && run.Outcome == null && c.State == FireCellState.Green && run.NextToFire(i));
                int stage = look == FieldCellLook.Burning ? MeteoLooks.BurnStage(run.Minute - c.Since, run.Field.BurnMinutes) : 0;
                if (look != c.Look || stage != c.Stage)
                {
                    if (look == FieldCellLook.Mown) Straw(c);
                    if (look == FieldCellLook.Soaked) c.SteamFor = (float)MeteoLooks.SteamSeconds;
                    c.Look = look;
                    c.Stage = stage;
                    if (_wheat != null) _wheat.Show(i, look, stage);
                    PaintPatch(c.Ground, c.GroundRenderer, MeteoLooks.Ground(look, stage), i);
                }
                if (look == FieldCellLook.Burning) _burning.Add(i);
                else if (look == FieldCellLook.Soaked) _soaked.Add(i);
                else if (look == FieldCellLook.Threatened)
                {
                    foreach (int n in _fieldData.Neighbours(i))
                        if (_cells[n].State == FireCellState.Burning)
                        {
                            Vector3 middle = (c.Center + _cells[n].Center) * 0.5f, across = c.Center - _cells[n].Center;
                            _edges.Add(middle + across * 0.06f);
                            _edges.Add(new Vector3(-across.z, 0f, across.x) * 0.5f);
                        }
                }
            }
            Lights();
            Crackle();
        }

        private void Straw(Cell c)
        {
            float half = Raw(_fieldData.Cell) * 0.45f;
            for (int k = 0; k < 14; k++)
                Particles.Puff(c.Center + new Vector3(Particles.Range(-half, half), 0.35f, Particles.Range(-half, half)), new Color(0.85f, 0.74f, 0.46f, 0.55f), 0.45f, 0.7f, 1.6f);
        }

        /// <summary>Lance les particules de l'image, au plafond de la machine, et fait vaciller la lueur.</summary>
        private void Burn(bool live, float deltaTime)
        {
            if (_burning.Count == 0 && _soaked.Count == 0 || deltaTime <= 0f) return;
            MeteoParticles p = Particles;
            float half = Raw(_fieldData.Cell) * 0.46f;
            int n = _burning.Count;
            if (n > 0)
            {
                for (int k = Due(ref _flameDebt, n, 26, MeteoParticles.FlameLife, p.Budget.Flames, deltaTime); k > 0; k--) p.Flame(Any(_burning).Center, half);
                for (int k = Due(ref _coreDebt, n, 14, MeteoParticles.CoreLife, p.Budget.Cores, deltaTime); k > 0; k--) p.Core(Any(_burning).Center, half);
                for (int k = Due(ref _smokeDebt, n, 5, MeteoParticles.SmokeLife, p.Budget.Smoke * 4 / 5, deltaTime); k > 0; k--) p.Plume(Any(_burning).Center, half);
                for (int k = Due(ref _emberDebt, n, 7, MeteoParticles.EmberLife, p.Budget.Embers / 2, deltaTime); k > 0; k--)
                    p.Ember(Any(_burning).Center + new Vector3(p.Range(-half, half), p.Range(0.4f, 1.4f), p.Range(-half, half)));
                int edges = _edges.Count / 2;
                for (int k = Due(ref _edgeDebt, edges, 9, MeteoParticles.EmberLife, p.Budget.Embers / 2, deltaTime); k > 0; k--)
                {
                    int e = Mathf.Min(edges - 1, (int)p.Range(0f, edges));
                    p.Ember(StyleWorldAt(_edges[2 * e] + _edges[2 * e + 1] * p.Range(-0.95f, 0.95f)), 0.7f);
                }
                float flicker = (float)(MeteoLooks.Glow(n) * LakeLooks.CampfireFlicker(_time));
                for (int i = 0; i < _fireLights.Length; i++)
                    if (_fireLights[i] != null && _fireLights[i].enabled) _fireLights[i].intensity = flicker;
            }
            // Une case éteinte fume blanc : vivement d'abord, puis un filet tant que le champ brûle.
            for (int i = 0; i < _soaked.Count; i++)
                if (_cells[_soaked[i]].SteamFor > 0f) _cells[_soaked[i]].SteamFor -= deltaTime;
            for (int k = Due(ref _steamDebt, _soaked.Count, 3, 4, p.Budget.Smoke / 5, deltaTime); k > 0; k--)
            {
                Cell c = Any(_soaked);
                if (c.SteamFor <= 0f && (!live || p.Range(0f, 1f) > 0.3f)) continue;
                p.Puff(c.Center + new Vector3(p.Range(-half, half), 0.3f, p.Range(-half, half)), new Color(0.88f, 0.89f, 0.9f, 0.42f), 0.8f, 1.1f, 4f);
            }
        }

        private Cell Any(List<int> cells) => _cells[cells[Mathf.Min(cells.Count - 1, (int)Particles.Range(0f, cells.Count))]];

        private static Vector3 StyleWorldAt(Vector3 p) => new Vector3(p.x, StyleWorld.StandHeight(p.x, p.z) + 0.15f, p.z);

        /// <summary>Particules à lancer cette image (<see cref="MeteoLooks.Rate"/>), le reste gardé pour la suivante ; jamais plus de 12 d'un coup.</summary>
        private static int Due(ref float debt, int sources, double each, double life, int max, float deltaTime)
        {
            debt = Mathf.Min(12f, debt + (float)MeteoLooks.Rate(sources, each, life, max) * deltaTime);
            int due = (int)debt;
            debt -= due;
            return due;
        }

        /// <summary>Les lueurs du feu (une à trois, sans ombre), réparties sur les cases en feu.</summary>
        private void Lights()
        {
            if (_fireLights.Length == 0 && _burning.Count > 0)
            {
                _fireLights = new Light[Particles.Budget.Lights];
                for (int i = 0; i < _fireLights.Length; i++)
                {
                    Light light = new GameObject("Lueur de l'incendie " + i).AddComponent<Light>();
                    light.transform.SetParent(_field.transform, false);
                    light.type = LightType.Point;
                    light.shadows = LightShadows.None;
                    var c = LakeLooks.CampfireColor;
                    light.color = new Color((float)c.R, (float)c.G, (float)c.B);
                    light.range = (float)MeteoLooks.GlowRange;
                    _fireLights[i] = light;
                }
            }
            for (int i = 0; i < _fireLights.Length; i++)
            {
                bool lit = i < _burning.Count;
                _fireLights[i].enabled = lit;
                if (lit) _fireLights[i].transform.position = _cells[_burning[i * _burning.Count / Mathf.Min(_fireLights.Length, _burning.Count)]].Center + Vector3.up * 1.8f;
            }
        }

        /// <summary>Le crépitement : la boucle du feu de camp du catalogue (sinon celle du four), en 3D, au milieu des cases en feu.</summary>
        private void Crackle()
        {
            StyleCatalog catalog = StyleCatalog.Loaded;
            if (_crackle == null)
            {
                AudioClip clip = _burning.Count == 0 || catalog == null ? null : catalog.AmbienceClip(StyleAmbience.Campfire) ?? catalog.AmbienceClip(StyleAmbience.Bakery);
                if (clip == null) return;
                var go = new GameObject("Crépitement de l'incendie");
                go.transform.SetParent(_field.transform, false);
                _crackle = go.AddComponent<AudioSource>();
                _crackle.clip = clip;
                _crackle.loop = true;
                _crackle.playOnAwake = false;
                _crackle.spatialBlend = 1f;
                _crackle.dopplerLevel = 0f;
                _crackle.rolloffMode = AudioRolloffMode.Linear;
                _crackle.minDistance = 5f;
                _crackle.maxDistance = 70f;
                _crackleBase = catalog.AmbienceVolume * 2f;
                SoundMixer.Track(_crackle, SoundBus.Ambience, 0f);
                _crackle.Play();
            }
            if (_burning.Count > 0)
            {
                Vector3 middle = Vector3.zero;
                foreach (int i in _burning) middle += _cells[i].Center;
                _crackle.transform.position = middle / _burning.Count + Vector3.up;
            }
            SoundMixer.Retrack(_crackle, _crackleBase * (float)MeteoLooks.Crackle(_burning.Count));
        }

        private void ForgetField()
        {
            FieldMask.Clear();
            if (_wheat != null) _wheat.Destroy();
            _wheat = null;
            foreach (Mesh m in _fieldMeshes) if (m != null) Object.Destroy(m);
            _fieldMeshes.Clear();
            if (_field != null) Object.Destroy(_field);
            _field = null;
            _fieldData = null;
            _crackle = null;
            _fireLights = new Light[0];
            _cells.Clear();
            _burning.Clear();
            _soaked.Clear();
            _edges.Clear();
        }
    }
}
