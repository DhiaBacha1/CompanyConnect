# Diagramme de cas d’utilisation — CompanyConnect

## Acteurs

- **Visiteur** : consulte l’application et peut créer un compte ou se connecter.
- **Utilisateur authentifié** : utilise les fonctionnalités sociales et de groupe.
- **Service de notification** : diffuse les notifications persistantes et temps réel via SignalR.
- **Administrateur système** : acteur prévu pour les évolutions futures d’administration et de modération.

## Diagramme

```mermaid
flowchart LR
	Visitor[Visiteur]
	User[Utilisateur authentifié]
	Notification[Service de notification\nSignalR]
	Admin[Administrateur système]

	subgraph CC[CompanyConnect]
		Register((Créer un compte))
		Login((Se connecter))
		Logout((Se déconnecter))
		ViewProfile((Consulter son profil))
		EditProfile((Modifier son nom d'affichage))
		ViewFeed((Consulter le fil d'actualité))
		Publish((Publier un message))
		Comment((Commenter une publication))
		React((Réagir à une publication))
		ViewGroups((Consulter les groupes))
		CreateGroup((Créer un groupe))
		JoinGroup((Rejoindre un groupe public))
		ViewGroup((Consulter un groupe))
		GroupPost((Publier dans un groupe))
		Invite((Inviter un utilisateur))
		Respond((Accepter ou refuser une invitation))
		ViewMembers((Consulter les membres))
		ViewNotifications((Consulter les notifications))
		MarkRead((Marquer une notification comme lue))
		Push((Recevoir une notification temps réel))
		Moderate((Modérer les contenus))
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
	User --> Invite
	User --> Respond
	User --> ViewMembers
	User --> ViewNotifications
	User --> MarkRead
	Notification --> Push
	Push -. notification .-> User
	Admin --> Moderate

	Publish -. déclenche .-> Notification
	Comment -. déclenche .-> Notification
	React -. déclenche .-> Notification
	Invite -. déclenche .-> Notification
	Respond -. déclenche .-> Notification
```

## Règles principales

1. Les opérations sociales et de groupe nécessitent une authentification JWT valide.
2. Un groupe privé est accessible uniquement à ses membres autorisés.
3. Seul le propriétaire d’un groupe peut inviter des utilisateurs.
4. Un membre peut publier dans un groupe auquel il appartient.
5. Les notifications sont stockées côté API et peuvent être transmises en temps réel avec SignalR.
6. La modération est identifiée comme une évolution future et n’est pas encore exposée par l’application.
