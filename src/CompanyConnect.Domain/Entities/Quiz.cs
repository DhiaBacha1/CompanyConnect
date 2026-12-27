namespace CompanyConnect.Domain.Entities;

public class Quiz
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AuthorId { get; set; }
    public User? Author { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class QuizQuestion
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid QuizId { get; set; }
    public Quiz? Quiz { get; set; }
    public int Position { get; set; }
    public string Text { get; set; } = "";
}

public class QuizOption
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid QuestionId { get; set; }
    public QuizQuestion? Question { get; set; }
    public int Position { get; set; }
    public string Text { get; set; } = "";
    public bool IsCorrect { get; set; }
}

// One per person and quiz: only the first try counts for the leaderboard.
public class QuizAttempt
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid QuizId { get; set; }
    public Quiz? Quiz { get; set; }
    public Guid UserId { get; set; }
    public User? User { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? FinishedAt { get; set; }   // null while playing
    public int DurationSeconds { get; set; }
    public int Points { get; set; }
}

public class QuizAnswer
{
    public Guid AttemptId { get; set; }
    public QuizAttempt? Attempt { get; set; }
    public Guid QuestionId { get; set; }
    public QuizQuestion? Question { get; set; }
    public Guid OptionId { get; set; }
    public QuizOption? Option { get; set; }
}
