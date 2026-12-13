<p align="center">
  <img src="docs/logo.png" width="128" alt="Logo de Bulle">
</p>

<h1 align="center">Bulle</h1>

<p align="center">
  <b>Values, inventaire et overlay de trade en temps réel pour <i>Bubble Gum Simulator Infinity</i>.</b><br>
  Bulle regarde ta fenêtre de trade, reconnaît les pets et te dit tout de suite si le trade vaut le coup.
</p>

<p align="center">
  <a href="../../releases/latest"><img src="https://img.shields.io/badge/télécharger-v1.2.0-ff5fa2?style=for-the-badge" alt="Télécharger"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-4f96ff?style=for-the-badge" alt="Windows 10 et 11">
  <img src="https://img.shields.io/badge/licence-MIT-5cd69a?style=for-the-badge" alt="Licence MIT">
</p>

<p align="center">
  <img src="docs/overlay-en-jeu.png" width="860" alt="L'overlay de Bulle posé sur une fenêtre de trade">
</p>

---

## Sommaire

- [Ce que fait Bulle](#ce-que-fait-bulle)
- [Aperçu](#aperçu)
- [Installation](#installation)
- [Premiers pas](#premiers-pas)
- [Raccourcis](#raccourcis)
- [Comment marche la détection](#comment-marche-la-détection)
- [Confidentialité](#confidentialité)
- [Compiler soi-même](#compiler-soi-même)
- [Crédits et avertissement](#crédits-et-avertissement)

## Ce que fait Bulle

| | |
|---|---|
| **Overlay de trade** | Un bandeau animé en haut de l'écran : ce que tu donnes, ce que tu reçois, l'écart, le verdict (gagnant, équitable, perdant) et la demande. La value s'affiche aussi sur chaque case en jeu. |
| **Détection d'images** | Bulle reconnaît les pets dans la fenêtre de trade à partir des vraies icônes du jeu, y compris Shiny et Mythic. Tu corriges d'un clic, et la correction est retenue. |
| **Anti-arnaque** | Si l'autre joueur retire ou remplace un pet au dernier moment, le bandeau passe à l'orange avec un son d'alerte. |
| **Values** | Toutes les values publiées par [bgsi.io](https://bgsi.io), en grille ou en liste : filtres par variante, demande et rareté, tendance, fiche détaillée par pet. |
| **Demande** | Note sur 5, niveau (faible à très forte), taux en %. Le calculateur te prévient si tu reçois des pets moins demandés. |
| **Calculateur** | Ajout rapide au clavier, **Équilibrer** (propose de quoi rendre le trade équitable) et **Partager** (image du trade copiée, prête pour Discord). |
| **Ton compte** | Lie ton pseudo Roblox, sans mot de passe : avatar, rang, value, pets importables dans l'inventaire et courbe de ta value. |
| **Marché** | Les hausses et baisses récentes, sur 24 h, 7 jours ou 30 jours. |
| **Favoris et alertes** | Mets une étoile à un pet : une notification Windows te prévient quand sa value change. |
| **Mini-menu** | Clic sur l'icône près de l'horloge : un petit menu de démarrage avec l'essentiel. |

## Aperçu

<table>
  <tr>
    <td><img src="docs/app-accueil.png" alt="Accueil"></td>
    <td><img src="docs/app-values.png" alt="Values"></td>
  </tr>
  <tr>
    <td align="center"><b>Accueil</b> : ton compte, ta value, le marché, tes favoris</td>
    <td align="center"><b>Values</b> : grille, filtres, demande et tendance</td>
  </tr>
  <tr>
    <td><img src="docs/app-calculateur.png" alt="Calculateur"></td>
    <td><img src="docs/app-marche.png" alt="Marché"></td>
  </tr>
  <tr>
    <td align="center"><b>Calculateur</b> : verdict, demande, équilibreur, partage</td>
    <td align="center"><b>Marché</b> : hausses et baisses de la semaine</td>
  </tr>
  <tr>
    <td><img src="docs/bandeau-detail.png" alt="Bandeau déployé"></td>
    <td align="center"><img src="docs/mini-menu.png" width="300" alt="Mini-menu"></td>
  </tr>
  <tr>
    <td align="center"><b>Bandeau</b> : survole-le pour le détail de chaque pet</td>
    <td align="center"><b>Mini-menu</b> dans la zone de notification</td>
  </tr>
</table>

<details>
<summary><b>Plus de captures</b> : alerte anti-arnaque, calibrage, overlay, paramètres, installeur</summary>
<br>

<img src="docs/bandeau-alerte.png" alt="Alerte anti-arnaque"><br>
<img src="docs/calibrage.png" alt="Calibrage des zones de trade"><br>
<img src="docs/app-overlay.png" alt="Page Overlay"><br>
<img src="docs/app-parametres.png" alt="Paramètres"><br>
<img src="docs/installeur.png" width="520" alt="Installeur"><br>
<img src="docs/bandeau-animation.png" width="520" alt="Ouverture animée du bandeau, image par image">
</details>

## Installation

1. Télécharge **`Bulle-Setup.exe`** depuis la [dernière release](../../releases/latest).
2. Lance-le, choisis le dossier, puis **Installer**. Pas besoin de droits administrateur.
3. Bulle s'ouvre. Au premier lancement, elle télécharge la value list et les icônes des pets (environ 115 Mo, une seule fois).

> [!NOTE]
> L'installeur n'est pas signé numériquement. Si Windows SmartScreen affiche « Windows a protégé votre ordinateur », clique sur **Informations complémentaires**, puis **Exécuter quand même**. Le code source complet est dans ce dépôt.

**Configuration requise** : Windows 10 ou 11, Microsoft Edge (déjà présent sur Windows) et .NET Framework 4.8 (inclus dans Windows).

Pour mettre à jour, relance simplement le nouvel installeur : tes données sont conservées. Pour désinstaller, passe par *Paramètres Windows → Applications*, et choisis si tu gardes tes données.

## Premiers pas

1. **Ouvre un trade** dans Roblox.
2. Appuie sur **Ctrl + Maj + K** : l'écran se fige. Trace un rectangle autour de **tes** cases, puis un autre autour de celles de **l'autre joueur**. La grille est devinée toute seule, et les flèches du clavier permettent de l'ajuster.
3. Appuie sur **Ctrl + Maj + B** : le bandeau apparaît en haut de l'écran et calcule le trade en direct.
4. Si une case est orange, la détection hésite : **clique dessus** pour choisir le bon pet. Bulle s'en souviendra.
5. Facultatif : dans *Paramètres → Compte*, entre ton **pseudo Roblox** pour importer tes pets et suivre ta value.

## Raccourcis

| Raccourci | Action |
|---|---|
| `Ctrl` + `Maj` + `B` | Afficher ou masquer l'overlay, partout, même en jeu |
| `Ctrl` + `Maj` + `K` | Calibrer les zones de trade |
| `Ctrl` + `Maj` + `P` | Mettre le scan en pause |
| `Ctrl` + `Maj` + `S` | Enregistrer le trade affiché dans l'historique |
| `1` … `8` | Changer de page dans l'application |
| `/` · `Ctrl` + `K` | Chercher dans la page · trouver n'importe quel pet |

## Comment marche la détection

Bulle ne lit pas la mémoire du jeu et n'interagit pas avec Roblox : elle **regarde seulement l'écran**, comme tu le ferais.

1. Chaque icône officielle des pets devient une empreinte de 32×32 points (couleurs et silhouette).
2. Dans chaque case capturée, le fond est retrouvé par remplissage depuis les bords. L'icône est ensuite recadrée puis comparée à toutes les empreintes, **posées sur la couleur de fond de la case**, comme le jeu les affiche.
3. Le cadrage des meilleurs candidats est affiné au sous-pixel. Les finalistes sont départagés par leur palette de couleurs, ce qui distingue Shiny et Mythic d'un même pet.
4. D'un scan à l'autre, une lecture douteuse ne remplace pas une lecture sûre tant que l'image n'a pas changé : rien ne clignote.

L'overlay est **exclu des captures d'écran** : il ne gêne jamais la détection, même posé par-dessus les cases, et n'apparaît pas dans un enregistrement OBS.

Autotest sur 150 écrans de trade synthétiques : **98,3 %** des pets reconnus, **200/200** cases vides, environ **38 ms** par case.

## Confidentialité

- Tout tourne **sur ton PC**. L'interface est une page web servie localement (`localhost`), protégée par un jeton tiré au hasard à chaque lancement.
- Seules deux destinations sont contactées : **bgsi.io** (values, marché et données publiques d'un joueur) et **Roblox** (icônes des pets, avatar). Les appels sont rares et mis en cache.
- **Aucun mot de passe**, jamais. Lier ton compte se fait avec ton pseudo, à partir des données publiques. Le bouton « Se connecter sur bgsi.io » ouvre la vraie page de connexion du site, et Bulle n'a pas accès à cette session.
- Tes données (inventaire, historique, favoris) restent dans le dossier `data\` de l'installation. Paramètres → Données permet de les sauvegarder et de les restaurer.

## Compiler soi-même

Aucun outil à installer : le compilateur C# fourni avec Windows (.NET Framework 4.8) suffit.

```powershell
.\build.ps1               # compile bin\Bulle.exe
.\build-installeur.ps1    # fabrique dist\Bulle-Setup.exe
```

<details>
<summary><b>Structure du projet et modes de test</b></summary>
<br>

| Dossier | Contenu |
|---|---|
| `src/` | L'application (C#) : serveur local, détection d'images, overlay, mini-menu, compte, synchronisation |
| `web/` | L'interface (HTML, CSS, JavaScript sans framework), ouverte dans une fenêtre Edge sans barre d'adresse |
| `installeur/` | L'installeur et le désinstalleur (un seul exe qui embarque l'application) |
| `outils/` | Génération du logo (`icone.ps1`) |
| `docs/` | Captures d'écran de ce README |

Modes sans fenêtre, pour tester :

```powershell
bin\Bulle.exe --selftest data\autotest.log 150   # autotest de la détection
bin\Bulle.exe --render data\rendu                # rendu du bandeau, du mini-menu et de la chaîne complète
bin\Bulle.exe --dev                              # serveur seul avec données de démo
dist\Bulle-Setup.exe --silencieux --test --dossier <chemin>
```

Le guide technique complet se trouve dans [`LISEZMOI.md`](LISEZMOI.md).
</details>

## Crédits et avertissement

- **Values, demande, marché et données des joueurs** : [bgsi.io](https://bgsi.io). Bulle ne fait que les afficher, merci à leur équipe.
- **Icônes des pets** : servies par Roblox.
- **Icônes de l'interface** : [Phosphor Icons](https://phosphoricons.com) (licence MIT).
- Le logo est un clin d'œil au « Watcher » de la communauté BGS, redessiné pour Bulle.

> [!IMPORTANT]
> Bulle est un projet indépendant, **non affilié** à bgsi.io, à Roblox Corporation ni aux créateurs de *Bubble Gum Simulator Infinity*. Les values sont indicatives : vérifie toujours avant un gros trade.

---

<p align="center">Code publié sous licence <a href="LICENSE">MIT</a>.</p>
