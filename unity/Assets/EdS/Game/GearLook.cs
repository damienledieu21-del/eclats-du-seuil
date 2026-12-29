using System.Collections.Generic;
using EdS.Data.Items;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// Sous-lot V1.2 (« sur le Bastion, on voit l'arme, le bouclier et la cape ») : montre l'équipement visible du joueur (<see cref="VisibleGear"/>).
    /// Avec le paladin de Mixamo, son épée et son bouclier (dans le modèle) restent et prennent la teinte de la rareté ; une arme d'une autre
    /// forme (masse, hache, marteau) cache l'épée et prend une forme simple dans la main droite. Sans modèle, l'arme et le bouclier sont des
    /// formes simples. La cape est toujours une forme simple dans le dos : aucun modèle de cape n'est dans les packs déposés (et aucun achat
    /// sans l'accord de Damien). Affichage seulement : rien ne revient vers le moteur.
    /// V3.15.3 : le kit du héros (<see cref="HeroKit"/>, voir GearLook.Heros.cs) passe d'abord : cape, masse, hache, marteau, épée, rondache, écu et
    /// pavois de l'atelier ; ce qui est décrit ci-dessus reste le repli quand un modèle du kit manque.
    /// </summary>
    public sealed partial class GearLook
    {
        private readonly Transform _body;
        private readonly bool _styled;
        private readonly List<GameObject> _shapes = new List<GameObject>();
        private readonly List<Renderer> _sword = new List<Renderer>();
        private readonly List<Renderer> _shield = new List<Renderer>();
        private readonly Transform _hand;
        private readonly Transform _leftHand;
        private readonly Transform _back;
        private GameObject _held;
        private HeldPastry _heldShown;
        private VisibleGear _shown;

        /// <summary>
        /// Relecture de la PR #75 : couleurs de base des matériaux de l'épée et du bouclier du modèle, relevées une fois, pour les remettre
        /// quand l'objet porté redevient commun (sinon la teinte d'un objet rare restait).
        /// </summary>
        private readonly Dictionary<Renderer, Color[]> _baseColors = new Dictionary<Renderer, Color[]>();

        public GearLook(Transform body, bool styled)
        {
            _body = body;
            _styled = styled;
            if (!styled) return;
            // Les pièces du paladin « W/Prop » et ses os, reconnus par leur nom (Mixamo : « mixamorig:RightHand », « mixamorig:Spine2 »).
            // V3.23.18 (essai du 18 décembre 2026 à 14 h 28 : bouclier dédoublé) : les pièces inactives aussi (une pièce cachée à la création,
            // puis rallumée, n'échappe plus au masquage), et le bouclier reconnu par une règle pure (HeroKit.IsBodyShieldPart).
            foreach (Renderer r in body.GetComponentsInChildren<Renderer>(true))
            {
                string n = (r.name ?? "").ToLowerInvariant();
                if (HeroKit.IsGearHolder(r.name)) continue;
                if (n.Contains("sword")) _sword.Add(r);
                else if (HeroKit.IsBodyShieldPart(r.name)) _shield.Add(r);
                else
                {
                    // Relevé pour l'essai : un bouclier fondu dans un autre maillage (une de ses matières le nomme) ne se cache pas pièce par pièce.
                    foreach (Material m in r.sharedMaterials ?? new Material[0])
                        if (m != null && HeroKit.IsBodyShieldPart(m.name))
                        {
                            _shieldInside.Add(r.name + " / " + m.name);
                            break;
                        }
                    continue;
                }
                // « materials » donne les copies propres à cette pièce (créées au premier appel, les mêmes ensuite) : on les teinte et on
                // garde leur couleur d'origine.
                Material[] materials = r.materials;
                var colors = new Color[materials.Length];
                for (int i = 0; i < materials.Length; i++) colors[i] = BaseColor(materials[i]);
                _baseColors[r] = colors;
            }
            foreach (Transform t in body.GetComponentsInChildren<Transform>())
            {
                string n = t.name ?? "";
                // Sous-lot V2.11 : aussi les squelettes de Quaternius (« hand.r », « Hand_R »), pour l'arme en main des corps humains.
                string low = n.ToLowerInvariant();
                if (_hand == null && (n.EndsWith("RightHand") || low == "hand.r" || low == "hand_r" || low.EndsWith(":hand_r"))) _hand = t;
                // V2.56.1 : la main gauche, pour la pâtisserie tenue (HeldPastries).
                if (_leftHand == null && (n.EndsWith("LeftHand") || low == "hand.l" || low == "hand_l" || low.EndsWith(":hand_l"))) _leftHand = t;
                if (_back == null && (n.EndsWith("Spine2") || low == "chest" || low == "spine_02" || low == "spine.002")) _back = t;
            }
            KitBody();   // V3.15.3 : os du cou et pieds, pour la cape du kit du héros
        }

        /// <summary>
        /// Montre <paramref name="gear"/> (rien ne se refait si rien n'a changé). Appelé à chaque image : V3.23.18, les pièces de bouclier du
        /// corps qui doivent être cachées le restent même si quelqu'un d'autre les a rallumées (jamais rallumées ici hors changement).
        /// </summary>
        public void Show(VisibleGear gear)
        {
            if (gear == null) return;
            if (gear.Equals(_shown))
            {
                KeepBodyPiecesHidden();
                return;
            }
            _shown = gear;
            foreach (GameObject shape in _shapes) Object.Destroy(shape);
            _shapes.Clear();
            DropStrayHolders();
            bool sword = gear.Weapon == WeaponLook.Sword;
            // V3.24.4 : la couleur de l'apparence héroïque portée de chaque pièce remplace la teinte de sa rareté (affichage seulement).
            _pieceColor = Rgb(gear.Heroic.Weapon);
            // V3.23.18 : l'épée du modèle (celle du paladin) ne se montre que si aucune arme n'est posée dans la main à sa place.
            _bodySwordShown = sword && _styled && _sword.Count > 0;
            foreach (Renderer r in _sword)
            {
                r.enabled = _bodySwordShown;
                Tint(r, gear.WeaponRarity);
            }
            // V3.15.3 : le bouclier du kit du héros (rondache, écu, pavois). Un corps qui a déjà son bouclier dans son modèle (le paladin :
            // un écu) le garde pour un écu ; pour une rondache ou un pavois, il est caché et celui du kit le remplace.
            // V3.23.18 : un seul bouclier : les sources sont essayées dans l'ordre de HeroKit.ShieldSources, la première posée est la seule ;
            // celui du corps n'est montré que s'il est cette source.
            _pieceColor = Rgb(gear.Heroic.Shield);
            HeroKit.ShieldSource? placed = PlaceShield(gear.Shield, gear.ShieldRarity);
            _bodyShieldShown = HeroKit.ShowsBodyShield(placed);
            foreach (Renderer r in _shield)
            {
                if (r == null) continue;
                r.enabled = _bodyShieldShown;
                Tint(r, gear.ShieldRarity);
            }
            _pieceColor = Rgb(gear.Heroic.Weapon);
            if (gear.Weapon != WeaponLook.None && !_bodySwordShown) Weapon(gear.Weapon, gear.WeaponRarity);
            _pieceColor = Rgb(gear.Heroic.Cloak);
            if (gear.Cloak) Cloak(gear.CloakRarity);
            _pieceColor = null;
            Report(gear, placed);
        }

        /// <summary>
        /// V3.27.0 : garde et pointe de l'arme dans le monde, pour sa traînée : le long de l'arme posée dans la main (manche dressé), sinon, celle
        /// du modèle, dans le prolongement du bras. Faux sans main droite reconnue.
        /// </summary>
        internal bool Blade(out Vector3 grip, out Vector3 tip)
        {
            grip = tip = default;
            if (!_styled || _hand == null) return false;
            grip = _hand.position;
            Vector3 along = Vector3.zero;
            for (int i = 0; i < _shapes.Count && along.sqrMagnitude < 0.01f; i++)
                if (_shapes[i] != null && _shapes[i].transform.parent == _hand) along = _shapes[i].transform.rotation * Vector3.up;
            if (along.sqrMagnitude < 0.01f && _hand.parent != null) along = (grip - _hand.parent.position).normalized;
            tip = grip + along * (float)Wave5.WeaponLength(_shown != null ? _shown.Weapon : WeaponLook.Sword);
            return along.sqrMagnitude > 0.01f;
        }

        /// <summary>
        /// V3.24.4 : couleur de l'apparence héroïque de la pièce en train d'être posée (arme, bouclier, cape), ou null : la teinte de sa rareté.
        /// Donnée par <see cref="Show"/> pièce par pièce.
        /// </summary>
        private Color? _pieceColor;

        /// <summary>V3.24.4 : la couleur qui teinte la pièce en cours : son apparence héroïque, sinon sa rareté.</summary>
        private Color PieceColor(ItemRarity rarity) => _pieceColor ?? AdventureBook.RarityColor(rarity);

        /// <summary>V3.24.4 : la pièce en cours garde ses couleurs d'origine (commune, sans apparence héroïque).</summary>
        private bool Plain(ItemRarity rarity) => rarity == ItemRarity.Common && _pieceColor == null;

        private static Color? Rgb((double R, double G, double B)? c) => c.HasValue ? new Color((float)c.Value.R, (float)c.Value.G, (float)c.Value.B) : (Color?)null;

        /// <summary>V3.23.18 : la pièce de bouclier du corps est montrée (il est la source posée) ; sinon elle reste cachée.</summary>
        private bool _bodyShieldShown;

        /// <summary>V3.23.18 : l'épée du modèle du corps est montrée (aucune arme posée à sa place).</summary>
        private bool _bodySwordShown;

        /// <summary>V3.23.18 : rendus du corps dont une matière nomme un bouclier (relevé de l'essai seulement).</summary>
        private readonly List<string> _shieldInside = new List<string>();

        /// <summary>
        /// V3.23.18 : pose le bouclier <paramref name="look"/> depuis la première source de <see cref="HeroKit.ShieldSources"/> qui se pose
        /// (le kit, le bouclier du corps, la copie de celui du paladin, les formes simples) ; null sans bouclier. Jamais deux.
        /// </summary>
        private HeroKit.ShieldSource? PlaceShield(ShieldLook look, ItemRarity rarity)
        {
            foreach (HeroKit.ShieldSource source in HeroKit.ShieldSources(look, _styled && _shield.Count > 0))
            {
                switch (source)
                {
                    case HeroKit.ShieldSource.Kit:
                        if (KitShield(look, rarity)) return source;
                        break;
                    case HeroKit.ShieldSource.Body:
                        return source;
                    case HeroKit.ShieldSource.PaladinCopy:
                        if (ShieldModel(rarity)) return source;
                        break;
                    case HeroKit.ShieldSource.Simple:
                        Shield(look, rarity);
                        return source;
                }
            }
            return null;
        }

        /// <summary>
        /// V3.23.18 : à chaque image, une pièce du corps qui doit être cachée (bouclier remplacé, épée remplacée) et qu'un autre a rallumée
        /// est éteinte à nouveau. Rien n'est rallumé ici : un corps caché exprès (le souvenir de Galeran) le reste.
        /// </summary>
        private void KeepBodyPiecesHidden()
        {
            if (!_bodyShieldShown)
                for (int i = 0; i < _shield.Count; i++)
                    if (_shield[i] != null && _shield[i].enabled) _shield[i].enabled = false;
            if (!_bodySwordShown)
                for (int i = 0; i < _sword.Count; i++)
                    if (_sword[i] != null && _sword[i].enabled) _sword[i].enabled = false;
        }

        /// <summary>
        /// V3.23.18 : détruit sur le corps tout support d'équipement (« Bouclier ( », « Arme ( », « Cape ( », <see cref="HeroKit.IsGearHolder"/>)
        /// que l'équipement en cours n'a pas posé : un reste d'un habillage précédent ne double jamais le bouclier ou l'arme.
        /// </summary>
        private void DropStrayHolders()
        {
            if (_body == null) return;
            foreach (Transform t in _body.GetComponentsInChildren<Transform>(true))
                if (t != null && t != _body && HeroKit.IsGearHolder(t.name)) Object.Destroy(t.gameObject);
        }

        /// <summary>
        /// V3.23.18 : une ligne dans la console à chaque changement d'équipement visible : la source du bouclier posé, les pièces de bouclier
        /// du corps et si elles sont montrées, l'épée du corps. Pour l'essai : un bouclier encore dédoublé se lit ici.
        /// </summary>
        private void Report(VisibleGear gear, HeroKit.ShieldSource? placed)
        {
            var parts = new List<string>();
            foreach (Renderer r in _shield) if (r != null) parts.Add(r.name);
            Debug.Log("Équipement visible (V3.23.18) : bouclier " + gear.Shield + " par " + (placed.HasValue ? placed.Value.ToString() : "rien")
                + " ; pièces de bouclier du corps : " + (parts.Count == 0 ? "aucune" : string.Join(", ", parts) + (_bodyShieldShown ? " (montrées)" : " (cachées)"))
                + (_shieldInside.Count > 0 ? " ; bouclier fondu dans un maillage du corps : " + string.Join(", ", _shieldInside) : "")
                + " ; arme " + gear.Weapon + (_bodySwordShown ? " (celle du corps)" : _sword.Count > 0 ? " (celle du corps cachée)" : ""));
        }

        /// <summary>Teinte de la rareté sur une pièce du modèle ; commune : ses couleurs d'origine remises (relecture de la PR #75).</summary>
        private void Tint(Renderer r, ItemRarity rarity)
        {
            if (!_baseColors.TryGetValue(r, out Color[] colors)) return;
            Material[] materials = r.materials;
            Color tint = Color.Lerp(Color.white, PieceColor(rarity), 0.45f);
            for (int i = 0; i < materials.Length && i < colors.Length; i++)
                if (materials[i] != null) ArenaView.ApplyColor(materials[i], Plain(rarity) ? colors[i] : tint);
        }

        /// <summary>Couleur de base d'un matériau (celle que <see cref="ArenaView.ApplyColor"/> remplace), blanc sans couleur.</summary>
        private static Color BaseColor(Material m) =>
            m == null ? Color.white : m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;

        private GameObject Shape(string name, PrimitiveType type, Transform parent, Vector3 position, Vector3 euler, Vector3 scale, Color color)
        {
            GameObject shape = GameObject.CreatePrimitive(type);
            shape.name = name;
            Object.Destroy(shape.GetComponent<Collider>());
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = position;
            shape.transform.localRotation = Quaternion.Euler(euler.x, euler.y, euler.z);
            shape.transform.localScale = scale;
            shape.GetComponent<Renderer>().sharedMaterial = ArenaView.MakeMaterial(color);
            _shapes.Add(shape);
            return shape;
        }

        private void Weapon(WeaponLook look, ItemRarity rarity)
        {
            // Sous-lot V2.11 (5e vague) : la vraie masse, la hache ou l'épée (le marteau : celui de la forge), sinon les formes simples.
            if (KitWeapon(look, rarity)) return;   // V3.15.3 : la masse, la hache, le marteau ou l'épée du kit du héros d'abord
            if (WeaponModel(look, rarity)) return;
            Color metal = Color.Lerp(new Color(0.72f, 0.74f, 0.78f), PieceColor(rarity), 0.35f), wood = new Color(0.42f, 0.28f, 0.16f);
            // Dans la main droite du modèle, sinon sur le flanc droit du corps simple (capsule de 2 m centrée à 1 m).
            Transform parent = _styled && _hand != null ? _hand : _body;
            Vector3 at = _styled && _hand != null ? Vector3.zero : new Vector3(0.55f, -0.1f, 0.15f);
            float k = _styled && _hand != null ? 1f / Mathf.Max(0.01f, _hand.lossyScale.y) : 1f;
            GameObject handle = Shape("Manche", PrimitiveType.Cylinder, parent, at, Vector3.zero, new Vector3(0.05f, 0.45f, 0.05f) * k, wood);
            Vector3 top = at + new Vector3(0f, 0.45f, 0f) * k;
            switch (look)
            {
                case WeaponLook.Mace:
                    Shape("Tête de masse", PrimitiveType.Sphere, parent, top, Vector3.zero, new Vector3(0.18f, 0.18f, 0.18f) * k, metal);
                    break;
                case WeaponLook.Axe:
                    Shape("Fer de hache", PrimitiveType.Cube, parent, top + new Vector3(0.1f, 0f, 0f) * k, Vector3.zero, new Vector3(0.22f, 0.16f, 0.03f) * k, metal);
                    break;
                case WeaponLook.Hammer:
                    Shape("Tête de marteau", PrimitiveType.Cube, parent, top, Vector3.zero, new Vector3(0.3f, 0.14f, 0.14f) * k, metal);
                    break;
                default:
                    Object.Destroy(handle);
                    _shapes.Remove(handle);
                    Shape("Lame", PrimitiveType.Cube, parent, at + new Vector3(0f, 0.45f, 0f) * k, Vector3.zero, new Vector3(0.06f, 0.9f, 0.02f) * k, metal);
                    Shape("Garde", PrimitiveType.Cube, parent, at, Vector3.zero, new Vector3(0.22f, 0.04f, 0.04f) * k, wood);
                    break;
            }
        }

        /// <summary>
        /// Bouclier de repli (aucun modèle de bouclier dans les packs déposés ; essai du 1er décembre 2026 : « le bouclier est un rectangle beige
        /// plat ») : une face de bois sombre (teintée de la rareté si l'objet n'est pas commun), un cerclage de fer qui déborde, un umbo de fer
        /// au centre. Au bras gauche du corps, comme avant.
        /// </summary>
        private void Shield(ShieldLook look, ItemRarity rarity)
        {
            Color face = Plain(rarity) ? ShieldWood : Color.Lerp(ShieldWood, PieceColor(rarity), 0.45f);
            Vector3 at = new Vector3(-0.5f, 0f, 0.25f);
            switch (look)
            {
                case ShieldLook.Round:
                    Shape("Rondache · cerclage", PrimitiveType.Cylinder, _body, at, new Vector3(0f, 0f, 90f), new Vector3(0.64f, 0.025f, 0.64f), ShieldIron);
                    Shape("Rondache", PrimitiveType.Cylinder, _body, at + new Vector3(-0.02f, 0f, 0f), new Vector3(0f, 0f, 90f), new Vector3(0.58f, 0.03f, 0.58f), face);
                    break;
                case ShieldLook.Tower:
                    Shape("Pavois · cerclage", PrimitiveType.Cube, _body, at, Vector3.zero, new Vector3(0.04f, 1.14f, 0.64f), ShieldIron);
                    Shape("Pavois", PrimitiveType.Cube, _body, at + new Vector3(-0.02f, 0f, 0f), Vector3.zero, new Vector3(0.04f, 1.06f, 0.56f), face);
                    break;
                default:
                    Shape("Écu · cerclage", PrimitiveType.Cube, _body, at, Vector3.zero, new Vector3(0.04f, 0.79f, 0.59f), ShieldIron);
                    Shape("Écu", PrimitiveType.Cube, _body, at + new Vector3(-0.02f, 0f, 0f), Vector3.zero, new Vector3(0.04f, 0.71f, 0.51f), face);
                    break;
            }
            Shape("Umbo", PrimitiveType.Sphere, _body, at + new Vector3(-0.04f, 0f, 0f), Vector3.zero, new Vector3(0.08f, 0.14f, 0.14f), ShieldIron);
        }

        /// <summary>
        /// V2.94 (essai joué du 2 décembre 2026, défaut 17 : « le dos du bouclier est une plaque grise sans texture ; il flotte à côté du
        /// héros ») : le vrai bouclier du paladin de Mixamo (son maillage et ses matériaux, tels qu'au repos du modèle) sur l'avant-bras gauche
        /// d'un autre corps (héros fait au créateur). Il garde sa place le long de l'avant-bras, son écart à l'avant-bras, son côté (repéré
        /// par rapport au corps) et son orientation par rapport à l'avant-bras, à l'échelle des avant-bras ; enfant de l'avant-bras, il suit
        /// le bras. Faux sans catalogue, sans paladin ou sans bouclier dans le paladin, sans main gauche (corps simple) : bouclier de repli.
        /// </summary>
        private bool ShieldModel(ItemRarity rarity)
        {
            StyleCatalog catalog = StyleCatalog.Loaded;
            GameObject paladin = catalog != null ? catalog.Hero : null;
            if (paladin == null || !_styled || _leftHand == null || _leftHand.parent == null) return false;
            SkinnedMeshRenderer source = null;
            SkinnedMeshRenderer[] skins = paladin.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (SkinnedMeshRenderer s in skins)
                if (source == null && s.sharedMesh != null && (s.name ?? "").ToLowerInvariant().Contains("shield")) source = s;
            Transform hand = null;
            foreach (Transform t in paladin.GetComponentsInChildren<Transform>(true))
                if (hand == null && (t.name ?? "").EndsWith("LeftHand")) hand = t;
            if (source == null || hand == null || hand.parent == null) return false;
            // Le paladin, dans l'espace de sa racine : avant-bras et centre du bouclier. V2.95 (vérification à l'écran de la V2.94, essai du
            // 2 décembre 2026 à 22 h 38 : bouclier flottant au-dessus de l'épaule) : l'avant-bras est pris dans la pose de liaison des maillages
            // (celle des sommets du bouclier), pas dans la pose du modèle importé, qui peut en différer ; la pose du modèle reste un repli.
            Transform root = paladin.transform;
            Quaternion toRoot = Quaternion.Inverse(root.rotation);
            float rootScale = Mathf.Max(1e-4f, root.lossyScale.x);
            Vector3 a0, a1;
            if (!BindPosition(skins, hand.parent, root, out a0) || !BindPosition(skins, hand, root, out a1))
            {
                a0 = root.InverseTransformPoint(hand.parent.position);
                a1 = root.InverseTransformPoint(hand.position);
            }
            Vector3 dP = a1 - a0;
            float lenP = dP.magnitude;
            if (lenP < 1e-4f) return false;
            dP /= lenP;
            Bounds bounds = source.sharedMesh.bounds;
            Vector3 rel = root.InverseTransformPoint(source.transform.TransformPoint(bounds.center)) - a0;
            float along = Vector3.Dot(rel, dP);
            Vector3 side = rel - dP * along;
            float apart = side.magnitude;
            Vector3 oP = apart > 1e-4f ? side / apart : Across(dP, Vector3.forward);
            // V2.95 : quoi que disent les poses, le centre du bouclier reste sur l'avant-bras (entre le coude et le poignet, à moins d'un
            // tiers de sa longueur de l'os) : jamais un bouclier qui flotte.
            along = Mathf.Clamp(along, ShieldAlongMin * lenP, ShieldAlongMax * lenP);
            apart = Mathf.Min(apart, ShieldApartMax * lenP);
            Quaternion relative = Quaternion.Inverse(Quaternion.LookRotation(dP, oP)) * (toRoot * source.transform.rotation);
            float meshScale = source.transform.lossyScale.x / rootScale;
            // Le corps du héros (monde, maintenant) : même repère, le côté du bouclier rapporté au corps (la racine du paladin regarde +Z).
            Transform arm = _leftHand.parent;
            Vector3 dQ = _leftHand.position - arm.position;
            float lenQ = dQ.magnitude;
            if (lenQ < 1e-4f) return false;
            dQ /= lenQ;
            Vector3 oQ = Across(dQ, _body.rotation * oP);
            float k = lenQ / lenP;
            Quaternion rotation = Quaternion.LookRotation(dQ, oQ) * relative;
            float scale = meshScale * k;
            Vector3 center = arm.position + dQ * (along * k) + oQ * (apart * k);
            var holder = new GameObject(HeroKit.ShieldHolderPrefix + "V2.94)");
            holder.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
            MeshRenderer renderer = holder.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = source.sharedMaterials;
            holder.transform.rotation = rotation;
            holder.transform.localScale = Vector3.one * scale;
            holder.transform.position = center - rotation * (bounds.center * scale);
            holder.transform.SetParent(arm, true);
            if (!Plain(rarity))
            {
                Color tint = Color.Lerp(Color.white, PieceColor(rarity), 0.45f);
                foreach (Material m in Wave5View.Copies(renderer, holder)) if (m != null) ArenaView.ApplyColor(m, StyleLook.BaseColor(m) * tint);
            }
            _shapes.Add(holder);
            return true;
        }

        /// <summary>V2.95 : place du centre du bouclier le long de l'avant-bras (part de sa longueur, depuis le coude) et écart à l'os au plus.</summary>
        internal const float ShieldAlongMin = 0.15f, ShieldAlongMax = 0.95f, ShieldApartMax = 0.35f;

        /// <summary>
        /// V2.95 : position de l'os <paramref name="bone"/> dans la pose de liaison du premier maillage qui l'utilise (celle de ses sommets),
        /// dans l'espace de <paramref name="root"/> ; faux si aucun maillage ne le lie.
        /// </summary>
        private static bool BindPosition(SkinnedMeshRenderer[] skins, Transform bone, Transform root, out Vector3 position)
        {
            position = Vector3.zero;
            foreach (SkinnedMeshRenderer skin in skins)
            {
                Transform[] bones = skin != null && skin.sharedMesh != null ? skin.bones : null;
                Matrix4x4[] binds = bones != null ? skin.sharedMesh.bindposes : null;
                if (binds == null) continue;
                for (int i = 0; i < bones.Length && i < binds.Length; i++)
                    if (bones[i] == bone)
                    {
                        position = root.InverseTransformPoint((skin.transform.localToWorldMatrix * binds[i].inverse).MultiplyPoint3x4(Vector3.zero));
                        return true;
                    }
            }
            return false;
        }

        /// <summary>V2.94 : <paramref name="wanted"/> rendu perpendiculaire à <paramref name="axis"/> (unitaire) ; une autre direction si elles sont alignées.</summary>
        private static Vector3 Across(Vector3 axis, Vector3 wanted)
        {
            Vector3 v = wanted - axis * Vector3.Dot(wanted, axis);
            if (v.sqrMagnitude < 1e-6f) v = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right);
            return v.normalized;
        }

        /// <summary>Bois sombre et fer du bouclier de repli (essai du 1er décembre 2026).</summary>
        internal static readonly Color ShieldWood = new Color(0.33f, 0.2f, 0.11f), ShieldIron = new Color(0.38f, 0.39f, 0.42f);

        /// <summary>
        /// Sous-lot V2.11 : le modèle de l'arme <paramref name="look"/> dans la main : son grand axe (mesuré par la préparation) dressé, la tête
        /// en haut (l'épée, garde en bas), à sa longueur, tenu au quart de sa longueur ; teinté de la rareté. Faux sans modèle.
        /// </summary>
        private bool WeaponModel(WeaponLook look, ItemRarity rarity)
        {
            StyleCatalog catalog = StyleCatalog.Loaded;
            if (catalog == null) return false;
            GameObject prefab = null;
            int axis = 1, sign = 1;
            float extraYaw = 0f, scale = 1f;
            // Relecture de la PR #121 : deux haches déposées (hache et hachette de Poly Haven) : l'une ou l'autre selon la rareté portée.
            List<Wave5Look> choices = Wave5.WeaponRole(look) is Wave5Role wanted ? catalog.Looks(wanted) : new List<Wave5Look>();
            if (choices.Count > 0 && choices[(int)rarity % choices.Count] is Wave5Look w)
            {
                prefab = w.Model;
                axis = w.GripAxis;
                sign = w.GripSign;
                extraYaw = w.Yaw;
                scale = w.Scale > 0f ? w.Scale : 1f;
            }
            else if (look == WeaponLook.Hammer && catalog.Prop(StyleProp.Hammer) is PropLook hammer)
            {
                prefab = hammer.Model;
                axis = -1;   // mesuré ici
            }
            if (prefab == null) return false;
            Transform parent = _styled && _hand != null ? _hand : _body;
            // Mesurée à l'origine du monde, sans rotation (la boîte du monde est alors celle du modèle), puis tenue en main.
            var holder = new GameObject(HeroKit.WeaponHolderPrefix + "V2.11)");
            GameObject model = Object.Instantiate(prefab, holder.transform, false);
            foreach (Collider c in holder.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            if (!StyleLook.VisibleBounds(holder, out Bounds world) || world.size.sqrMagnitude < 1e-6f)
            {
                Object.Destroy(holder);
                return false;
            }
            Vector3 size = world.size;
            if (axis < 0) axis = Wave5.LongAxis(size.x, size.y, size.z);
            Vector3 along = axis == 0 ? Vector3.right : axis == 2 ? Vector3.forward : Vector3.up;
            Vector3 center = world.center;
            float length = axis == 0 ? size.x : axis == 2 ? size.z : size.y;
            // Le grand axe vers le haut du support, la tête en haut ; puis le support tenu dans la main.
            Quaternion stand = Quaternion.FromToRotation(along * (sign >= 0 ? 1f : -1f), Vector3.up);
            model.transform.localRotation = stand * Quaternion.Euler(0f, extraYaw, 0f);
            model.transform.localPosition = -(stand * center) + Vector3.up * (length * 0.25f);
            float k = (float)Wave5.WeaponLength(look) * scale / Mathf.Max(0.01f, length);
            float parentScale = _styled && _hand != null ? Mathf.Max(0.01f, _hand.lossyScale.y) : 1f;
            holder.transform.SetParent(parent, false);
            holder.transform.localScale = Vector3.one * (k / parentScale);
            holder.transform.localPosition = _styled && _hand != null ? Vector3.zero : new Vector3(0.55f, -0.35f, 0.15f);
            if (!Plain(rarity))
            {
                Color tint = Color.Lerp(Color.white, PieceColor(rarity), 0.35f);
                foreach (Renderer r in holder.GetComponentsInChildren<Renderer>())
                    foreach (Material m in Wave5View.Copies(r, holder)) if (m != null) ArenaView.ApplyColor(m, StyleLook.BaseColor(m) * tint);
            }
            _shapes.Add(holder);
            return true;
        }

        /// <summary>Sous-lot V2.11 : la demi-cape (5e vague) dans le dos, à la largeur des épaules ; faux sans elle (ou sur téléphone).</summary>
        private bool CloakModel(ItemRarity rarity)
        {
            StyleCatalog catalog = StyleCatalog.Loaded;
            Wave5Look cape = catalog != null ? catalog.Look(Wave5Role.HalfCape) : null;
            if (cape == null) return false;
            Transform parent = _styled && _back != null ? _back : _body;
            var holder = new GameObject(HeroKit.CloakHolderPrefix + "V2.11)");
            Object.Instantiate(cape.Model, holder.transform, false);
            foreach (Collider c in holder.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            if (!StyleLook.VisibleBounds(holder, out Bounds b) || b.size.x < 0.01f)
            {
                Object.Destroy(holder);
                return false;
            }
            holder.transform.SetParent(parent, false);
            float parentScale = Mathf.Max(0.01f, parent.lossyScale.y);
            float k = (float)Wave5.Entry(Wave5Role.HalfCape).Height * (cape.Scale > 0f ? cape.Scale : 1f) / Mathf.Max(b.size.x, b.size.z);
            holder.transform.localScale = Vector3.one * (k / parentScale);
            holder.transform.localRotation = Quaternion.Euler(0f, 180f + cape.Yaw, 0f);
            holder.transform.localPosition = _styled && _back != null ? new Vector3(0f, -0.1f, -0.12f) / parentScale : new Vector3(0f, 0.25f, -0.3f);
            if (!Plain(rarity))
                foreach (Renderer r in holder.GetComponentsInChildren<Renderer>())
                    foreach (Material m in Wave5View.Copies(r, holder)) if (m != null) ArenaView.ApplyColor(m, Color.Lerp(StyleLook.BaseColor(m), PieceColor(rarity), 0.45f));
            _shapes.Add(holder);
            return true;
        }

        private void Cloak(ItemRarity rarity)
        {
            if (KitCloak(rarity)) return;   // V3.15.3 : la cape du kit du héros d'abord (sur téléphone aussi, en version légère)
            if (CloakModel(rarity)) return;
            Color cloth = Plain(rarity) ? new Color(0.36f, 0.12f, 0.1f) : Color.Lerp(new Color(0.2f, 0.12f, 0.1f), PieceColor(rarity), 0.55f);
            if (_styled && _back != null)
            {
                float k = 1f / Mathf.Max(0.01f, _back.lossyScale.y);
                Shape("Cape", PrimitiveType.Cube, _back, new Vector3(0f, -0.45f, -0.16f) * k, new Vector3(-6f, 0f, 0f), new Vector3(0.5f, 1.1f, 0.03f) * k, cloth);
            }
            else Shape("Cape", PrimitiveType.Cube, _body, new Vector3(0f, -0.05f, -0.42f), new Vector3(-6f, 0f, 0f), new Vector3(0.7f, 1.3f, 0.04f), cloth);
        }

        /// <summary>
        /// V2.56.1 : la pâtisserie tenue dans la main gauche (<see cref="HeldPastries"/>), son modèle de Firmin à l'échelle réelle, centré
        /// dans la paume ; rien avec null, sans catalogue ou sans ce modèle (rien ne se refait si rien n'a changé). Sans main gauche (corps
        /// simple), devant le flanc gauche.
        /// </summary>
        public void ShowHeld(HeldPastry held)
        {
            if (held == null ? _heldShown == null : held.Equals(_heldShown)) return;
            _heldShown = held;
            if (_held != null) Object.Destroy(_held);
            _held = null;
            StyleCatalog catalog = StyleCatalog.Loaded;
            GameObject prefab = held != null && catalog != null ? catalog.LotCModel(held.Model) : null;
            if (prefab == null) return;
            var holder = new GameObject("Pâtisserie en main (V2.56.1)");
            GameObject model = Object.Instantiate(prefab, holder.transform, false);
            foreach (Collider c in holder.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            if (!StyleLook.VisibleBounds(holder, out Bounds b))
            {
                Object.Destroy(holder);
                return;
            }
            // Mesurée à l'origine du monde : le centre de ses rendus ramené sur la paume.
            model.transform.localPosition = -b.center;
            bool inHand = _styled && _leftHand != null;
            Transform parent = inHand ? _leftHand : _body;
            float parentScale = Mathf.Max(0.01f, parent.lossyScale.y);
            holder.transform.SetParent(parent, false);
            holder.transform.localScale = Vector3.one / parentScale;
            // Dans la paume (un peu au-delà de l'os du poignet), sinon devant le flanc gauche du corps simple (capsule de 2 m centrée à 1 m).
            holder.transform.localPosition = inHand ? new Vector3(0f, 0.09f, 0.03f) / parentScale : new Vector3(-0.5f, -0.05f, 0.25f);
            holder.transform.localRotation = Quaternion.identity;
            _held = holder;
        }

        /// <summary>Retire les formes ajoutées (le corps est détruit avec elles sinon).</summary>
        public void Clear()
        {
            if (_held != null) Object.Destroy(_held);
            _held = null;
            _heldShown = null;
            foreach (GameObject shape in _shapes) Object.Destroy(shape);
            _shapes.Clear();
            _shown = null;
        }
    }
}
