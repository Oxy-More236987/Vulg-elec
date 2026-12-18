<h1 align="center">⚡ Vulg’Elec</h1>

<p align="center"><strong>Découvrir l’électricité en réalité virtuelle</strong></p>

<p align="center">
  <img src="https://img.shields.io/badge/Unity-6.3%20LTS-191919?style=for-the-badge&amp;logo=unity" alt="Unity 6.3 LTS">
  <img src="https://img.shields.io/badge/C%23-68217A?style=for-the-badge" alt="C#">
  <img src="https://img.shields.io/badge/Cible%20VR-Meta%20Quest%202-0052CC?style=for-the-badge" alt="Cible VR Meta Quest 2">
</p>

---

Tu commences par brancher un téléphone. Puis tu prends les commandes d’une maquette pour alimenter une ville, avant de suivre le réseau électrique jusqu’à une maison.

## Le parcours

| Étape | Ce que tu fais |
| --- | --- |
| [Tutoriel](Assets/VulgElec/Tutoriel/Scenes/Tutoriel_BrancherTelephone.unity) | Apprends à saisir un objet, à brancher un câble et à te déplacer en VR. |
| [Phase 1 · Mix énergétique](Assets/VulgElec/Phase1/Scenes/Phase1_MixEnergetique.unity) | Compose un mix électrique et observe si la production suit la demande au fil de la journée. |
| [Phase 2 · Réseau électrique](Assets/VulgElec/Phase2/Scenes/Phase2_ParcoursReseau.unity) | Raccorde les postes du réseau en suivant le trajet de l’électricité jusqu’à la maison. |

## Lancer le jeu

1. Ajoute le dossier du projet depuis Unity Hub et ouvre-le avec **Unity 6000.3.27f2**.
2. Ouvre la [scène du tutoriel](Assets/VulgElec/Tutoriel/Scenes/Tutoriel_BrancherTelephone.unity) et clique sur **Play** pour démarrer le parcours.

Pour générer le build PC, ouvre **Vulg'elec → Build et diagnostic → Générer un build Windows**. L’exécutable est créé dans `Builds/Windows`.

## Modifier le projet

Les trois étapes sont dans [`Assets/VulgElec`](Assets/VulgElec). Chaque étape a sa scène et ses ressources. [`Commun`](Assets/VulgElec/Commun) regroupe les transitions, la narration et les interactions partagées. Les [scènes de diagnostic](Assets/VulgElec/Tests/Scenes) s’ouvrent dans Unity. Les suites Edit Mode et Play Mode se lancent depuis le Test Runner.

<details>
<summary>Réglages et outils Unity</summary>

- **Tutoriel** — règle les aides et leurs délais sur `TutorielBranchement`. Les répliques sont dans [les textes du tutoriel](Assets/VulgElec/Tutoriel/TEXTES_TUTORIEL.txt).
- **Phase 1** — règle les sources et les socles dans la scène, l’équilibre de la simulation dans [Phase1_Equilibrage](Assets/VulgElec/Phase1/Reglages/Phase1_Equilibrage.asset) et le dialogue dans [les textes de la phase 1](Assets/VulgElec/Phase1/TEXTES_PHASE1.txt).
- **Phase 2** — règle l’ordre des postes sur `ParcoursReseau`, les ancres et les câbles sur chaque `PosteRaccordement`, les dialogues dans [Parcours_Repliques](Assets/VulgElec/Phase2/Parcours_Repliques.asset).
- **Transitions** — règle la destination sur `TransitionScene` et le fondu sur le prefab [TransitionsScenes](Assets/VulgElec/Commun/Prefabs/TransitionsScenes.prefab).

Le menu **Vulg'elec** regroupe les outils de texte, de voix et de reconstruction. Pour ajuster les scènes en place, passe par l’Inspector. Le constructeur du tutoriel réutilise la chambre et le rig de phase 1. Les anciennes scènes sont dans les [archives](Assets/VulgElec/Tests/Archives).

</details>

## Validation

Le build Windows a été généré avec zéro erreur et les **35 tests Unity** sont passés. La validation Android sur Meta Quest 2 reste à faire, avec un objectif de **72 images rendues par seconde**.

<details>
<summary>Refaire les mesures sur Quest 2</summary>

1. Installe l’APK sur le casque et lance-le une première fois. Note le commit, la version du casque, la taille de l’APK et les réglages. Utilise le même casque et vérifie que l’écran est à 72 Hz pour chaque comparaison.
2. Enregistre le parcours avec OVR Metrics Tool. Branche le téléphone, manipule les sources avec le tableau dans le champ de vision, puis enchaîne les raccordements avec les câbles et le guidage actifs. Vérifie la lisibilité à distance de jeu, le confort et les deux transitions. Rejoue au moins 20 minutes le passage le plus coûteux pour observer la chauffe.
3. Compare les FPS de l’application, les images répétées, l’état d’Application SpaceWarp si disponible, la mémoire autour des transitions et les temps CPU et GPU. Relève les pics et le 95e percentile par étape. Le budget est de **13,9 ms** par image à 72 Hz.
4. Si un passage dépasse le budget, isole-le avec le Profiler Unity sur un Development Build, puis refais la mesure finale sur l’APK destiné au casque.

Outils de mesure — [OVR Metrics Tool](https://developers.meta.com/vr/documentation/unity/ts-ovrstats/) et [Profiler Unity](https://docs.unity.com/en-us/engine/6000.3/manual/analysis/profiler/profiling-applications).

</details>
