# Diagramme de cas d’utilisation — 5CA Connect

## Acteurs

- **Visiteur** : consulte l’application et peut créer un compte ou se connecter.
- **Utilisateur authentifié** : utilise les fonctionnalités sociales et de groupe.
- **Propriétaire de groupe** : utilisateur authentifié qui gère un groupe et consulte ses statistiques.
- **Service de notification** : diffuse les notifications persistantes et temps réel via SignalR.
- **Administrateur système** : gère les utilisateurs, traite les signalements et consulte les tableaux de bord.

## Diagramme

```mermaid
flowchart LR
	Visitor[Visiteur]
	User[Utilisateur authentifié]
	Owner[Propriétaire de groupe]
	Notification[Service de notification\nSignalR]
	Admin[Administrateur système]

	subgraph CC["5CA Connect"]
		Register((Créer un compte))
		Login((Se connecter))
		Logout((Se déconnecter))
		ViewProfile((Consulter son profil))
		EditProfile((Modifier son profil et sa photo))
		ViewFeed((Consulter le fil d'actualité))
		Publish((Publier un message))
		EditContent((Modifier ou supprimer ses contenus))
		Mention((Mentionner un collègue))
		Hashtag((Consulter un hashtag))
		Report((Signaler un contenu))
		People((Rechercher des collègues))
		Search((Rechercher dans la plateforme))
		ViewEvents((Consulter le calendrier))
		CreateEvent((Organiser un événement))
		RespondEvent((Répondre à un événement))
		CreateQuiz((Créer un quiz))
		PlayQuiz((Jouer à un quiz))
		Leaderboard((Consulter le classement))
		SendKudos((Remercier un collègue))
		Chat((Discuter en privé))
		Vote((Voter à un sondage))
		SavePost((Enregistrer une publication))
		PinPost((Épingler une annonce))
		Comment((Commenter une publication))
		React((Réagir à une publication))
		ViewGroups((Consulter les groupes))
		CreateGroup((Créer un groupe))
		JoinGroup((Rejoindre un groupe public))
		ViewGroup((Consulter un groupe))
		GroupPost((Publier dans un groupe))
		LeaveGroup((Quitter un groupe))
		ManageGroup((Gérer le groupe et ses membres))
		GroupInsights((Consulter les statistiques du groupe))
		Invite((Inviter un utilisateur))
		Respond((Accepter ou refuser une invitation))
		ViewMembers((Consulter les membres))
		ViewNotifications((Consulter les notifications))
		MarkRead((Marquer une notification comme lue))
		Push((Recevoir une notification temps réel))
		Moderate((Traiter les signalements))
		ManageUsers((Gérer les comptes et les rôles))
		Dashboard((Consulter les tableaux de bord))
	end

	Visitor --> Register
	Visitor --> Login
	User --> Logout
	User --> ViewProfile
	User --> EditProfile
	User --> ViewFeed
	User --> Publish
	User --> Comment
	User --> React
	User --> ViewGroups
	User --> CreateGroup
	User --> JoinGroup
	User --> ViewGroup
	User --> GroupPost
	User --> EditContent
	User --> Mention
	User --> Hashtag
	User --> Report
	User --> People
	User --> Search
	User --> ViewEvents
	User --> CreateEvent
	User --> RespondEvent
	User --> CreateQuiz
	User --> PlayQuiz
	User --> Leaderboard
	User --> SendKudos
	User --> Chat
	User --> Vote
	User --> SavePost
	User --> LeaveGroup
	Owner -. est un .-> User
	Owner --> Invite
	Owner --> ManageGroup
	Owner --> GroupInsights
	User --> Respond
	User --> ViewMembers
	User --> ViewNotifications
	User --> MarkRead
	Notification --> Push
	Push -. notification .-> User
	Admin -. est un .-> User
	Admin --> Moderate
	Admin --> ManageUsers
	Admin --> Dashboard
	Admin --> PinPost
	Admin --> GroupInsights

	Publish -. déclenche .-> Notification
	Comment -. déclenche .-> Notification
	React -. déclenche .-> Notification
	CreateEvent -. déclenche .-> Notification
	Mention -. déclenche .-> Notification
	Moderate -. déclenche .-> Notification
	Invite -. déclenche .-> Notification
```

## Règles principales

1. Les opérations sociales et de groupe nécessitent une authentification JWT valide.
2. Un groupe privé est accessible uniquement à ses membres autorisés.
3. Seul le propriétaire d’un groupe peut inviter des utilisateurs.
4. Un membre peut publier dans un groupe auquel il appartient.
5. Les notifications sont stockées côté API et peuvent être transmises en temps réel avec SignalR.
6. Seul un administrateur accède aux tableaux de bord globaux, aux signalements et à la gestion des comptes.
7. Les statistiques d’un groupe sont réservées à son propriétaire et aux administrateurs.
