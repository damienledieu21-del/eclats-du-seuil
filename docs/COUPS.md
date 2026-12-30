# Les coups : ce qu'ils faisaient, ce qui leur manquait

Chantier 3, « les coups qui font mal », validé par Damien le 29 décembre 2026 (V3.27.0). État lu dans le code le 29 décembre 2026, avant ce
chantier. Affichage et son seulement : ni dégât, ni durée, ni portée, ni cadence, ni journal du moteur ne change.

## Ce qui existait

| Sujet | État avant la V3.27.0 | Où |
|---|---|---|
| Retours du moteur | différence des compteurs à chaque tick : « untel a perdu 12 PV », « untel a paré » | `CombatDisplay.cs` (`FeedbackTracker`) |
| Geste des adversaires | parti 0,45 s avant l'impact : l'arme touche à peu près quand le coup porte | `ArenaView.PlayAttacks` |
| Geste du héros | parti à la touche, depuis son début ; le moteur blesse au tick suivant | `StyleBody.Strike` |
| Corps frappé | animation « coup reçu » si le modèle en a une, sinon un petit sursaut, toujours le même | `StyleBody.Hurt` |
| Particules | étincelles, éclair, gouttes rouges ; un effet de pack copié puis détruit à chaque coup | `Effects.cs`, `PackEffect.cs` |
| Caméra | tremblement de sinus, seulement quand le héros reçoit | `GameFeel.cs`, `CameraRig.Shake` |
| Écran | bords rouges quand la vie est basse | `HudView` |
| Sons | un son par retour (coup, garde, parade, mort), même hauteur, même volume à 3 m et à 80 m | `EdsGame.Show`, `SoundMixer` |
| Nombres | une seule taille ; « Critique ! » à part | `Labels.cs` |
| Options | volume des effets ; aucune pour les secousses ni les éclairs | `HudView.Settings` |

## Ce qui manquait vraiment

1. **Savoir qui frappe.** Un retour disait qui perd de la vie, pas d'où vient le coup. Sans auteur, ni direction, ni recul du bon côté, ni bord
   d'écran, ni caméra dans le sens du coup. Le moteur le savait déjà (`DealtLastTick`, relevé d'observation de la V3.23) : personne ne le lisait ici.
2. **Le temps du contact.** Le nombre montait une demi-seconde avant que l'épée du héros touche. Une pause à l'impact aurait figé l'armé, pas le coup.
3. **La pause elle-même**, et la direction dans le corps, la caméra et l'écran.
4. **La matière** : un loup, une statue et un golem de cristal faisaient le même bruit et la même gerbe.
5. **La force** : un coup de 5 et un coup de 200 ne se distinguaient que par le nombre ; une garde, une parade et un coup qui passe se ressemblaient
   de loin.
6. **Les morts** : un corps sans animation de mort se couchait d'une image à l'autre.
7. **Un réglage** pour qui ne supporte ni secousse ni éclair.

Défaut trouvé en lisant : un saignement ou une brûlure déclenchait à chaque tick la gerbe, l'animation et la secousse d'un vrai coup.

## Ce que fait la V3.27.0

Chaque coup est lu dans le relevé d'observation du moteur (`CombatEngine.ImpactsLastTick` : auteur, cible, défense, critique, coup mortel), pas déduit des compteurs :
deux coups dans la même parade sont parés tous les deux (revue Codex de la PR #445).

Les règles sont dans `EdS.Runtime` (`Impacts.cs`, `ImpactRules.cs`, `ImpactMotion.cs`, `SoundSynth.Impacts.cs`), pures et testées
(`V3270CoupsTests`) ; Unity les applique (`EdsGame.Impacts.cs`, `HitReactions.cs`). Quoi regarder, réglages, coût et limites :
[UNITY.md](UNITY.md#les-coups-qui-font-mal-v3270).

| | Léger | Lourd | Critique | Coup de grâce | Gardé | Garde brisée | Parade parfaite |
|---|---|---|---|---|---|---|---|
| Pause des deux corps | 40 ms | 70 ms | 90 ms | 120 ms | 50 ms | 90 ms | 110 ms |
| Qui encaisse | la cible | la cible | la cible | la cible, puis elle tombe | la cible, à peine | la cible | **l'attaquant**, renvoyé |
| Recul montré (homme) | 5 cm | 16 cm | 16 cm | 28 cm | 5 cm | 16 cm | 16 cm |
| Éclats | peu | × 1,7, poussière | × 2,2, poussière | × 2,2, poussière | froids, vers l'attaquant | poussière si lourd | dorés, emblème |
| Champ de la caméra | – | – | -3° | -4,5° | – | – | -2,5° |
| Son | choc | choc et grave | grave plus long | grave le plus long | bouclier, sans grave | choc et bouclier | parade, grave court |

- **Lourd** : au moins 6 % de la vie du héros, 30 % de celle d'une autre cible, ou un quart de plus que les coups habituels de son auteur (contre un
  boss aux milliers de PV, c'est ce qui compte).
- **Matières** : chair, os et carapace, pierre, bois, métal, cristal, écho, d'après l'identifiant de la créature (`ImpactRules.MatterOf`).
- **« Dans le dos ! »** ne s'écrit que lorsque la garde levée du héros n'a rien pu parce que le coup venait de derrière. Frapper une bête dans le dos ne
  donne aucun avantage dans le moteur : l'écrire serait faux.
