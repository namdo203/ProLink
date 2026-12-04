# ProLink – Réseau Social Professionnel

## Présentation

ProLink est un prototype de réseau social professionnel développé avec Blazor WebAssembly. Ce projet académique est consacré à la conception d'interfaces utilisateur et à l'étude des interactions homme-machine.

## Technologies

- Blazor WebAssembly
- C#
- .NET 10
- HTML
- CSS

## Fonctionnalités

- Tableau de bord personnel avec raccourcis, activité récente et suggestions
- Inscription et connexion de démonstration avec validation et comptes séparés
- Profil professionnel modifiable : présentation, compétences, expérience et formation
- Réseau avec recherche par nom ou compétence, invitations reçues et envoyées
- Fil d'actualité avec publications, images, réactions et commentaires
- Messagerie entre comptes avec conversations, historique partagé et notifications ciblées
- Centre de notifications avec compteur, états lu / non lu et liens vers le contenu concerné
- Interface responsive en français avec données fictives persistées dans le navigateur

## Architecture du projet

L'application principale se trouve dans `src/ProLink.Ihm/`.

- `Pages/` : pages accessibles via les routes de l'application
- `Layout/` : mises en page publique et authentifiée
- `Components/` : composants Blazor dédiés
- `Models/` : modèles de données du prototype
- `Services/` : interfaces de services locales utilisées par l'application
- `wwwroot/` : fichiers statiques, feuilles de style CSS et ressources web

## Installation et lancement

Depuis la racine du dépôt :

```text
dotnet restore src/ProLink.Ihm/ProLink.Ihm.csproj
dotnet run --project src/ProLink.Ihm/ProLink.Ihm.csproj
```

## Comptes de démonstration

- Thomas Martin : `thomas.martin@prolink.fr`
- Sophie Bernard : `sophie.bernard@prolink.fr`
- Mot de passe pour les deux comptes : `ProLink123!`

Les nouveaux comptes créés depuis le formulaire d’inscription sont également conservés dans le navigateur. Les messages, invitations, publications, réactions, commentaires et notifications sont stockés dans `localStorage`; la session active est conservée séparément. Ces données restent propres à ce navigateur et ne sont ni synchronisées ni sécurisées comme le seraient des données de production.

## Limites du prototype

- Aucun backend réel ni base de données n'est utilisé.
- L'inscription, l'authentification, la messagerie et les connexions sont simulées côté client.
- Les données de démonstration sont persistées localement dans le navigateur et ne sont pas synchronisées entre appareils.
