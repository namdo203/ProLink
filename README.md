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

- Page d'accueil présentant le réseau ProLink
- Inscription et connexion avec authentification simulée
- Fil d'actualité avec boutons J'aime interactifs
- Profil utilisateur fictif
- Réseau professionnel avec connexions simulées
- Recherche de membres
- Messagerie locale avec messages conservés en mémoire
- Notifications avec états lu et non lu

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

## Limites du prototype

- Aucun backend réel ni base de données n'est utilisé.
- L'inscription, l'authentification, la messagerie et les connexions sont simulées.
- Les données sont conservées uniquement en mémoire locale et ne sont pas persistantes.
