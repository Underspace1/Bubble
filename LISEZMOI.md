# Bulle

Values, inventaire, calculateur de trade et **overlay en temps réel** pour Bubble Gum Simulator Infinity
(anciennement « BGSI Desk » ; le dossier du projet garde son nom `bgsi-desk`).

## Installer

`dist\Bulle-Setup.exe` : double-clic, choisir le dossier, Installer. Installation dans
`%LOCALAPPDATA%\Programs\Bulle` sans droits administrateur, raccourcis menu Démarrer (et Bureau en option),
entrée dans « Applications installées », option « Lancer avec Windows ». Relancer le setup met à jour sans toucher
aux données ; une ancienne installation « BGSI Desk » est reprise automatiquement (données déplacées, ancienne version retirée).
Exe non signé : si SmartScreen s'affiche, *Informations complémentaires* → *Exécuter quand même*.

Fabriquer le setup : `.\build-installeur.ps1`. Développement : `.\build.ps1` puis `bin\Bulle.exe`
(`--overlay` démarre sur l'overlay, `--fond` démarre discrètement dans la zone de notification).
Logo : œil « guetteur » remixé dont l'iris est une bulle de chewing-gum qui coule (`outils\icone.ps1` régénère `app.ico` et `web\favicon.png`).
Icônes de l'interface : [Phosphor Icons](https://phosphoricons.com) (licence MIT, `web\fonts\LICENSE-phosphor.txt`), poids Light et Fill,
utilisées par la web app et par le bandeau / mini-menu natifs.
Transitions « baveuses » : gouttes de gum qui coulent sous la barre à chaque changement de page (filtre SVG),
trait d'onglet élastique, fenêtres et mini-menu qui s'ouvrent comme de la gelée ; désactivées si Windows demande moins d'animations.

## Ce qu'il y a dedans

- **Mini-menu** : clic sur l'icône Bulle près de l'horloge → compte, chiffres clés, interrupteur de l'overlay,
  accès direct aux pages, Calibrer, Quitter.
- **Accueil** : ton compte, ta value et sa courbe, Marché de la semaine, favoris, changements récents, derniers trades.
- **Values** : grille ou liste, filtres variante / demande / rareté, fiche détaillée, étoile pour suivre un pet.
- **Marché** : hausses et baisses publiées par bgsi.io (24 h, 7 jours, 30 jours).
- **Inventaire**, **Calculateur** (ajout rapide, **Équilibrer**, **Partager** en image), **Historique**.
- **Overlay** : bandeau animé en haut de l'écran, value sur chaque case, **alerte anti-arnaque** si l'autre joueur
  retire un pet au dernier moment.
- **Paramètres** : Compte, Général (démarrage avec Windows, couleur d'accent), Overlay, Détection, Données
  (mise à jour, icônes, sauvegarde / restauration), Raccourcis, À propos.

## Compte

Paramètres → Compte : ton **pseudo Roblox** suffit, aucun mot de passe. Bulle lit tes données **publiques** sur bgsi.io
(avatar, rang, value, pets, historique de value) ou, à défaut, ton profil Roblox. « Importer mes pets » remplit
l'inventaire. Le bouton « Se connecter avec Roblox sur bgsi.io » ouvre la vraie page de connexion du site dans une
fenêtre dédiée qui garde ta session pour utiliser bgsi.io (chat, offres…) ; Bulle n'a jamais accès à cette session.

## Alertes

À chaque mise à jour des values (toutes les 12 h, ou à la demande), Bulle compare les values de ton inventaire et de
tes favoris ; s'il y a du changement, une notification Windows s'affiche et l'Accueil liste les variations.

## Raccourcis

| Raccourci | Action |
|---|---|
| Ctrl + Maj + B | afficher / masquer l'overlay (partout, même en jeu) |
| Ctrl + Maj + K | calibrer les zones de trade |
| Ctrl + Maj + P | pause du scan |
| Ctrl + Maj + S | enregistrer le trade affiché |
| 1 … 8 · / · Ctrl + K | pages · chercher dans la page · trouver un pet (dans l'app) |

## Détection

Empreintes 32×32 (couleur + silhouette) comparées à la case posée sur son fond, cadrage affiné au sous-pixel,
départage par la palette, stabilisation d'un scan à l'autre. Autotest (150 écrans synthétiques) : 98,3 % de pets
reconnus, 200/200 cases vides, ~38 ms par case. `bin\Bulle.exe --selftest data\autotest.log 150`.

## Modes de test (sans fenêtre visible)

`--sync` · `--selftest journal [n]` · `--scan-image capture.png col lignes` · `--render dossier` (bandeau, mini-menu,
alerte, chaîne complète) · `--smoke journal` · `--dev` (serveur seul + démo, adresse dans `data\dev-url.txt`).
Installeur : `Bulle-Setup.exe --silencieux --test --dossier <chemin>` et `--apercu <dossier>`.

## Données

`data\` : values.json, icones\, gabarits.bin, appris.bin, inventaire.json, historique.json, reglages.json,
compte.json, avatar.png, favoris.json, courbe.json, alertes.json, edge\ (profil de la fenêtre), erreurs.log.
Sources : bgsi.io (values, données publiques des joueurs, marché ; appels limités et mis en cache) et CDN Roblox.
