# 5CA Connect

> Le code garde son nom technique `CompanyConnect` (projets, base de données, secrets).

Réseau social interne d'entreprise : publications avec images et documents, réactions, commentaires, mentions, hashtags, sondages, groupes, événements, quiz avec classement, messagerie privée, félicitations entre collègues, notifications en temps réel, modération et tableaux de bord.

**Technologies :** .NET 10, ASP.NET Core Web API, Blazor Web App (Interactive Server), Entity Framework Core, SQL Server LocalDB, ASP.NET Core Identity, JWT, SignalR, xUnit.

## Structure

| Dossier | Rôle |
|---|---|
| `src/CompanyConnect.Domain` | Entités métier |
| `src/CompanyConnect.Application` | DTO, interfaces et handlers |
| `src/CompanyConnect.Infrastructure` | EF Core, migrations, Identity, services |
| `src/CompanyConnect.Api` | API REST, authentification et hub SignalR |
| `src/CompanyConnect.Web` | Interface Blazor |
| `tests/CompanyConnect.Tests` | Tests unitaires |
| `docs` | Cahier des charges et cas d'utilisation |

## Lancer le projet

Prérequis : Windows, SDK .NET 10, SQL Server LocalDB et l'outil EF Core (`dotnet tool install --global dotnet-ef`).

Toutes les commandes se lancent dans PowerShell, à la racine du dépôt.

1. Générer et enregistrer la clé JWT (hors du dépôt) :

   ```powershell
   $bytes = New-Object byte[] 48
   [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
   dotnet user-secrets set "Jwt:Key" ([Convert]::ToBase64String($bytes)) --project src/CompanyConnect.Api
   ```

2. Déclarer l'e-mail du premier administrateur :

   ```powershell
   dotnet user-secrets set "Admin:Emails:0" "vous@exemple.com" --project src/CompanyConnect.Api
   ```

3. Créer la base `CompanyConnect` :

   ```powershell
   dotnet ef database update --project src/CompanyConnect.Infrastructure --startup-project src/CompanyConnect.Api
   ```

   Cette commande applique en une seule fois toutes les migrations manquantes, dans l'ordre. Relancez-la après chaque mise à jour du code.

4. Lancer l'API, puis l'interface dans un second terminal :

   ```powershell
   dotnet run --project src/CompanyConnect.Api --launch-profile http
   dotnet run --project src/CompanyConnect.Web --launch-profile http
   ```

L'interface est sur http://localhost:5284 et l'API sur http://localhost:5279. Le compte créé avec l'e-mail de l'étape 2 reçoit le rôle Admin.

### Garder les données d'une ancienne installation

Les premières versions utilisaient la base `master`. Pour continuer à lire ces données en local :

```powershell
dotnet user-secrets set "ConnectionStrings:Default" "Data Source=(localdb)\MSSQLLocalDB;Initial Catalog=master;Integrated Security=True;Encrypt=True" --project src/CompanyConnect.Api
```

## Tests

```powershell
dotnet test
```

## Déploiement

Voir [Préparer le déploiement sur Azure](docs/azure.md).

## Configuration hors développement

Les secrets utilisateur ne sont lus qu'en développement. Ailleurs, définir les variables d'environnement `Jwt__Key` (32 octets minimum), `ConnectionStrings__Default` et `Admin__Emails__0`.

Les heures affichées sont celles du serveur de l'interface. Sur un serveur en UTC (Azure, par exemple), régler son fuseau horaire : `WEBSITE_TIME_ZONE` sur App Service pour Windows, `TZ=Africa/Tunis` sous Linux.
