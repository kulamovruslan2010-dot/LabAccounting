namespace LabAccounting.Models;

/// <summary>
/// Запись журнала аудита. Создаётся триггером trg_Submissions_AuditGrade
/// при изменении оценки сдачи.
/// </summary>
public class AuditLog
{
    public int Id { get; set; }

    public int SubmissionId { get; set; }
    public Submission Submission { get; set; }

    public int? OldGrade { get; set; }
    public int? NewGrade { get; set; }
    public int? ChangedByUserId { get; set; }
    public User ChangedBy { get; set; }
    public DateTime ChangedAt { get; set; }
}
