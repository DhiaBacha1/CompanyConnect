# Préparer le déploiement sur Azure

Ce guide décrit une installation simple : deux App Service (API et interface) et une base Azure SQL. Rien n'est encore déployé : à valider sur un environnement de test.

## Ressources

| Ressource | Rôle | Réglages importants |
|---|---|---|
| App Service « API » | `src/CompanyConnect.Api` | .NET 10, HTTPS uniquement, WebSockets activés, **Always On** (rappels d'événements) |
| App Service « Web » | `src/CompanyConnect.Web` | .NET 10, HTTPS uniquement, WebSockets et **affinité de session** activés (Blazor Server) |
| Azure SQL Database | Données | Accès réseau limité aux deux App Service |
| Compte de stockage | Photos (Blob Storage) | Accès public aux blobs désactivé. Rôle « Contributeur aux données Blob du stockage » pour l'identité managée de l'API |
| Key Vault | Secrets | Lecture par l'identité managée de l'API |

## Configuration

**API**

| Variable | Valeur |
|---|---|
| `ConnectionStrings__Default` | Chaîne Azure SQL, de préférence avec une identité managée plutôt qu'un mot de passe |
| `Jwt__Key` | Clé aléatoire d'au moins 32 octets, stockée dans Key Vault. Ne jamais reprendre une clé de développement |
| `Photos__ContainerUri` | `https://<compte>.blob.core.windows.net/photos`. L'API s'y connecte avec son identité managée et crée le conteneur, privé |
| `Admin__Emails__0` | E-mail du premier administrateur |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | `true` |

**Web**

| Variable | Valeur |
|---|---|
| `ApiBaseUrl` | Adresse HTTPS **publique** de l'API : le navigateur y charge aussi les photos |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | `true` |
| `TZ` (Linux) ou `WEBSITE_TIME_ZONE` (Windows) | Fuseau affiché à tous les utilisateurs. Sans réglage, les heures sont en UTC |

## Photos

- **Sans réglage**, les photos restent dans la base : rien à installer pour développer.
- **Avec `Photos__ContainerUri`**, les nouvelles photos (publications, profils, messages) vont dans Blob Storage. Celles déjà en base restent lisibles.
- **Pour essayer en local**, lancer l'émulateur Azurite et régler `Photos__ConnectionString` sur `UseDevelopmentStorage=true`.
- Le conteneur est privé : seule l'API le lit. Une fois des photos enregistrées, ne plus retirer ce réglage, sinon elles ne s'affichent plus.
- **Un conteneur par environnement.** Chaque heure, l'API y efface les fichiers de plus d'une heure qu'aucune ligne de sa base n'utilise. Un conteneur partagé entre test et production perdrait des photos.
- Après la restauration d'une ancienne sauvegarde de la base, les photos effacées entre-temps manquent. Activer la suppression réversible (soft delete) des blobs pour pouvoir les récupérer.

## Documents

- Les documents des publications suivent les mêmes règles de stockage que les photos, dans le même conteneur.
- Chaque téléchargement vérifie que la personne voit encore la publication, puis ouvre un lien valable 2 minutes.
- L'API vérifie le format des fichiers, **pas la présence de virus**. Activer Microsoft Defender for Storage (analyse des programmes malveillants) sur le compte de stockage, et décider de la suite à donner à une alerte.

## Contrôles de santé

- `/health/live` (API et Web) : l'application répond.
- `/health/ready` (API) : l'application répond et joint la base. À utiliser dans le « Health check » d'App Service.

## Migrations

L'application ne modifie jamais la base au démarrage. Appliquer les migrations depuis la livraison, avant de mettre le code en ligne :

```powershell
dotnet ef migrations bundle --project src/CompanyConnect.Infrastructure --startup-project src/CompanyConnect.Api --output migrate.exe
.\migrate.exe --connection "<chaîne de connexion>"
```

## Limites à traiter avant d'aller plus loin

1. **Une seule instance de l'API.** Avec plusieurs instances, il faut Azure SignalR Service pour les notifications et la messagerie en temps réel, un état « en ligne » et un compteur d'échecs de connexion partagés (Redis) et un verrou pour les rappels d'événements.
2. **Liens de photos temporaires.** Le lien d'une photo de publication est signé, réservé aux personnes qui voient la publication, et expire après 8 à 12 heures. D'ici là, une personne qui le reçoit peut ouvrir la photo, même sans compte. Les photos de profil s'ouvrent avec un jeton valable le temps de la session (8 heures), qui reste actif jusqu'à son terme même si le compte est désactivé.
3. **Journaux.** Ces jetons figurent dans les adresses, donc dans les journaux HTTP : en limiter l'accès.
4. **Confidentialité de la messagerie.** L'API réserve les conversations à leurs participants, administrateurs compris. Les messages ne sont pas chiffrés de bout en bout : une personne qui a accès à la base peut les lire. Limiter cet accès et fixer une durée de conservation avec 5CA.
5. **Connexion d'entreprise.** Aujourd'hui, toute personne qui atteint le site peut créer un compte. Avant une vraie mise en ligne, passer à Microsoft Entra ID, ou au minimum limiter les adresses e-mail acceptées.
