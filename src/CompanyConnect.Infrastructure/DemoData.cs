using System.Text;
using System.Text.RegularExpressions;
using CompanyConnect.Application.Quizzes;
using CompanyConnect.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Group = CompanyConnect.Domain.Entities.Group;

namespace CompanyConnect.Infrastructure;

public record DemoSummary(int People, int Groups, int Posts, int Comments, int Reactions);

public sealed class DemoData(AppDbContext db, DateTime now)
{
    public const string EmailDomain = "@demo.example.com";
    public const int MinPasswordLength = 6;

    private readonly Random random = new(2027);

    private static readonly (string Name, string Job, string Department, string Location, string Bio)[] People =
    [
        ("Amira Haddad", "Team Lead", "Customer Service", "Tunis", "Coffee first, then customers."),
        ("Lucas Moreau", "CRM Developer", "Technology", "Lyon", "I automate the boring parts."),
        ("Sofia Rossi", "Quality Analyst", "Quality", "Milan", "Always looking for the kindest answer."),
        ("Noah Janssen", "Support Agent", "Customer Service", "Utrecht", "Gamer, runner, night owl."),
        ("Yasmine Trabelsi", "Trainer", "Learning", "Sousse", "Ask me anything about onboarding."),
        ("Daniel Weber", "Data Analyst", "Technology", "Berlin", "Dashboards and climbing."),
        ("Chloe Martin", "HR Partner", "People", "Paris", "Here to help you grow."),
        ("Omar Ben Salah", "Support Agent", "Customer Service", "Tunis", "Football on Sundays."),
        ("Emma de Vries", "Community Manager", "People", "Utrecht", "I organise the quizzes."),
        ("Mateo Garcia", "Workforce Planner", "Operations", "Madrid", "Yes, I can check your schedule."),
        ("Ines Gharbi", "Support Agent", "Customer Service", "Monastir", "Books, cats and tea."),
        ("Oliver Smith", "IT Support", "Technology", "London", "Have you tried turning it off and on again?")
    ];

    private static readonly (string Name, string Description, bool IsPublic, int[] Members)[] GroupSeeds =
    [
        ("Customer Heroes", "Tips, wins and difficult cases from the front line.", true, [0, 2, 3, 4, 7, 10]),
        ("Tech Corner", "Tools, automation and everything that beeps.", true, [1, 5, 11, 0, 3]),
        ("Remote Life", "Home offices, pets and healthy habits.", true, [6, 3, 7, 8, 9, 10, 2]),
        ("Gaming Club", "Tournaments, recommendations and friendly rivalry.", true, [3, 1, 7, 11, 8]),
        ("Team Leads", "A private place for team leads.", false, [0, 4, 6, 9])
    ];

    private static readonly (int Author, int Group, string Text, string[] Comments)[] PostSeeds =
    [
        (8, -1, "Welcome to our community! Share your news, thank a colleague and join a group. #welcome", ["Happy to be here!", "Finally one place for everything 🎉", "Great idea, thank you."]),
        (0, -1, "Huge thanks to the evening shift: the queue was empty before 9 pm. You are amazing! #teamwork", ["Best shift ever.", "The pizza helped 🍕"]),
        (6, -1, "Our next onboarding week starts on Monday. If you remember your first day, leave a tip for the newcomers. #onboarding", ["Ask questions, nobody bites.", "Write down your shortcuts from day one.", "Take your breaks, really."]),
        (5, -1, "I compared the last four weeks: our first reply is getting faster every week. Well done everyone! #data", ["Love seeing this.", "Can we get the chart in the team meeting?"]),
        (4, -1, "New training available: how to answer an angry customer without losing your calm. Who is interested? #learning", ["Count me in.", "Yes please!", "Is there a session for the late shift?"]),
        (9, -1, "Holiday requests for next month: please send them before Friday so that I can plan everybody. #planning", ["Done!", "Thanks for the reminder."]),
        (2, -1, "Quality tip of the day: repeat the problem in your own words before you answer. It changes everything. #quality", ["Simple and effective."]),
        (10, -1, "My cat has just joined a customer call. She got a five star rating. 🐱", ["Promote her!", "Photo or it did not happen 😄", "Best agent of the month."]),
        (7, -1, "Who wants to play football on Sunday morning in Tunis? We are missing three players. #sport", ["I am in!", "I can keep the goal."]),
        (3, -1, "Two years here today. Thank you all for the patience, the laughs and the help. ❤️", ["Congratulations Noah!", "Time flies!", "Here is to many more."]),
        (11, -1, "Small reminder: restart your computer once a week. Your future self will thank you. #it", ["Guilty 🙈", "Doing it right now."]),
        (1, -1, "What should we automate next? I have some time this month and I am taking requests. #ideas", ["Closing duplicate cases!", "The weekly report, please."]),
        (0, 0, "Difficult case solved today: a parcel lost for three weeks. The key was one single contact person. #casestudy", ["Good reminder.", "I had the same one last month."]),
        (2, 0, "Three words that help a lot: \"I will check\". Then really do it, and come back with an answer.", ["So true.", "Adding it to my notes."]),
        (3, 0, "How do you handle a customer who writes in five messages before you can answer the first one?", ["I wait one minute, then answer everything together.", "One summary, one answer."]),
        (10, 0, "Received a handwritten thank you card from a customer. It made my week! 💌", ["You deserve it Ines!"]),
        (1, 1, "The new flow that closes resolved cases is live. Tell me if you see something strange. #automation", ["Works perfectly so far.", "Saved me an hour today!"]),
        (5, 1, "Which chart do you look at every morning? I am redesigning the dashboard. #data", ["Open cases by age.", "Calls per hour.", "The satisfaction score."]),
        (11, 1, "Password managers: use one. Any questions, my door is always open. #security", ["Which one do you recommend?"]),
        (7, 2, "Show us your home office! Mine is a corner of the kitchen with an excellent view of the fridge. #homeoffice", ["Dangerous place 😂", "Mine is between two plants."]),
        (6, 2, "Try this: twenty seconds away from the screen every twenty minutes. Your eyes will feel the difference. #health", ["I set a timer, it helps.", "Good one."]),
        (9, 2, "Working from a different time zone this week. The sunrise calls are worth it. 🌅", ["Jealous!"]),
        (3, 3, "Tournament on Friday evening! Write your name below to take part. #gaming", ["Me!", "Count me in.", "Ready to lose with style."]),
        (1, 3, "Recommend me a relaxing game after a long day. No timers, no enemies.", ["Anything with a farm.", "A good puzzle game."]),
        (0, 4, "Agenda for our next meeting: schedules, training needs and the newcomers. What is missing?", ["Quality reviews, please.", "Nothing for me."])
    ];

    private static readonly (string Text, (string Option, bool Correct)[] Options)[] QuizSeeds =
    [
        ("What should you do first with an unhappy customer?", [("Listen", true), ("Transfer the call", false), ("Explain the rules", false)]),
        ("Which habit protects your accounts best?", [("One password for everything", false), ("A different password for each account", true), ("Writing it on a note", false)]),
        ("How often should you look away from your screen?", [("Every twenty minutes", true), ("Once a day", false), ("Never", false)]),
        ("What does CRM stand for?", [("Customer Relationship Management", true), ("Call Routing Machine", false), ("Central Report Manager", false)])
    ];

    public async Task<DemoSummary> SeedAsync(string? password = null, CancellationToken ct = default)
    {
        if (password is not null && password.Length < MinPasswordLength)
            throw new ArgumentException($"The demo password needs at least {MinPasswordLength} characters.");

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await DeleteAsync(ct);

        var visitors = await db.DomainUsers.Where(u => u.Id != DevCurrentUser.DevUserId).ToListAsync(ct);
        var people = AddPeople(password);
        var groups = await AddGroupsAsync(people, visitors, ct);
        var posts = AddPosts(people, groups);
        AddPoll(people);
        AddKudos(people, visitors);
        AddEvents(people, groups);
        AddQuiz(people);
        foreach (var visitor in visitors)
            AddConversation(people[1], visitor);

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new DemoSummary(people.Count, groups.Count, posts + 1,
            db.ChangeTracker.Entries<Comment>().Count(), db.ChangeTracker.Entries<Reaction>().Count());
    }

    public async Task RemoveAsync(CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await DeleteAsync(ct);
        await transaction.CommitAsync(ct);
    }

    private async Task DeleteAsync(CancellationToken ct)
    {
        var people = await db.DomainUsers.Where(u => u.Email.EndsWith(EmailDomain)).Select(u => u.Id).ToListAsync(ct);
        var groups = await db.Groups.Where(g => people.Contains(g.OwnerId)).Select(g => g.Id).ToListAsync(ct);
        var posts = await db.Posts
            .Where(p => people.Contains(p.AuthorId) || (p.GroupId != null && groups.Contains(p.GroupId.Value)))
            .Select(p => p.Id).ToListAsync(ct);
        var comments = await db.Comments
            .Where(c => people.Contains(c.AuthorId) || posts.Contains(c.PostId))
            .Select(c => c.Id).ToListAsync(ct);

        await db.ContentReports.Where(r => people.Contains(r.ReporterId)
            || (r.TargetType == ReportTargetType.Post && posts.Contains(r.TargetId))
            || (r.TargetType == ReportTargetType.Comment && comments.Contains(r.TargetId))).ExecuteDeleteAsync(ct);
        await db.PostMentions.Where(m => people.Contains(m.MentionedUserId)).ExecuteDeleteAsync(ct);
        await db.CommentMentions.Where(m => people.Contains(m.MentionedUserId)).ExecuteDeleteAsync(ct);
        await db.PollVotes.Where(v => people.Contains(v.UserId)).ExecuteDeleteAsync(ct);
        await db.SavedPosts.Where(s => people.Contains(s.UserId)).ExecuteDeleteAsync(ct);
        await db.Comments.Where(c => comments.Contains(c.Id)).ExecuteDeleteAsync(ct);
        await db.Reactions.Where(r => people.Contains(r.UserId) || posts.Contains(r.PostId)).ExecuteDeleteAsync(ct);
        await db.Posts.Where(p => posts.Contains(p.Id)).ExecuteDeleteAsync(ct);

        await db.EventAttendees.Where(a => people.Contains(a.UserId)).ExecuteDeleteAsync(ct);
        await db.SocialEvents.Where(e => people.Contains(e.OrganizerId)
            || (e.GroupId != null && groups.Contains(e.GroupId.Value))).ExecuteDeleteAsync(ct);

        await db.QuizAttempts.Where(a => people.Contains(a.UserId)
            || db.Quizzes.Any(q => q.Id == a.QuizId && people.Contains(q.AuthorId))).ExecuteDeleteAsync(ct);
        await db.Quizzes.Where(q => people.Contains(q.AuthorId)).ExecuteDeleteAsync(ct);

        await db.Conversations.Where(c => db.ConversationMembers
            .Any(m => m.ConversationId == c.Id && people.Contains(m.UserId))).ExecuteDeleteAsync(ct);
        await db.Kudos.Where(k => people.Contains(k.SenderId) || people.Contains(k.RecipientId)).ExecuteDeleteAsync(ct);

        await db.GroupInvitations.Where(i => groups.Contains(i.GroupId)
            || people.Contains(i.InvitedUserId) || people.Contains(i.InvitedByUserId)).ExecuteDeleteAsync(ct);
        await db.GroupMembers.Where(m => groups.Contains(m.GroupId) || people.Contains(m.UserId)).ExecuteDeleteAsync(ct);
        await db.GroupDepartures.Where(d => people.Contains(d.UserId)).ExecuteDeleteAsync(ct);
        await db.Groups.Where(g => groups.Contains(g.Id)).ExecuteDeleteAsync(ct);

        await db.Notifications.Where(n => people.Contains(n.UserId)).ExecuteDeleteAsync(ct);
        await db.ActivityEvents.Where(a => people.Contains(a.UserId)).ExecuteDeleteAsync(ct);
        await db.DomainUsers.Where(u => people.Contains(u.Id)).ExecuteDeleteAsync(ct);
        await db.Users.Where(u => people.Contains(u.Id)).ExecuteDeleteAsync(ct);
    }

    private List<User> AddPeople(string? password)
    {
        var hasher = new PasswordHasher<ApplicationUser>();
        var people = new List<User>();
        foreach (var (person, index) in People.Select((p, i) => (p, i)))
        {
            var email = person.Name.ToLowerInvariant().Replace(' ', '.') + EmailDomain;
            var user = new User
            {
                DisplayName = person.Name,
                Email = email,
                JobTitle = person.Job,
                Department = person.Department,
                Location = person.Location,
                Bio = person.Bio,
                CreatedAt = now.AddDays(-60 - index * 17)
            };
            var account = new ApplicationUser
            {
                Id = user.Id,
                UserName = email,
                NormalizedUserName = email.ToUpperInvariant(),
                Email = email,
                NormalizedEmail = email.ToUpperInvariant(),
                DisplayName = person.Name,
                SecurityStamp = Guid.NewGuid().ToString("N"),
                LockoutEnabled = true
            };
            if (password is not null)
                account.PasswordHash = hasher.HashPassword(account, password);

            people.Add(user);
            db.Users.Add(account);
            db.DomainUsers.Add(user);
            for (var day = 0; day < 30; day++)
                if (random.Next(3) > 0)
                    db.ActivityEvents.Add(new ActivityEvent
                    {
                        UserId = user.Id,
                        Type = ActivityType.Login,
                        CreatedAt = now.AddDays(-day).AddMinutes(-random.Next(1, 600))
                    });
        }
        return people;
    }

    private async Task<List<Group>> AddGroupsAsync(List<User> people, List<User> visitors, CancellationToken ct)
    {
        var taken = (await db.Groups.Select(g => g.Name).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var groups = new List<Group>();
        foreach (var seed in GroupSeeds)
        {
            var name = seed.Name;
            for (var copy = 1; !taken.Add(name); copy++)
                name = $"{seed.Name} (demo {copy})";

            var owner = people[seed.Members[0]];
            var group = new Group
            {
                OwnerId = owner.Id,
                Name = name,
                Description = seed.Description,
                IsPublic = seed.IsPublic,
                CreatedAt = now.AddDays(-50)
            };
            groups.Add(group);
            db.Groups.Add(group);
            foreach (var member in seed.Members)
                db.GroupMembers.Add(new GroupMember
                {
                    GroupId = group.Id, UserId = people[member].Id, JoinedAt = now.AddDays(-random.Next(5, 49))
                });

            foreach (var visitor in visitors)
            {
                if (seed.IsPublic)
                    db.GroupMembers.Add(new GroupMember { GroupId = group.Id, UserId = visitor.Id, JoinedAt = now.AddDays(-2) });
                else
                    db.GroupInvitations.Add(new GroupInvitation
                    {
                        GroupId = group.Id, InvitedUserId = visitor.Id, InvitedByUserId = owner.Id, CreatedAt = now.AddHours(-3)
                    });
            }
        }
        return groups;
    }

    private int AddPosts(List<User> people, List<Group> groups)
    {
        for (var index = 0; index < PostSeeds.Length; index++)
        {
            var seed = PostSeeds[index];
            var post = new Post
            {
                AuthorId = people[seed.Author].Id,
                GroupId = seed.Group < 0 ? null : groups[seed.Group].Id,
                Content = seed.Text,
                CreatedAt = now.AddHours(-2 - index * 19 % 480).AddMinutes(-random.Next(50))
            };
            if (index == 0)
                post.PinnedAt = post.CreatedAt;
            db.Posts.Add(post);

            foreach (var tag in Regex.Matches(seed.Text, @"#(\w+)").Select(m => m.Groups[1].Value.ToLowerInvariant()).Distinct())
                db.PostTags.Add(new PostTag { PostId = post.Id, Tag = tag });

            var audience = seed.Group < 0
                ? people.Where(p => p.Id != post.AuthorId).ToArray()
                : GroupSeeds[seed.Group].Members.Select(m => people[m]).Where(p => p.Id != post.AuthorId).ToArray();
            random.Shuffle(audience);

            for (var i = 0; i < seed.Comments.Length; i++)
                db.Comments.Add(new Comment
                {
                    PostId = post.Id,
                    AuthorId = audience[i % audience.Length].Id,
                    Content = seed.Comments[i],
                    CreatedAt = post.CreatedAt.AddMinutes(12 + i * 25)
                });

            foreach (var person in audience.Take(random.Next(2, audience.Length + 1)))
                db.Reactions.Add(new Reaction
                {
                    PostId = post.Id,
                    UserId = person.Id,
                    Type = random.Next(2) == 0 ? "Like" : random.GetItems(["Love", "Celebrate", "Insightful", "Funny"], 1)[0],
                    CreatedAt = post.CreatedAt.AddMinutes(random.Next(1, 110))
                });

            if (index == 2)
                AddDocument(post, "First week checklist.csv", "Day;Task\n1;Meet your team\n2;Set up your tools\n3;Listen to calls\n4;First answers\n5;Feedback\n");
        }
        return PostSeeds.Length;
    }

    private void AddDocument(Post post, string name, string text)
    {
        var data = Encoding.UTF8.GetBytes(text);
        db.PostDocuments.Add(new PostDocument
        {
            PostId = post.Id, FileName = name, ContentType = "text/csv", Size = data.Length, Data = data
        });
    }

    private void AddPoll(List<User> people)
    {
        var post = new Post
        {
            AuthorId = people[8].Id,
            Content = "What should we do for the next team evening? #social",
            CreatedAt = now.AddHours(-1.5)
        };
        db.Posts.Add(post);
        db.PostTags.Add(new PostTag { PostId = post.Id, Tag = "social" });
        db.PostPolls.Add(new PostPoll { PostId = post.Id, ClosesAt = now.AddDays(6) });
        var options = new[] { "Online quiz", "Board games", "Cooking together" }
            .Select((text, i) => new PollOption { PostId = post.Id, Position = i, Text = text }).ToArray();
        db.PollOptions.AddRange(options);
        foreach (var person in people.Skip(1).Take(9))
            db.PollVotes.Add(new PollVote
            {
                PostId = post.Id, UserId = person.Id, OptionId = random.GetItems(options, 1)[0].Id, VotedAt = now.AddMinutes(-random.Next(5, 80))
            });
    }

    private void AddKudos(List<User> people, List<User> visitors)
    {
        (int From, int To, KudosBadge Badge, string Text)[] seeds =
        [
            (0, 3, KudosBadge.CustomerHero, "You stayed calm with a very difficult customer. Impressive!"),
            (4, 1, KudosBadge.ProblemSolver, "Your new flow saves us an hour every day."),
            (9, 6, KudosBadge.ExtraMile, "Thank you for helping with the schedules on a Friday evening."),
            (10, 8, KudosBadge.GoodVibes, "The last quiz night was so much fun."),
            (5, 2, KudosBadge.GreatIdea, "Your checklist makes our reviews much clearer."),
            (3, 7, KudosBadge.TeamPlayer, "Thanks for taking my shift last week!"),
            (2, 3, KudosBadge.TeamPlayer, "Always ready to help the newcomers.")
        ];
        for (var i = 0; i < seeds.Length; i++)
            db.Kudos.Add(new Kudos
            {
                SenderId = people[seeds[i].From].Id, RecipientId = people[seeds[i].To].Id,
                Badge = seeds[i].Badge, Message = seeds[i].Text, CreatedAt = now.AddHours(-5 - i * 30)
            });
        foreach (var visitor in visitors)
            db.Kudos.Add(new Kudos
            {
                SenderId = people[0].Id, RecipientId = visitor.Id, Badge = KudosBadge.GreatIdea,
                Message = "Thank you for building this place for us!", CreatedAt = now.AddHours(-4)
            });
    }

    private void AddEvents(List<User> people, List<Group> groups)
    {
        (int Organizer, int Group, string Title, string Description, string Location, int Day, int Hour)[] seeds =
        [
            (8, -1, "Online quiz night", "Four rounds, small prizes and a lot of laughs.", "Online", 3, 18),
            (4, -1, "Training: difficult conversations", "One hour of practice in small groups.", "Online", 6, 10),
            (7, -1, "Sunday football", "All levels are welcome.", "Tunis", DaysUntil(DayOfWeek.Sunday), 9),
            (3, 3, "Friday tournament", "Bring your controller and your excuses.", "Online", DaysUntil(DayOfWeek.Friday), 19),
            (6, -1, "Welcome coffee", "Meet the newcomers.", "Online", -4, 9)
        ];
        foreach (var seed in seeds)
        {
            var start = now.Date.AddDays(seed.Day).AddHours(seed.Hour);
            var item = new SocialEvent
            {
                OrganizerId = people[seed.Organizer].Id,
                GroupId = seed.Group < 0 ? null : groups[seed.Group].Id,
                Title = seed.Title, Description = seed.Description, Location = seed.Location,
                StartsAt = start, EndsAt = start.AddHours(1.5), CreatedAt = now.AddDays(-7)
            };
            db.SocialEvents.Add(item);
            var guests = seed.Group < 0 ? Enumerable.Range(0, people.Count) : GroupSeeds[seed.Group].Members;
            foreach (var guest in guests.Where(g => g == seed.Organizer || random.Next(3) > 0))
                db.EventAttendees.Add(new EventAttendee
                {
                    EventId = item.Id, UserId = people[guest].Id, RespondedAt = now.AddDays(-5),
                    Response = guest == seed.Organizer || random.Next(4) > 0 ? EventResponse.Going : EventResponse.Maybe
                });
        }
    }

    private int DaysUntil(DayOfWeek day)
        => 2 + ((int)day - (int)now.AddDays(2).DayOfWeek + 7) % 7;

    private void AddQuiz(List<User> people)
    {
        var quiz = new Quiz
        {
            AuthorId = people[8].Id, Title = "How well do you know the job?",
            Description = "Four quick questions. Only the first try counts!", CreatedAt = now.AddDays(-6)
        };
        db.Quizzes.Add(quiz);
        var questions = QuizSeeds.Select((seed, position) =>
        {
            var question = new QuizQuestion { QuizId = quiz.Id, Position = position, Text = seed.Text };
            var options = seed.Options.Select((o, i) => new QuizOption
            {
                QuestionId = question.Id, Position = i, Text = o.Option, IsCorrect = o.Correct
            }).ToArray();
            db.QuizQuestions.Add(question);
            db.QuizOptions.AddRange(options);
            return (Question: question, Options: options);
        }).ToList();

        foreach (var person in people.Where(p => p.Id != quiz.AuthorId).Take(8))
        {
            var seconds = random.Next(18, 90);
            var started = now.AddDays(-random.Next(1, 6)).AddMinutes(-random.Next(300));
            var attempt = new QuizAttempt
            {
                QuizId = quiz.Id, UserId = person.Id, StartedAt = started,
                FinishedAt = started.AddSeconds(seconds), DurationSeconds = seconds
            };
            db.QuizAttempts.Add(attempt);
            foreach (var (question, options) in questions)
            {
                var chosen = random.Next(10) < 7 ? options.Single(o => o.IsCorrect) : random.GetItems(options, 1)[0];
                if (chosen.IsCorrect)
                    attempt.Points += QuizRules.PointsPerQuestion;
                db.QuizAnswers.Add(new QuizAnswer { AttemptId = attempt.Id, QuestionId = question.Id, OptionId = chosen.Id });
            }
        }
    }

    private void AddConversation(User person, User visitor)
    {
        var last = now.AddMinutes(-20);
        var conversation = new Conversation
        {
            DirectKey = Conversation.KeyFor(person.Id, visitor.Id), CreatedAt = now.AddDays(-1), LastMessageAt = last
        };
        db.Conversations.Add(conversation);
        db.ConversationMembers.Add(new ConversationMember { ConversationId = conversation.Id, UserId = person.Id, LastReadAt = last });
        db.ConversationMembers.Add(new ConversationMember { ConversationId = conversation.Id, UserId = visitor.Id });
        db.ChatMessages.Add(new ChatMessage
        {
            ConversationId = conversation.Id, SenderId = person.Id, SentAt = last.AddMinutes(-2),
            Text = "Hi! I have just joined 5CA Connect, it looks great."
        });
        db.ChatMessages.Add(new ChatMessage
        {
            ConversationId = conversation.Id, SenderId = person.Id, SentAt = last, Text = "Do you have five minutes to show me around? 😊"
        });
    }
}
