# Village ouvert — direction artistique du 30 septembre 2026

La demande actuelle remplace l'enceinte et les coques ouvertes par un village dans l'esprit de Moonlighter : silhouettes de toits, couleurs chaudes, petites zones de vie, prairie et chemins de terre. La suppression des murailles est explicite.

## Sources et intégration

- Référence visuelle : [Moonlighter, Digital Sun](https://digitalsungames.com/games/moonlighter/) et [captures du jeu](https://store.steampowered.com/app/606150/Moonlighter/).
- Quatre illustrations originales générées avec l'outil intégré ImageGen, sans extraction d'assets du jeu de référence.
- Fichiers : `Assets/Art/Village/Textures/{echoppe,maison,atelier,erable}.png`.
- Import en Point, sans compression ni mipmaps ; textures de bâtiments réduites à 256 px par Unity, érable à 128 px. Les PNG sources restent intacts.
- Bâtiments découpés avec Sprite Editor en modules indépendants, regroupés par SortingGroup. Les silhouettes sont complètes, les intérieurs ne sont pas jouables dans cette passe.
- `VillageOuvert` construit 9 bâtiments, la place, les sentiers, les ombres et la végétation. `PoserLeVillage` conserve les menus existants.
- Aucun changement du tutoriel, des packages ou des Build Settings.
- Sauvegarde de la version précédente : `Tools/sauvegarde-village-ouvert/`.

## Validation de la scène

Compilation Unity réussie ; contrôle Play sans erreur ni avertissement. Neuf seuils accessibles avec un rayon de collision de 0,28. Aucun objet d'enceinte ni script manquant. Reconstruction répétée stable (915 transforms), Annuler/Rétablir validés. Les quatre maillages du terrain totalisent 7 520 sommets après fusion des bandes. Aucun build WebGL effectué ; les habitants sont uniquement visuels et les maisons ne disposent pas d'intérieur jouable.

Les captures finales sont `Tools/vues/village_ouvert_ensemble.png` et `Tools/vues/village_ouvert_place.png`. La scène est enregistrée dans `Assets/Scenes/Village.unity`.

## Prompts exacts

### Merchant

Use case: stylized-concept. Asset type: a single production pixel-art building sprite for a top-down 2D action RPG, transparent background.
Create an ORIGINAL cozy medieval merchant house inspired by the polished pixel-art direction of Moonlighter (2018). Warm welcoming rural fantasy, beautiful crafted pixel clusters and clean limited palette. Orthographic three-quarter top-down FRONT view, south-facing entrance, front wall horizontal across image; no isometric diamond perspective. Complete building viewed slightly from above so a large pitched roof and the front facade are visible. A broad cottage with a deep slate teal blue shingled roof, one modest dormer, cream plaster, dark warm timber framing, a rich wooden door in the front center, two glowing honey windows, a burgundy canvas awning shading a small shop counter on the right with tiny goods. Small stone doorstep centered below the door, 2 side planters, chimney. Roof has satisfying silhouette with clear readable chunky shingles, highlights upper left, cool violet shadow under eaves. Building mostly symmetrical but charming details asymmetrical. Floor footprint about 6 tiles wide x 3 tiles deep, artwork about 7 tiles wide x 6 tiles tall. Crisp pixel art designed as if 192x160 source pixels, enlarged with NEAREST NEIGHBOR only, NOT painted, NO antialiasing, NO smooth gradients, no noisy microtexture. Object centered with 6% clear transparent margin on all sides. Background genuinely transparent, NO ground plane, NO scenery, NO cast shadow extending beyond the building, NO characters, NO labels, NO text, NO logo, NO watermark. ONE complete isolated building only.

### Cottage

Use case: stylized-concept. Production asset: ONE isolated cottage sprite for a top-down 2D pixel-art RPG in the visual spirit of Moonlighter 2018. ORIGINAL cozy medieval small stone-and-plaster cottage, complete front facade and large pitched roof seen from above, south-facing centered door, front wall horizontal, orthographic three-quarter TOP DOWN, NOT isometric. Low compact 1-story building, broad red-orange terracotta shingled roof, asymmetrical small stone chimney on the right, cream pale ochre walls, warm timber support beams, two small honey lit shuttered windows, a deep dark brown central door, short stone doorstep, modest ivy on one corner. Charming handcrafted readable silhouette, rich but tightly limited warm palette, violet-blue shaded eaves, upper-left sunlight. Art drawn as a strict 144x144 pixel sprite enlarged using nearest neighbor, chunky clean pixel clusters, sharp stair-step edges, no antialiasing, no smooth gradient, no tiny photographic details. Building occupies 88% of square canvas, transparent 6% margin all sides. GENUINELY transparent background. NO ground, NO landscape, NO characters, NO UI, NO text, NO labels, NO drop shadow outside base. No barrels or accessories outside cottage. One building only.

### Atelier

Use case: stylized-concept. Production sprite, ONE cozy small medieval herbalist atelier for a 2D pixel art action RPG in the spirit of Moonlighter 2018. Original building. Orthographic top-down front view, see much of the roof and the south-facing front wall, horizontal facade, no isometric perspective. Low broad rustic workshop, deep muted aubergine-purple shingled pitched roof, curved gable on LEFT, weathered warm timber wall frame and cream plaster, green canvas awning on right over little workbench with terracotta pots and herb bundles, centered wooden front door with stone doorstep, a hanging simple leaf-shaped sign without text, tiny amber lit windows. Roof is complete, no cutaway. Rich readable large pixel clusters, cozy handmade silhouette, sunlight upper left, cool violet shadows under eaves. Match a 192x160 pixel source enlarged with nearest-neighbor: chunky precise pixel art, no painterly brushwork, no antialias, no smooth gradient, no photoreal detail. Whole building centered with 7% transparent margin, no cropped edges. Real transparent background, no scenery, no ground plane, no people, no words, no logo, no UI. Only the building with its attached small bench and pots.

### Tree

Use case: stylized-concept. Production game sprite, ONE deciduous autumn tree for a polished top-down 2D pixel-art RPG village in the spirit of Moonlighter. Original sprite. Orthographic three-quarter TOP DOWN front view. Large round but irregular maple canopy in warm amber gold, burnt orange and a few olive shadows. Clearly grouped lobes of foliage with chunky pixel clusters, directional sunlight upper left, deep burgundy and cool plum shaded leaves on the lower right, stout curved reddish brown trunk visible under crown, simple 2 root flares. Attractive dense silhouette, detailed enough to feel handcrafted but no noisy individual leaf dots. Consistent 96x112 pixel source look scaled with NEAREST NEIGHBOR, limited palette, crisp stair-step edges, absolutely no antialias, no smooth gradients, no painting. Whole tree including roots centered with a 7% transparent margin, real transparent background. No ground patch, no grass, no scenery, no other objects, no text, no people, no UI, no cast shadow on ground. ONE isolated complete tree only.

