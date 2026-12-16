# Archive — scripts de génération qui ne sont plus utilisés

Ces scripts ne sont **plus exécutés**. Ils sont conservés pour la trace : le raisonnement
qu'ils portent a servi à décider, et ce raisonnement vaut plus que le code.

## `fabriquer_mur_interieur.py`

Fabriquait les tuiles `mur3d_int_*` — le **rang intérieur** du mur.

### Ce qu'il cherchait à obtenir

Le mur d'une cellule de large n'a pas d'épaisseur : sur une façade, on ne voit qu'une
bande de couronnement, qui se confond avec le pavé. Le script devait donc ajouter une
**seconde rangée** de tuiles pour que le mur ait deux cellules de large et que ses
quatre côtés se lisent pareil.

### Pourquoi c'est impossible ici — et c'est géométrique, pas un réglage

Deux raisons, mesurées :

1. **La tuile intérieure était posée à côté du mur, pas dessous.** Elle occupait la case
   voisine *vers le centre du camp*. Or elle fait 2 unités de haut quand le mur en
   fait 3 : son sommet arrive donc toujours **une unité sous** celui du mur. Elle
   n'ajoute jamais d'épaisseur — elle ne fait que repeindre par-dessus.

2. **Elle remplaçait le couronnement.** La pièce intérieure ne porte qu'une *face*
   verticale ; le couronnement, lui, est une *surface horizontale*. Sur une façade qui
   court nord-sud, chaque cellule a un mur au sud : les 12 cellules du mur est de
   `x=84` ont donc toutes reçu la pièce intérieure, et leur dessus a été remplacé par
   une face. Résultat : une bande sombre et uniforme qui remontait à travers le camp,
   sans dessus visible — exactement l'inverse de l'effet visé.

### Ce qu'il faudrait pour un vrai mur épais

Deux cellules **d'empreinte**, pas une tuile posée à côté : dilater l'enceinte vers
l'intérieur, garder `mur3d_couvert` sur la rangée nord, et refaire la collision, le sol
du camp et la place des props. Le mur passerait alors de 3 à 4 unités de haut
(face 2 + couronnement 2).

**Décision de l'auteur, 2026-09-27 : mur d'une cellule.** Les tuiles `mur3d_int_*` et
`InstallerLeMur3D` ont été repris en conséquence.
