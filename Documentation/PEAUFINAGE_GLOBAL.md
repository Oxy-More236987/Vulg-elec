# Peaufinage global de Vulg’Elec

Branche `Pofinage-Global` issue de `origin/feature/tutoriel-brancher-telephone` à `be68aeb`. Unity 6000.3.27f2 sous Windows, XRI 3.5.1, OpenXR 1.17.1, URP 17.3.0. Les essais Unity ont été pilotés par MCP. La copie de travail initiale contenait six entrées sur le charbon déjà présentes dans la branche source. Sauvegarde conservée dans le stash « Sauvegarde voix avant Pofinage ».

## Tutoriel

Dans `Assets/VulgElec/Tutoriel/Scenes/Tutoriel_BrancherTelephone.unity`, sélectionner `Tutoriel_BrancherTelephone`.

- **TutorielBranchement** laisse d’abord chercher le câble. Observation, pulsation, flèche et rappel règlent les déclenchements en secondes (5, 9, 14 et 21 par défaut). Le délai vocal court à partir de la fin de la parole. La limite de regard (32 s) permet de poursuivre si le détecteur des manettes ou du câble est absent. Le repère et le liseré cessent à la sortie de l’étape. La sélection des prises vérifie la pièce et le port de l’étape en plus des filtres XRI.
- **ClignotementBouton** sur les contrôleurs module continûment la teinte et l’émission. Période, plancher, couleur et nombre de succès règlent le guidage. Le score de saisie est partagé entre les deux mains. Chaque connexion le fait progresser, un mauvais bouton ou un lâcher manqué le réduit. Le joystick et l’index conservent leurs déclenchements spécifiques.
- **LisereSaisissable** conserve la passe Fresnel du projet. Les intensités de repos, de survol et de prise, la vitesse et la couleur bloquée règlent la surbrillance. Une aide temporaire peut relever le minimum du câble. Le matériau partagé reste intact.
- **SignauxTutoriel**, nouveau composant, utilise le maillage de l’écran du téléphone et le matériau du repère. Niveau règle la fraction rouge fixe. Période et réaction règlent la pulsation et la brève accentuation au branchement. La croix signale le défaut de courant. Aucun état de charge positive dans ce scénario. Le cercle de destination utilise rayon et épaisseur en mètres, trois couleurs et une durée de disparition. L’état indisponible correspond à une ancre inactive. L’arrivée utilise la confirmation du tutoriel, sans mouvement de caméra ajouté.
- Le constructeur `TutorialVRBuilder` appelle déjà `TutorielTelephoneSetup.Appliquer`. Celui-ci appelle désormais `ConfigurerSignaux` qui relie l’écran, l’ancre, les liserés, le matériau, les étiquettes et l’adoucissement de prise. Garder les points d’attache de branchement et la prise dynamique existante du bloc et du téléphone.

## Interactions et transitions

- **RopeEndSnap** sur les embouts et les objets du tutoriel. Le volume de capture et les filtres XRI déterminent l’acceptation. Durée d’insertion, distance douce, angle doux et courbe d’attraction règlent la correction après acceptation. Distance et angle modulent la durée, sans élargir le volume. La pose compense le décalage de l’attache. La contrainte de suivi reprend à la fin. Le verrouillage logique attend la pose finale. **RopeGrabOrder** n’interrompt plus une insertion en cours. **SocketObjectFilter** expose la fiche attendue à son porteur.
- Délai de capture, durée de retour, hauteur d’arc et courbe règlent le retour vers la pose locale initiale. La reprise annule la coroutine. Le téléphone tient compte de la connexion même après libération du socket par XRI.
- **RetourInteraction** est une classe sérialisée dans `RopeEndSnap` et `SourceToken`. Volume, fréquence en Hz, durée sonore, délai entre refus, vibration et durée d’impulsion sont réglables. Zéro coupe le volume ou la vibration. Les champs Clic, Validation, Refus acceptent des clips personnalisés. À défaut le composant synthétise des sons mono à 24 kHz à la première utilisation et les conserve par objet. Le son est spatialisé. L’impulsion vise uniquement la main mémorisée si le périphérique accepte les impulsions. Pour le téléphone le porteur produit le retour unique.
- **SceneTransitionManager** pilote les deux images existantes du BlinkCanvas par code. Fermeture, ouverture, pause, couleur et courbe sont réglables. Chargement asynchrone unique, temps non affecté par la pause et repli sans volet. **TransitionScene** garde son chargement direct si le gestionnaire est absent. Le fondu visuel ne bloque pas à lui seul tous les contrôleurs XR.

## Maquette

Dans `Assets/VulgElec/Phase1/Scenes/Phase1_MixEnergetique.unity`, chercher les composants par nom dans la hiérarchie. Les règles du calcul énergétique, les profils et les axes des rotors sont inchangés.

- **Phase1World** utilise les puissances de l’échantillon courant. Le maximum éolien est calculé à l’initialisation. Accélération et freinage sont les temps pour parcourir toute la plage de vitesse. Arrêt hors simulation. L’émission solaire suit la production avec extinction nocturne. Transition ciel adoucit la couverture et l’éclairement. Le crépuscule tient compte du passage à la nuit.
- **NiveauRiviere** et `MaquetteWater.shader` séparent la réserve et le débit. Le contraste amplifie la baisse en amont. La couleur tend vers celle des eaux peu profondes avec la vidange. Rétrécissement et transparence restent ceux du shader existant. Durée débit lisse l’écume selon la puissance hydraulique divisée par le maximum. Le courant de fond subsiste. Lisser remplissage adoucit la remise à zéro visuelle. La simulation retrouve sa réserve immédiatement.
- **CityLights** conserve le tri par distance et les délais entre quartiers. Une seule extinction par zone remplace les flashs. C’est une représentation pédagogique de la coupure. **Phase1Ambiance** adoucit le voile de nuit, la coupure et le retour. Le grésillement de la lampe est optionnel. **VentMaquette** ajoute une ondulation aux filets d’air existants, désactivable par amplitude zéro. Les arbres forment quatre maillages statiques. Aucun véhicule ajouté.
- **SourceSocket** distingue les socles incompatibles et fait pulser la cible. Les fantômes, le lien et l’onde de placement existants complètent la couleur. **SourceToken** règle la prise, l’attente supplémentaire de retour et la courbe de glissement. **Phase1Director** déclenche le refus et signale les incompatibilités. Les références au charbon étaient vides dans la scène. L’outil `Phase1SceneBuilder.BrancherUsineCharbon` a relié l’usine au dernier socle, hors des quatre essais.

## Textes et voix

Modifier `Assets/VulgElec/Tutoriel/TEXTES_TUTORIEL.txt` ou `Assets/VulgElec/Phase1/TEXTES_PHASE1.txt`. L’importateur `TextesDuJeu` alimente les assets de l’étape concernée. Le manifeste de phase 1 a été exporté par `Phase1VoixAlex`. Les surplus sont enregistrés, seul le déficit provoque la coupure simulée. La production du charbon est ajustable mais certains mix suffisent sans lui. Aucun appel de synthèse payant. Ne pas marquer les anciens fichiers comme actualisés avant écoute des nouvelles prises.

- Tutoriel, prévoir les fichiers Tuto pour `regarderManettes`, `echecBloc`, `deplacerCable`, `reussiteCable`, `echecCable`, `teleportation`, `aideGachette`. Vérifier aussi les autres champs sans clip dans l’asset. Le manifeste de phase 1 ne génère pas les voix du tutoriel.
- Phase 1, régénérer `leconEquilibre`, `explicationsCharbon_0`, `explicationsCharbon_1`, `guidePrendre_0`, `guideTourner_2`. Les anciennes explications 2 à 4 ne sont plus jouées. Les empreintes de génération restent celles des enregistrements existants dans etat.json.

## Vérifications du 17 décembre 2026

| Exécution Unity MCP | Résultat et périmètre |
| --- | --- |
| Edit Mode | 28/28, dont les quinze mix de référence, l’ordre, les surplus, les causes de déficit, le langage et le nouveau contrôle réserve, turbinage et nuit |
| Play Mode, MontageEtRetour | Réussi. Scène tutoriel chargée avec le prefab XR Device Simulator en éditeur. Délai de secours raccourci. Retour lancé par coroutine, sélection manuelle XRI gauche et droite pendant le retour, refus d’un mauvais port via le gestionnaire, trois sélections de prise commandées par code, contrôle des contacts à 5 mm et présence de la jauge et de la croix |
| Play Mode, ProductionEtReserve | Réussi. Injection d’un échantillon de production, démarrage puis arrêt du rotor, vidange et remplissage visuels, débit remis à zéro |
| Play Mode, QuatreEssaisEtConclusion | Réussi. Profil cloné et accéléré, répliques passées, sources amenées par code, refus incompatible, double pose refusée et bouton actionné par sa méthode. Coupure N à J1 midi, NH à J2 18 h 05, succès NHS et NHSE avec 165 puis 299 en réserve. Charbon posé ensuite et chargement de TestWireWithDecor |
| Play Mode, RaccordementEtRelance | Réussi. Deux chargements de TestWireWithDecor avec sélection XRI d’une prise compatible, verrouillage, contrôle de désactivation et ResetEnd |
| Parcours MCP complémentaire | Progression du tutoriel jusqu’à Phase1_MixEnergetique. Deux sélections imposées via XRI et rapprochement du téléphone par script. Erreur de position observée inférieure à 0,002 mm sur les trois contacts. Arrivée simulée par substitution temporaire de la référence de tête et appel de QuandTeleporte en jeu |
| Inspection Editor | Aucun script manquant sur les trois scènes, CableXR, Cable_Tutoriel_Rigide et PH_Telephone. Deux références non nulles dans chacun des sept tableaux des manettes. Références principales du tutoriel vérifiées. ShaderUtil ne signale pas d’erreur pour MaquetteWater sur le poste |
| Git | Diff contrôlé. Pas de Library, Temp, Logs, UserSettings ni modification de ProjectSettings publiée. Les commits utilisent Codex <codex@localhost> en l’absence d’identité Git locale configurée |

### Incidents et corrections

- L’éditeur était fermé. Lancement de la bonne version et reconnexion MCP. Une expiration MCP au rechargement du domaine a nécessité une nouvelle demande. Les deux avertissements C# initiaux étaient liés à la coroutine de LaunchButton et à la comparaison de SocketObjectFilter. Correction des appels résiduels après renommage et fusion des deux méthodes de nettoyage de RopeEndSnap. Compilation finale réussie.
- Lors des premiers tests, CanSelect appelé sur le type concret ignorait les filtres. Le test utilise désormais XRInteractionManager.IsSelectPossible. Le parcours des quatre essais a révélé l’absence des références charbon. Après raccordement, le test attend également le chargement effectif de la scène suivante. Le test de phase 2 a été rejoué isolément puis dans la suite entière.
- Avertissements vus dans la console concernant l’import de OpenXR Package Settings, la connexion WebSocket MCP, le suivi des yeux et des mains sans appareil et un éclairage précalculé LightingData incompatible. Pas de nouvelle cuisson de lumière ni de changement des réglages XR. Le coût de l’éditeur lors des rechargements ne mesure pas celui d’une Quest.

### À vérifier sur le matériel et limites

- Rejouer sans raccourci les neuf étapes de chaque main, notamment le regard réel, le mauvais bouton, la visée à distance, la course du joystick, la reprise en mouvement et la téléportation sur cible valide et invalide. Les appels programmatiques ne reproduisent pas les gestes. Pas de réglage asymétrique de poignet ajouté.
- Contrôler la lisibilité du téléphone, de l’eau, de la nuit, des symboles, des liserés et des fondus dans les deux yeux. Vérifier la synchro des sons, la latence et l’unicité des impulsions avec des contrôleurs physiques. L’aide d’insertion intervient après capture XRI et ne tire pas sur la main avant le lâcher.
- Effectuer le parcours physique complet de phase 2, la pause système, la reprise du suivi, les redémarrages en casque et les transitions en série. Vérifier les performances CPU/GPU et la mémoire sur un build Android Quest. Ni build Android, ni profilage casque, ni reconstruction intégrale des scènes effectués.
- Les effets de météo existants pour nuages et pluie restent en place. L’animation de fond se limite au vent. La validation automatique porte sur les états et les références, sans appréciation visuelle ou sonore en casque.

## Fichiers de production et de test

Les chemins suivants sont relatifs à la racine du dépôt. Les métadonnées Unity des nouveaux fichiers sont conservées.

### Créés

- `Assets/VulgElec/Tests/PlayMode/ParcoursVRTests.cs`
- `Assets/VulgElec/Tests/PlayMode/VulgElec.PlayMode.Tests.asmdef`
- `Assets/VulgElec/Commun/Scripts/Interactions/RetourInteraction.cs`
- `Assets/VulgElec/Tutoriel/Scripts/SignauxTutoriel.cs`

### Modifiés

- `Assets/VulgElec/Tutoriel/TEXTES_TUTORIEL.txt`
- `Assets/VulgElec/Phase1/TEXTES_PHASE1.txt`
- `Assets/GogoGaga/OptimizedRopesAndCables/Script/RopeEndSnap.cs`
- `Assets/GogoGaga/OptimizedRopesAndCables/Script/RopeGrabOrder.cs`
- `Assets/VulgElec/Phase1/Maquette/Shaders/MaquetteWater.shader`
- `Assets/VulgElec/Commun/Chambre/Scripts/LisereSaisissable.cs`
- `Assets/VulgElec/Phase1/Reglages/Phase1_Repliques.asset`
- `Assets/VulgElec/Commun/Prefabs/CableXR.prefab`
- `Assets/VulgElec/Phase1/Scenes/Phase1_MixEnergetique.unity`
- `Assets/VulgElec/Tutoriel/Scenes/Tutoriel_BrancherTelephone.unity`
- `Assets/VulgElec/Commun/Editor/TextesDuJeu.cs`
- `Assets/VulgElec/Phase1/Scripts/Runtime/CityLights.cs`
- `Assets/VulgElec/Phase1/Scripts/Runtime/LaunchButton.cs`
- `Assets/VulgElec/Phase1/Scripts/Runtime/NiveauRiviere.cs`
- `Assets/VulgElec/Phase1/Scripts/Runtime/Phase1Ambiance.cs`
- `Assets/VulgElec/Phase1/Scripts/Runtime/Phase1Director.cs`
- `Assets/VulgElec/Phase1/Scripts/Runtime/Phase1World.cs`
- `Assets/VulgElec/Phase1/Scripts/Runtime/SourceSocket.cs`
- `Assets/VulgElec/Phase1/Scripts/Runtime/SourceToken.cs`
- `Assets/VulgElec/Phase1/Scripts/Runtime/VentMaquette.cs`
- `Assets/VulgElec/Tests/Editor/Phase1SimulationTests.cs`
- `Assets/VulgElec/Commun/Scripts/Transitions/SceneTransitionManager.cs`
- `Assets/VulgElec/Commun/Scripts/Interactions/SocketObjectFilter.cs`
- `Assets/VulgElec/Tutoriel/Scripts/AideManette.cs`
- `Assets/VulgElec/Tutoriel/Scripts/ClignotementBouton.cs`
- `Assets/VulgElec/Tutoriel/Scripts/Editor/TutorielTelephoneSetup.cs`
- `Assets/VulgElec/Tutoriel/Scripts/TutorielBranchement.cs`
- `Assets/VulgElec/Tutoriel/Tutoriel_Textes.asset`
- `Tools/VoixAlex/repliques.json`
