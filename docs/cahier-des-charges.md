# Cahier des charges — CompanyConnect

**Version :** 1.0  
**Date :** 2026  
**Type de projet :** plateforme sociale interne d’entreprise

## 1. Présentation du projet

CompanyConnect est une plateforme sociale destinée à faciliter les échanges au sein d’une entreprise. Elle permet aux utilisateurs de publier des messages, commenter et réagir aux publications, rejoindre des groupes publics ou privés, recevoir des invitations et suivre leurs notifications.

L’application repose sur une interface web moderne en Blazor et une API ASP.NET Core sécurisée par JWT.

## 2. Contexte et problématique

Les équipes ont besoin d’un espace unique pour :

- partager des informations et des actualités ;
- favoriser les échanges entre collaborateurs ;
- créer des communautés autour de sujets ou projets ;
- centraliser les invitations, interactions et notifications ;
- disposer d’une expérience accessible depuis un navigateur web.

CompanyConnect répond à ce besoin avec une solution interne, contrôlée et extensible.

## 3. Objectifs

### 3.1 Objectif principal

Mettre à disposition un réseau social professionnel permettant aux collaborateurs de communiquer, collaborer et participer à des groupes.

### 3.2 Objectifs spécifiques

- Permettre l’inscription et la connexion sécurisées.
- Publier des contenus textuels.
- Commenter les publications.
- Ajouter ou retirer une réaction de type Like.
- Créer et consulter des groupes.
- Gérer les groupes publics et privés.
- Inviter des utilisateurs dans un groupe privé.
- Accepter ou refuser une invitation.
- Afficher et gérer les notifications.
- Recevoir des notifications en temps réel avec SignalR.
- Consulter et modifier le nom d’affichage de son profil.
- Fournir une interface responsive adaptée au bureau et au mobile.

## 4. Périmètre fonctionnel

### 4.1 Authentification et compte

| Référence | Exigence | Priorité | État |
|---|---|---:|---|
| AUTH-01 | Un visiteur peut créer un compte avec email, mot de passe et nom d’affichage. | Haute | Implémenté |
| AUTH-02 | Un utilisateur peut se connecter avec son email et son mot de passe. | Haute | Implémenté |
| AUTH-03 | L’API délivre un JWT à la connexion. | Haute | Implémenté |
| AUTH-04 | Le client Blazor conserve le jeton pendant la session navigateur. | Haute | Implémenté |
| AUTH-05 | L’utilisateur peut se déconnecter. | Haute | Implémenté |

### 4.2 Profil utilisateur

| Référence | Exigence | Priorité | État |
|---|---|---:|---|
| PROF-01 | Consulter son nom, son email et sa date d’inscription. | Haute | Implémenté |
| PROF-02 | Modifier son nom d’affichage. | Haute | Implémenté |
| PROF-03 | Ajouter une biographie et un avatar. | Moyenne | Prévu |
| PROF-04 | Consulter des statistiques personnelles. | Basse | Prévu |

### 4.3 Publications, commentaires et réactions

| Référence | Exigence | Priorité | État |
|---|---|---:|---|
| POST-01 | Consulter le fil d’actualité. | Haute | Implémenté |
| POST-02 | Publier un message texte. | Haute | Implémenté |
| POST-03 | Limiter la longueur du contenu d’une publication. | Haute | Implémenté |
| POST-04 | Consulter les commentaires d’une publication. | Haute | Implémenté |
| POST-05 | Ajouter un commentaire. | Haute | Implémenté |
| POST-06 | Ajouter ou retirer une réaction Like. | Haute | Implémenté |
| POST-07 | Modifier ou supprimer ses publications et commentaires. | Moyenne | Prévu |
| POST-08 | Ajouter plusieurs types de réactions. | Basse | Prévu |

### 4.4 Groupes

| Référence | Exigence | Priorité | État |
|---|---|---:|---|
| GROUP-01 | Consulter la liste des groupes. | Haute | Implémenté |
| GROUP-02 | Créer un groupe public ou privé. | Haute | Implémenté |
| GROUP-03 | Rejoindre un groupe public. | Haute | Implémenté |
| GROUP-04 | Refuser l’accès direct à un groupe privé. | Haute | Implémenté |
| GROUP-05 | Publier dans un groupe en tant que membre. | Haute | Implémenté |
| GROUP-06 | Inviter un utilisateur par email. | Haute | Implémenté |
| GROUP-07 | Accepter ou refuser une invitation. | Haute | Implémenté |
| GROUP-08 | Consulter les membres d’un groupe. | Moyenne | Implémenté |
| GROUP-09 | Gérer les rôles administrateur et modérateur. | Moyenne | Prévu |
| GROUP-10 | Rechercher et filtrer les groupes. | Moyenne | Prévu |

### 4.5 Notifications

| Référence | Exigence | Priorité | État |
|---|---|---:|---|
| NOTIF-01 | Persister les notifications reçues. | Haute | Implémenté |
| NOTIF-02 | Consulter ses notifications. | Haute | Implémenté |
| NOTIF-03 | Marquer une notification comme lue. | Haute | Implémenté |
| NOTIF-04 | Recevoir une notification en temps réel via SignalR. | Haute | Implémenté |
| NOTIF-05 | Déclencher des notifications pour les commentaires et réactions. | Moyenne | À compléter |
| NOTIF-06 | Afficher un compteur de notifications non lues. | Moyenne | Prévu |

## 5. Acteurs

- **Visiteur** : crée un compte ou se connecte.
- **Utilisateur authentifié** : accède aux fonctions sociales, de profil et de groupe.
- **Propriétaire de groupe** : gère les invitations et les membres selon les règles métier.
- **Service SignalR** : transmet les notifications en temps réel.
- **Administrateur système** : acteur futur pour la modération et l’administration globale.

## 6. Exigences non fonctionnelles

### 6.1 Sécurité

- Toutes les routes sociales doivent être protégées par JWT.
- Les mots de passe doivent être gérés par ASP.NET Core Identity.
- Les permissions doivent être vérifiées côté serveur, jamais uniquement dans l’interface Blazor.
- La clé JWT ne doit pas être stockée en clair dans le dépôt en production ; utiliser User Secrets, des variables d’environnement ou Azure Key Vault.
- Les données doivent être validées côté API.
- Les accès aux groupes privés doivent être contrôlés à chaque requête.

### 6.2 Performance

- Le fil d’actualité doit être paginé.
- Les requêtes EF Core doivent être asynchrones.
- Les notifications temps réel doivent utiliser SignalR plutôt qu’un polling permanent.
- Les ressources statiques doivent être compressées et mises en cache en production.

### 6.3 Ergonomie et accessibilité

- Interface responsive pour desktop, tablette et mobile.
- Navigation claire avec états actif et inactif.
- Contrastes suffisants et messages d’erreur visibles.
- Boutons désactivés pendant les opérations asynchrones.
- Les textes utilisateur doivent être affichés sans interprétation HTML.

### 6.4 Maintenabilité

- Respect de l’architecture Clean Architecture.
- Séparation entre Domain, Application, Infrastructure, API et Web.
- DTO distincts des entités persistées.
- Tests unitaires des règles métier principales.
- Documentation des endpoints et cas d’utilisation.

## 7. Architecture technique

### 7.1 Composants

- **CompanyConnect.Domain** : entités métier et règles fondamentales.
- **CompanyConnect.Application** : DTO, interfaces et handlers applicatifs.
- **CompanyConnect.Infrastructure** : EF Core, SQL Server LocalDB, Identity, repositories et SignalR.
- **CompanyConnect.Api** : contrôleurs REST, authentification JWT et hub SignalR.
- **CompanyConnect.Web** : interface Blazor Web App Interactive Server et clients HTTP typés.
- **CompanyConnect.Tests** : tests xUnit des règles métier.

### 7.2 Technologies

- .NET 10
- ASP.NET Core Web API
- Blazor Web App Interactive Server
- Entity Framework Core
- SQL Server / LocalDB en développement
- ASP.NET Core Identity
- JWT Bearer Authentication
- SignalR
- xUnit

## 8. Modèle de données principal

Les principales données fonctionnelles sont :

- utilisateur métier et utilisateur Identity ;
- publication ;
- commentaire ;
- réaction ;
- groupe ;
- membre de groupe ;
- invitation de groupe ;
- notification.

Les relations et suppressions en cascade doivent être configurées pour éviter les chemins de cascade multiples SQL Server.

## 9. API attendue

| Méthode | Route | Description |
|---|---|---|
| POST | `/api/auth/register` | Créer un compte |
| POST | `/api/auth/login` | Se connecter et obtenir un JWT |
| GET | `/api/profile` | Consulter son profil |
| PUT | `/api/profile` | Modifier son nom d’affichage |
| GET | `/api/posts` | Consulter le fil |
| POST | `/api/posts` | Publier un message |
| GET | `/api/posts/{id}/comments` | Consulter les commentaires |
| POST | `/api/posts/{id}/comments` | Ajouter un commentaire |
| POST | `/api/posts/{id}/reactions` | Ajouter ou retirer un Like |
| GET/POST | `/api/groups` | Consulter ou créer un groupe |
| POST | `/api/groups/{id}/join` | Rejoindre un groupe public |
| GET | `/api/groups/{id}/posts` | Consulter les posts du groupe |
| POST | `/api/groups/{id}/posts` | Publier dans un groupe |
| GET | `/api/notifications` | Consulter les notifications |
| POST | `/api/notifications/{id}/read` | Marquer une notification comme lue |
| GET | `/hubs/notifications` | Connexion SignalR |

## 10. Tests et recette

La recette doit vérifier au minimum :

1. création de compte et connexion ;
2. accès refusé sans JWT ;
3. publication d’un contenu valide et refus d’un contenu vide ;
4. ajout et retrait d’une réaction ;
5. ajout d’un commentaire ;
6. création d’un groupe public et privé ;
7. impossibilité de rejoindre directement un groupe privé ;
8. invitation, acceptation et refus d’une invitation ;
9. contrôle de l’accès aux publications privées ;
10. réception et lecture d’une notification ;
11. modification du profil ;
12. affichage responsive sur mobile et desktop.

## 11. Livrables

- Code source de la solution .NET 10.
- API REST sécurisée.
- Application web Blazor responsive.
- Modèle de données et migrations EF Core.
- Tests unitaires.
- Diagramme de cas d’utilisation.
- Présent cahier des charges.
- Guide de lancement local et de configuration.

## 12. Évolutions recommandées

1. Modifier l’avatar et ajouter une biographie.
2. Ajouter la recherche globale.
3. Ajouter les relations entre utilisateurs et les suggestions.
4. Ajouter la messagerie privée temps réel.
5. Ajouter les rôles d’administration et la modération.
6. Ajouter les notifications pour commentaires et réactions.
7. Ajouter les refresh tokens et une gestion de session renforcée.
8. Déployer l’application et la base de données sur Azure.

## 13. Critères d’acceptation

Le projet est considéré comme conforme lorsque :

- un utilisateur peut s’inscrire et se connecter ;
- les routes protégées refusent les requêtes sans JWT ;
- les fonctionnalités de publication, commentaire, réaction et groupes fonctionnent ;
- les invitations et notifications sont opérationnelles ;
- le profil est consultable et modifiable ;
- l’interface est utilisable sur desktop et mobile ;
- la compilation est réussie et les tests automatisés passent ;
- aucune donnée sensible de production n’est stockée dans le dépôt.
