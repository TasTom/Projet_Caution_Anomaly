# Contexte Unity — 30 septembre 2026

<!-- unity-onboarding:generated:start -->
- Projet : `C:/Users/tomta/Desktop/projet_git/Projet_Caution_Anomaly`.
- Révision de base : `20ce23b`. Nombreuses modifications locales préexistantes conservées.
- Unity **6000.6.0f1**, pipeline **Built-in** confirmé dans l'éditeur (`currentRenderPipeline == null`). Cible WebGL documentée dans `CLAUDE.md`.
- Input System 1.20 installé, ancien Input Manager encore actif (avertissement Unity). Ne pas confondre installation et migration terminée.
- Pipeline Unity 0.7.0-exp.1 connecté via CLI ; console, compilation, eval et mode Play disponibles. L'accès au processus local demande de sortir du sandbox.
- Code de jeu dans `Assets/Scripts`, outils dans `Assets/Editor`, scènes dans `Assets/Scenes`. Architecture MonoBehaviour, singletons et références Inspector ; pas d'assembly personnalisé identifié dans le code principal.
- Démarrage configuré : Menu puis Tuto. Village est une scène de construction séparée, pas encore reliée au parcours jouable ni activée dans les Build Settings.
- Le générateur `PoserLeVillage` délègue à `VillageOuvert` et travaille exclusivement sur `Assets/Scenes/Village.unity`, hors Play. Sorties regroupées sous `Grid/Village_Construction` ; reconstruction Undo.
- Direction artistique mise à jour à la demande de l'auteur : village ouvert sans murailles, inspiration Moonlighter. Ne pas réintroduire d'enceinte.
- Neuf bâtiments aux toits complets, composés de sous-sprites éditables ; seuils accessibles, intérieurs non jouables. Chemins de terre et place pavée en maillages, palette et détails pixel via `VillageSol.shader`. Quatre images originales sous `Assets/Art/Village/Textures` ; prompts dans `VillageDirectionArtistique.md`.
- Langue française, assets existants réutilisés. Aucun YAML Unity édité directement. Conserver les GUID et les changements antérieurs.
- Validation : compilation réelle dans Unity, captures via `CaptureVues`, contrôle `PoserLeVillage.Verifier()` (absence de murailles, parcours physique de rayon 0,28 vers les seuils, bâtiments et scripts absents). Test Framework installé ; pas de suite de tests principale identifiée.
- Références inspectées : `CLAUDE.md`, `CHANTIER_TILEMAP.md`, `Packages/manifest.json`, `ProjectSettings/ProjectVersion.txt`, `ProjectSettings/EditorBuildSettings.asset`, `PoserLeVillage.cs`, `BatirUneMaison.cs`, `PoseDesBords.cs`, `CaptureVues.cs`, `TuileTrieeParY.cs`.
- Limites : le village ne contient pas encore de joueur ; cinq personnages de décor sont présents sans dialogue ni IA. L'accès aux portes est testé avec les colliders, pas par une partie complète. Aucun build WebGL effectué.
<!-- unity-onboarding:generated:end -->
