"""V3.26.4 : ce que boucher_trous.py ajoute aux bâtiments de l'atelier, et ce que masques.py doit en savoir (aucune dépendance).

Coordonnées de texture : pixels de la couleur cuite (2 048), u vers la droite, v vers le haut. Mètres : repère de Blender (haut z, façade vers -y).
"""

# Triangles (ou quadrilatères) livrés par l'atelier avant la V3.26.4 : tout ce qui suit dans le maillage vient de boucher_trous.py. Les faces ajoutées
# reprennent une matière déjà dépliée (les masques n'en dépendent pas) ou une case de la vitrine.
LIVRES = {"auberge_vallons": 1360, "grange_vallons": 1180, "maison3_vallons": 1188, "epicerie_vallons": 1359, "moulin_vallons": 462,
          "boulangerie_firmin": 619, "mercerie_vallons": 1260, "guilde_vallons": 1336}

# Du bois (de la pierre pour la guilde) déjà cuit, sans ferrure ni lueur : (u0, v0, u1, v1), et ses mètres (le long du faîte, le long de la pente).
BOIS = {
    "auberge_vallons": ((16, 1190, 146, 1590), (6.0, 2.0), "v"),       # planches et chevrons du dessous de l'appentis
    "epicerie_vallons": ((1520, 672, 1624, 1350), (9.0, 1.5), "v"),    # dessous du toit de l'étal
    "boulangerie_firmin": ((946, 64, 1080, 590), (8.0, 2.0), "v"),     # dessous du grand toit
    "grange_vallons": ((1150, 290, 1284, 364), (2.0, 1.1), "u"),       # planches de la grande porte
    "maison3_vallons": ((14, 1443, 116, 1477), (1.4, 0.5), "u"),       # planches de la porte
    "moulin_vallons": ((832, 182, 886, 262), (0.6, 0.9), "u"),         # une planche de la porte
    "mercerie_vallons": ((80, 60, 430, 620), (6.0, 3.7), "v"),         # dessous du toit
    "guilde_vallons": ((1700, 722, 1729, 1316), (9.0, 0.5), "v"),      # le côté du soubassement
}

# Vitrines de la mercerie : leurs cases, peintes par vitrine_mercerie.py dans un vide de la couleur cuite. Une seule fenêtre pour les masques (une seule
# boutique : elles s'allument ensemble).
VITRINE = "mercerie_vallons"
CASE = (1174, 490, 1336, 810)                                          # tout ce qui est repeint
CASES = {
    "fond": (1178, 690, 1332, 806),                                    # lambris, deux étagères d'étoffes pliées
    "flanc": (1178, 566, 1238, 682),                                   # lambris sombre
    "plancher": (1246, 622, 1332, 682),                                # planches du comptoir et du plafond
    "bout": (1246, 566, 1286, 606),                                    # le bout d'un rouleau, en spirale
    "drap": (1292, 566, 1332, 614),                                    # l'étoffe pendue
    **{"tissu%d" % i: (1178 + 31 * i, 494, 1206 + 31 * i, 558) for i in range(5)},   # garance, pastel, gaude, sauge, écru
}
BAIES = ((-2.6, -1.1), (1.1, 2.6))                                     # de x à x
APPUI, LINTEAU, DEVANT, DERRIERE = 0.85, 2.2, -2.68, -1.85             # hauteurs de la baie ; dos du mur de façade et fond de la boutique
