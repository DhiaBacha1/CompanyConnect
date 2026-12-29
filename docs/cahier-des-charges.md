# Cahier des charges — 5CA Connect

**Version :** 1.1  
**Date :** 2026  
**Type de projet :** plateforme sociale interne d’entreprise

## 1. Présentation du projet

5CA Connect est une plateforme sociale destinée à faciliter les échanges au sein d’une entreprise. Elle permet aux utilisateurs de publier des messages, commenter et réagir aux publications, rejoindre des groupes publics ou privés, recevoir des invitations et suivre leurs notifications.

L’application repose sur une interface web moderne en Blazor et une API ASP.NET Core sécurisée par JWT.

## 2. Contexte et problématique

Les équipes ont besoin d’un espace unique pour :

- partager des informations et des actualités ;
- favoriser les échanges entre collaborateurs ;
- créer des communautés autour de sujets ou projets ;
- centraliser les invitations, interactions et notifications ;
- disposer d’une expérience accessible depuis un navigateur web.

5CA Connect répond à ce besoin avec une solution interne, contrôlée et extensible.

## 3. Objectifs

### 3.1 Objectif principal

Mettre à disposition un réseau social professionnel permettant aux collaborateurs de communiquer, collaborer et participer à des groupes.

### 3.2 Objectifs spécifiques

- Permettre l’inscription et la connexion sécurisées.
- Publier des contenus textuels et des images.
- Mentionner des collègues (@) et classer les contenus par hashtags (#).
- Commenter les publications.
- Réagir aux publications avec plusieurs types de réactions.
- Créer et consulter des groupes.
- Gérer les groupes publics et privés.
- Inviter des utilisateurs dans un groupe privé.
- Accepter ou refuser une invitation.
- Afficher et gérer les notifications.
- Recevoir des notifications en temps réel avec SignalR.
- Consulter et modifier son profil (photo, poste, service, localisation, biographie).
- Modérer les contenus et administrer les utilisateurs.
- Suivre l’utilisation de la plateforme et l’activité des groupes.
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
| PROF-03 | Ajouter une biographie, un poste, un service, une localisation et une photo. | Moyenne | Implémenté |
| PROF-04 | Consulter son nombre de publications et de groupes. | Basse | Implémenté |
| PROF-05 | Changer son mot de passe. | Moyenne | Implémenté |
| PROF-06 | Rechercher des collègues et consulter leur profil. | Moyenne | Implémenté |

### 4.3 Publications, commentaires et réactions

| Référence | Exigence | Priorité | État |
|---|---|---:|---|
| POST-01 | Consulter le fil d’actualité. | Haute | Implémenté |
| POST-02 | Publier un message texte. | Haute | Implémenté |
| POST-03 | Limiter la longueur du contenu d’une publication. | Haute | Implémenté |
| POST-04 | Consulter les commentaires d’une publication. | Haute | Implémenté |
| POST-05 | Ajouter un commentaire. | Haute | Implémenté |
| POST-06 | Ajouter ou retirer une réaction Like. | Haute | Implémenté |
| POST-07 | Modifier ou supprimer ses publications et commentaires. | Moyenne | Implémenté |
| POST-08 | Réagir avec Like, Love, Celebrate, Insightful ou Funny. | Basse | Implémenté |
| POST-09 | Joindre jusqu’à 4 images de 5 Mo maximum à une publication. | Moyenne | Implémenté |
| POST-10 | Mentionner un utilisateur avec @. | Moyenne | Implémenté |
| POST-11 | Utiliser des hashtags et consulter les publications d’un hashtag. | Moyenne | Implémenté |
| POST-12 | Signaler un contenu. | Moyenne | Implémenté |
| POST-13 | Joindre jusqu’à 3 documents de 10 Mo (PDF, Word, Excel, PowerPoint, TXT, CSV), 25 Mo au total avec les images. | Moyenne | Implémenté |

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
| GROUP-09 | Gérer les rôles administrateur et modérateur au sein d’un groupe. | Moyenne | Prévu |
| GROUP-10 | Rechercher et filtrer les groupes. | Moyenne | Implémenté |
| GROUP-11 | Modifier ou supprimer un groupe en tant que propriétaire. | Moyenne | Implémenté |
| GROUP-12 | Transférer la propriété d’un groupe à un membre. | Moyenne | Implémenté |
| GROUP-13 | Quitter un groupe ou en retirer un membre. | Moyenne | Implémenté |
| GROUP-14 | Consulter les statistiques d’un groupe (propriétaire ou administrateur). | Moyenne | Implémenté |

### 4.5 Notifications

| Référence | Exigence | Priorité | État |
|---|---|---:|---|
| NOTIF-01 | Persister les notifications reçues. | Haute | Implémenté |
| NOTIF-02 | Consulter ses notifications. | Haute | Implémenté |
| NOTIF-03 | Marquer une notification comme lue. | Haute | Implémenté |
| NOTIF-04 | Recevoir une notification en temps réel via SignalR. | Haute | Implémenté |
| NOTIF-05 | Déclencher des notifications pour les commentaires et réactions. | Moyenne | Implémenté |
| NOTIF-06 | Afficher un compteur de notifications non lues. | Moyenne | Implémenté |
| NOTIF-07 | Notifier les mentions et les décisions de modération. | Moyenne | Implémenté |

### 4.6 Recherche

| Référence | Exigence | Priorité | État |
|---|---|---:|---|
| SEARCH-01 | Rechercher à la fois des personnes, des groupes, des hashtags et des publications. | Moyenne | Implémenté |
| SEARCH-02 | Exclure les publications masquées et celles des groupes privés dont on n’est pas membre. | Haute | Implémenté |

### 4.7 Événements

| Référence | Exigence | Priorité | État |
|---|---|---:|---|
| EVENT-01 | Consulter un calendrier mensuel des événements. | Moyenne | Implémenté |
| EVENT-02 | Créer un événement ouvert à tous ou réservé à un de ses groupes. | Moyenne | Implémenté |
| EVENT-03 | Répondre « Going », « Maybe » ou « Can't go » et voir les participants. | Moyenne | Implémenté |
| EVENT-04 | Modifier ou annuler son événement, avec notification des participants. | Moyenne | Implémenté |
| EVENT-05 | Recevoir un rappel dans les 24 heures qui précèdent l’événement. | Moyenne | Implémenté |

### 4.8 Quiz et classement

| Référence | Exigence | Priorité | État |
|---|---|---:|---|
| QUIZ-01 | Créer un quiz de 1 à 20 questions à choix unique. | Moyenne | Implémenté |
| QUIZ-02 | Jouer une seule fois à chaque quiz, sauf aux siens. | Moyenne | Implémenté |
| QUIZ-03 | Voir son score, les bonnes réponses et le classement du quiz. | Moyenne | Implémenté |
| QUIZ-04 | Consulter le classement général du mois et de tous les temps. | Moyenne | Implémenté |
| QUIZ-05 | Ne jamais envoyer les bonnes réponses au navigateur avant la fin. | Haute | Implémenté |

### 4.9 Vie de la communauté

| Référence | Exigence | Priorité | État |
|---|---|---:|---|
| COMM-01 | Remercier publiquement un collègue avec un badge et un message. | Moyenne | Implémenté |
| COMM-02 | Ajouter un sondage à une publication. Les résultats apparaissent après le vote. | Moyenne | Implémenté |
| COMM-03 | Enregistrer une publication dans une liste privée. | Basse | Implémenté |
| COMM-04 | Épingler jusqu’à 3 annonces en haut du fil (administrateur). | Moyenne | Implémenté |
| COMM-05 | Voir les prochains événements, les nouveaux collègues et les derniers remerciements. | Basse | Implémenté |

### 4.10 Messagerie privée et affichage

| Référence | Exigence | Priorité | État |
|---|---|---:|---|
| CHAT-01 | Échanger des messages privés à deux, en temps réel. | Haute | Implémenté |
| CHAT-02 | Envoyer une photo, réagir à un message et annuler l’envoi de ses messages. | Moyenne | Implémenté |
| CHAT-03 | Voir si le message est lu, si la personne écrit et si elle est en ligne. | Moyenne | Implémenté |
| CHAT-04 | Discuter dans une fenêtre en bas de page ou dans la page Messages. | Moyenne | Implémenté |
| CHAT-05 | Réserver les messages et leurs photos aux deux participants. | Haute | Implémenté |
| UI-01 | Choisir entre un affichage clair et sombre. | Basse | Implémenté |

### 4.11 Administration et modération

| Référence | Exigence | Priorité | État |
|---|---|---:|---|
| ADMIN-01 | Consulter un tableau de bord d’utilisation de la plateforme. | Haute | Implémenté |
| ADMIN-02 | Attribuer ou retirer le rôle administrateur. | Haute | Implémenté |
| ADMIN-03 | Activer ou désactiver un compte, avec effet immédiat. | Haute | Implémenté |
| ADMIN-04 | Traiter les signalements dans une file de modération. | Haute | Implémenté |
| ADMIN-05 | Suivre l’activité de l’ensemble des groupes. | Moyenne | Implémenté |
| ADMIN-06 | Mesurer la fidélité, les contributions, les publications sans réponse et la participation par service. | Moyenne | Implémenté |

## 5. Acteurs

- **Visiteur** : crée un compte ou se connecte.
- **Utilisateur authentifié** : accède aux fonctions sociales, de profil et de groupe.
- **Propriétaire de groupe** : gère le groupe, ses invitations et ses membres, et consulte ses statistiques.
- **Service SignalR** : transmet les notifications en temps réel.
- **Administrateur système** : gère les utilisateurs, traite les signalements et consulte les tableaux de bord.

## 6. Exigences non fonctionnelles

### 6.1 Sécurité

- Toutes les routes sociales doivent être protégées par JWT.
- Les mots de passe doivent être gérés par ASP.NET Core Identity.
- Les permissions doivent être vérifiées côté serveur, jamais uniquement dans l’interface Blazor.
- La clé JWT ne doit jamais être stockée dans le dépôt ; utiliser User Secrets en développement, des variables d’environnement ou Azure Key Vault en production.
- Les données doivent être validées côté API.
- Les accès aux groupes privés doivent être contrôlés à chaque requête.
- Les photos ne doivent s’ouvrir qu’avec une adresse signée et temporaire, donnée aux seules personnes autorisées.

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
- départ de groupe ;
- image et document de publication, photo de profil ;
- mention et hashtag ;
- signalement ;
- événement et réponse des participants ;
- conversation, participant, message, photo et réaction ;
- remerciement ;
- sondage, option et vote ;
- publication enregistrée ;
- quiz, question, option, participation et réponse ;
- événement d’activité ;
- notification.

Les relations et suppressions en cascade doivent être configurées pour éviter les chemins de cascade multiples SQL Server.

## 9. API attendue

| Méthode | Route | Description |
|---|---|---|
| POST | `/api/auth/register` | Créer un compte |
| POST | `/api/auth/login` | Se connecter et obtenir un JWT |
| GET | `/api/profile` | Consulter son profil |
| PUT | `/api/profile` | Modifier son profil |
| PUT/DELETE | `/api/profile/avatar` | Changer ou retirer sa photo |
| POST | `/api/profile/password` | Changer son mot de passe |
| GET | `/api/people` | Rechercher des collègues |
| GET | `/api/search?q=` | Rechercher dans toute la plateforme |
| GET | `/api/posts` | Consulter le fil |
| POST | `/api/posts` | Publier un message |
| POST | `/api/posts/compose` | Publier un message avec images |
| PUT/DELETE | `/api/posts/{id}` | Modifier ou supprimer une publication |
| GET | `/api/posts/{id}/comments` | Consulter les commentaires |
| POST | `/api/posts/{id}/comments` | Ajouter un commentaire |
| PUT | `/api/posts/{id}/reaction` | Choisir ou retirer une réaction |
| GET | `/api/tags/{tag}/posts` | Consulter les publications d’un hashtag |
| POST | `/api/reports` | Signaler un contenu |
| GET/POST | `/api/groups` | Consulter ou créer un groupe |
| POST | `/api/groups/{id}/join` | Rejoindre un groupe public |
| GET | `/api/groups/{id}/posts` | Consulter les posts du groupe |
| POST | `/api/groups/{id}/posts` | Publier dans un groupe |
| PUT/DELETE | `/api/groups/{id}` | Modifier ou supprimer un groupe |
| GET | `/api/groups/{id}/insights` | Consulter les statistiques d’un groupe |
| GET | `/api/admin/overview` | Consulter le tableau de bord administrateur |
| GET | `/api/admin/groups` | Consulter l’activité des groupes |
| GET | `/api/admin/reports` | Consulter les signalements |
| GET/POST | `/api/events` | Consulter le calendrier ou créer un événement |
| GET/PUT/DELETE | `/api/events/{id}` | Consulter, modifier ou annuler un événement |
| PUT | `/api/events/{id}/response` | Répondre à un événement |
| GET/POST | `/api/quizzes` | Consulter les quiz ou en créer un |
| GET/DELETE | `/api/quizzes/{id}` | Consulter ou supprimer un quiz |
| POST | `/api/quizzes/{id}/start` | Commencer ou reprendre un quiz |
| POST | `/api/quizzes/{id}/submit` | Envoyer ses réponses |
| GET | `/api/quizzes/leaderboard` | Consulter le classement général |
| GET/POST | `/api/kudos` | Consulter ou envoyer des remerciements |
| PUT | `/api/posts/{id}/vote` | Voter à un sondage |
| PUT/DELETE | `/api/posts/{id}/saved` | Enregistrer ou retirer une publication |
| PUT | `/api/posts/{id}/pin` | Épingler une annonce (administrateur) |
| GET | `/api/home` | Consulter le résumé de la communauté |
| GET | `/api/admin/engagement` | Consulter les indicateurs d’engagement |
| GET | `/api/conversations` | Consulter ses conversations |
| PUT | `/api/conversations/with/{userId}` | Ouvrir une conversation |
| GET/POST | `/api/conversations/{id}/messages` | Lire ou envoyer des messages |
| PUT | `/api/conversations/messages/{id}/reaction` | Réagir à un message |
| DELETE | `/api/conversations/messages/{id}` | Annuler l’envoi d’un message |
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
12. affichage responsive sur mobile et desktop ;
13. refus des routes d’administration à un utilisateur non administrateur ;
14. signalement d’un contenu et traitement par un administrateur ;
15. blocage immédiat d’un compte désactivé.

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

1. Ajouter la réinitialisation du mot de passe oublié.
2. Ajouter les relations entre utilisateurs et les suggestions.
3. Ajouter les refresh tokens et une gestion de session renforcée.
4. Déployer l’application et la base de données sur Azure.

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
