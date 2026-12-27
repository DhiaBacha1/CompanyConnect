# Préparer le déploiement sur Azure

Ce guide décrit une installation simple : deux App Service (API et interface) et une base Azure SQL. Rien n'est encore déployé : à valider sur un environnement de test.

## Ressources

| Ressource | Rôle | Réglages importants |
|---|---|---|
| App Service « API » | `src/CompanyConnect.Api` | .NET 10, HTTPS uniquement, WebSockets activés, **Always On** (rappels d'événements) |
| App Service « Web » | `src/CompanyConnect.Web` | .NET 10, HTTPS uniquement, WebSockets et **affinité de session** activés (Blazor Server) |
| Azure SQL Database | Données | Accès réseau limité aux deux App Service |
| Key Vault | Secrets | Lecture par l'identité managée de l'API |

## Configuration

**API**

| Variable | Valeur |
|---|---|
| `ConnectionStrings__Default` | Chaîne Azure SQL, de préférence avec une identité managée plutôt qu'un mot de passe |
| `Jwt__Key` | Clé aléatoire d'au moins 32 octets, stockée dans Key Vault. Ne jamais reprendre une clé de développement |
| `Admin__Emails__0` | E-mail du premier administrateur |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | `true` |

**Web**

| Variable | Valeur |
|---|---|
| `ApiBaseUrl` | Adresse HTTPS **publique** de l'API : le navigateur y charge aussi les photos |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | `true` |
| `TZ` (Linux) ou `WEBSITE_TIME_ZONE` (Windows) | Fuseau affiché à tous les utilisateurs. Sans réglage, les heures sont en UTC |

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
2. **Photos en base.** Elles sont stockées dans SQL. Les déplacer vers Azure Blob Storage quand le volume augmente.
3. **Photos accessibles par lien.** Une photo s'ouvre sans connexion pour qui possède son adresse, impossible à deviner. À remplacer par des liens signés si les photos sont confidentielles.
4. **Confidentialité de la messagerie.** L'API réserve les conversations à leurs participants, administrateurs compris. Les messages ne sont pas chiffrés de bout en bout : une personne qui a accès à la base peut les lire. Limiter cet accès et fixer une durée de conservation avec 5CA.
5. **Connexion d'entreprise.** Aujourd'hui, toute personne qui atteint le site peut créer un compte. Avant une vraie mise en ligne, passer à Microsoft Entra ID, ou au minimum limiter les adresses e-mail acceptées.
