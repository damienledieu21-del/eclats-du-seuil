using System.Collections.Generic;
using EdS.Data.Items;
using EdS.Runtime;
using UnityEngine;

namespace EdS.Game
{
    /// <summary>
    /// V3.15.3 (décision de Damien du 10 décembre 2026 : « modèles Tripo… du héros (cape, armes) ») : le kit du héros
    /// (<see cref="HeroKit"/>, <c>Resources/Heros/&lt;nom&gt;</c>) : la cape au col, qui se lève quand le héros avance ; la masse, la hache,
    /// le marteau et l'épée dans la main droite, tenus à leur prise ; la rondache, l'écu ou le pavois sur l'avant-bras gauche. Version légère
    /// sur téléphone. Sans son modèle (dossier absent, matières pas encore posées), chaque pièce rend faux et l'habit d'avant la remplace
    /// (modèles de la 5e vague, bouclier du paladin, formes simples). Affichage seulement.
    /// </summary>
    public sealed partial class GearLook
    {
        /// <summary>
        /// Les modèles du kit déjà cherchés (null : absent ou sans matière). Vidé à chaque changement de zone avec les caches des
        /// dessous (<see cref="SpaceView.ForgetZoneModels"/>, mémoire du PC modeste, V2.63) : un modèle encore porté reste chargé, il
        /// est seulement retrouvé au prochain changement d'équipement ; un modèle préparé après coup arrive alors aussi.
        /// </summary>
        internal static readonly Dictionary<string, GameObject> KitModels = new Dictionary<string, GameObject>();

        /// <summary>L'os du cou (Mixamo « mixamorig:Neck », Quaternius « neck »), pour le col de la cape ; null sinon.</summary>
        private Transform _neck;

        /// <summary>
        /// Les pieds du corps par rapport à son origine (m, vers le haut), mesurés sur ses rendus avant toute pièce portée ; valables
        /// seulement si <see cref="_feetKnown"/> (relecture indépendante de la PR #354 : plus de valeur qui sert aussi de « inconnu »).
        /// </summary>
        private float _feet;

        /// <summary>Les rendus du corps ont pu être mesurés : sinon la cape garde l'échelle 1.</summary>
        private bool _feetKnown;

        /// <summary>Relevé une fois, à la création : os du cou et hauteur des pieds.</summary>
        private void KitBody()
        {
            foreach (Transform t in _body.GetComponentsInChildren<Transform>())
            {
                string n = t.name ?? "";
                if (_neck == null && (n.EndsWith("Neck") || n.ToLowerInvariant() == "neck")) _neck = t;
            }
            if (StyleLook.VisibleBounds(_body.gameObject, out Bounds b))
            {
                _feet = Vector3.Dot(b.min - _body.position, _body.rotation * Vector3.up);
                _feetKnown = true;
            }
        }

        /// <summary>
        /// Le modèle <paramref name="model"/> du kit pour cette machine (version légère sur téléphone, la pleine si la légère manque), ses
        /// matières posées ; null sinon. Cherché une seule fois, l'échec retenu aussi (relecture indépendante de la PR #354 : sinon
        /// chaque changement d'équipement relisait Resources et répétait l'avertissement) : un modèle préparé après coup arrive au
        /// prochain changement de zone (le cache y est vidé), comme les pièces des dessous.
        /// </summary>
        private static GameObject KitModel(string model)
        {
            if (string.IsNullOrEmpty(model)) return null;
            string key = HeroKit.ResourceFor(model, DeviceQuality.Tier);
            GameObject found;
            if (KitModels.TryGetValue(key, out found)) return found;
            GameObject loaded = Resources.Load<GameObject>(key);
            if (loaded == null && key != HeroKit.Folder + model) loaded = Resources.Load<GameObject>(HeroKit.Folder + model);
            found = SpaceView.Dressed(loaded);
            KitModels[key] = found;
            return found;
        }

        /// <summary>Une copie du modèle sous un support neuf, sans collision, teintée de la rareté (<see cref="HeroKit.RarityTint"/>).</summary>
        private GameObject KitHolder(string label, GameObject prefab, string model, ItemRarity rarity)
        {
            var holder = new GameObject(label);
            Object.Instantiate(prefab, holder.transform, false);
            foreach (Collider c in holder.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            float part = (float)HeroKit.RarityTint(model, rarity == ItemRarity.Common);
            if (part > 0f)
            {
                Color tint = Color.Lerp(Color.white, AdventureBook.RarityColor(rarity), part);
                foreach (Renderer r in holder.GetComponentsInChildren<Renderer>())
                    foreach (Material m in Wave5View.Copies(r, holder)) if (m != null) ArenaView.ApplyColor(m, StyleLook.BaseColor(m) * tint);
            }
            _shapes.Add(holder);
            return holder;
        }

        /// <summary>
        /// La masse, la hache, le marteau ou l'épée du kit dans la main droite : le modèle est à sa taille réelle, manche dressé, pivot à la prise
        /// (posé sur l'os de la main, comme les armes de la 5e vague) ; sur le flanc droit du corps simple. Faux sans modèle.
        /// </summary>
        private bool KitWeapon(WeaponLook look, ItemRarity rarity)
        {
            string name = HeroKit.WeaponModel(look);
            GameObject prefab = KitModel(name);
            if (prefab == null) return false;
            bool inHand = _styled && _hand != null;
            Transform parent = inHand ? _hand : _body;
            GameObject holder = KitHolder(HeroKit.WeaponHolderPrefix + "V3.15.3 · " + name + ")", prefab, name, rarity);
            float parentScale = Mathf.Max(0.01f, parent.lossyScale.y);
            holder.transform.SetParent(parent, false);
            holder.transform.localScale = Vector3.one / parentScale;
            holder.transform.localRotation = Quaternion.Euler(0f, (float)HeroKit.WeaponYaw, 0f);
            var grip = HeroKit.SimpleGrip;
            holder.transform.localPosition = inHand ? Vector3.zero : new Vector3((float)grip.X, (float)grip.Y, (float)grip.Z);
            return true;
        }

        /// <summary>
        /// La cape du kit : son col (le pivot du modèle) à l'os du cou, ou au-dessus de l'os du haut du dos ; l'écart au dos est dans le
        /// modèle (<see cref="HeroKit.CloakGapAt"/>), qui s'éloigne des jambes vers l'ourlet ; tournée
        /// comme le corps (pas comme l'os, dont les axes changent d'un squelette à l'autre), à l'échelle du corps
        /// (<see cref="HeroKit.CloakScale"/>), puis enfant de l'os du dos, qu'elle suit. Sur PC elle se lève quand le héros avance
        /// (<see cref="CapeSway"/>). Sans mesure des pieds du corps, l'échelle est 1. Faux sans modèle, et pour un corps à squelette dont
        /// l'os du haut du dos n'est pas reconnu (relecture indépendante de la PR #354 : la place du corps simple, faite pour une capsule,
        /// ne lui convient pas : il garde l'habit d'avant). Le corps simple (capsule) la porte à sa place fixe.
        /// </summary>
        private bool KitCloak(ItemRarity rarity)
        {
            if (_styled && _back == null) return false;
            GameObject prefab = KitModel(HeroKit.CloakModel);
            if (prefab == null) return false;
            GameObject holder = KitHolder(HeroKit.CloakHolderPrefix + "V3.15.3)", prefab, HeroKit.CloakModel, rarity);
            if (_styled)
            {
                Vector3 up = _body.rotation * Vector3.up;
                Transform bone = _neck != null ? _neck : _back;
                float height = Vector3.Dot(bone.position - _body.position, up) - _feet;
                float k = _feetKnown ? (float)HeroKit.CloakScale(_neck != null ? height : height + HeroKit.CollarAboveBack) : 1f;
                Vector3 collar = _neck != null ? _neck.position : _back.position + up * ((float)HeroKit.CollarAboveBack * k);
                holder.transform.rotation = _body.rotation;
                holder.transform.localScale = Vector3.one * k;
                holder.transform.position = collar - _body.forward * ((float)HeroKit.CloakBack * k);
                holder.transform.SetParent(_back, true);
            }
            else
            {
                float parentScale = Mathf.Max(0.01f, _body.lossyScale.y);
                var collar = HeroKit.SimpleCollar;
                holder.transform.SetParent(_body, false);
                holder.transform.localScale = Vector3.one / parentScale;
                holder.transform.localRotation = Quaternion.identity;
                holder.transform.localPosition = new Vector3((float)collar.X, (float)collar.Y, (float)collar.Z);
            }
            if (HeroKit.CloakSways(DeviceQuality.Tier)) holder.AddComponent<CapeSway>().Begin(_body);
            return true;
        }

        /// <summary>
        /// Le bouclier du kit (rondache, écu ou pavois) : le centre de son dos (le pivot du modèle) contre l'avant-bras gauche
        /// (<see cref="HeroKit.ShieldAlong"/> de sa longueur depuis le coude), sa face vers l'extérieur du corps, à l'échelle de l'avant-bras ;
        /// enfant de l'avant-bras, il suit le bras. Au flanc gauche du corps simple. Faux sans modèle, ou pour un
        /// corps à squelette sans main gauche.
        /// </summary>
        private bool KitShield(ShieldLook look, ItemRarity rarity)
        {
            string name = HeroKit.ShieldModel(look);
            GameObject prefab = KitModel(name);
            if (prefab == null) return false;
            if (!_styled)
            {
                GameObject simple = KitHolder(HeroKit.ShieldHolderPrefix + "V3.15.3 · " + name + ")", prefab, name, rarity);
                float parentScale = Mathf.Max(0.01f, _body.lossyScale.y);
                var at = HeroKit.SimpleShield;
                simple.transform.SetParent(_body, false);
                simple.transform.localScale = Vector3.one / parentScale;
                simple.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);   // la face (+Z du modèle) vers la gauche
                simple.transform.localPosition = new Vector3((float)at.X, (float)at.Y, (float)at.Z);
                return true;
            }
            if (_leftHand == null || _leftHand.parent == null) return false;
            Transform arm = _leftHand.parent;
            Vector3 along = _leftHand.position - arm.position;
            float length = along.magnitude;
            if (length < 1e-4f) return false;
            along /= length;
            Vector3 outward = Across(along, -_body.right);
            float k = (float)HeroKit.ShieldScale(length);
            GameObject holder = KitHolder(HeroKit.ShieldHolderPrefix + "V3.15.3 · " + name + ")", prefab, name, rarity);
            holder.transform.rotation = Quaternion.LookRotation(outward, Across(outward, (_body.rotation * Vector3.up)));
            holder.transform.localScale = Vector3.one * k;
            holder.transform.position = arm.position + along * (length * (float)HeroKit.ShieldAlong) + outward * ((float)HeroKit.ShieldApartOf(name) * k);
            holder.transform.SetParent(arm, true);
            return true;
        }
    }
}
