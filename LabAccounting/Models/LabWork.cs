namespace LabAccounting.Models;

/// <summary>Лабораторная работа, назначенная группе.</summary>
public class LabWork
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; }

    public int GroupId { get; set; }
    public Group Group { get; set; }

    /// <summary>Дедлайн сдачи работы (только дата).</summary>
    public DateTime DueDate { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<Submission> Submissions { get; set; } = new();
}
