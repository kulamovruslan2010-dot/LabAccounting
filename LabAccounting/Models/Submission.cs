namespace LabAccounting.Models;

/// <summary>Сдача лабораторной работы конкретным студентом.</summary>
public class Submission
{
    public int Id { get; set; }

    public int StudentId { get; set; }
    public Student Student { get; set; }

    public int LabWorkId { get; set; }
    public LabWork LabWork { get; set; }

    /// <summary>0 — не сдана, 1 — на проверке, 2 — принята.</summary>
    public byte Status { get; set; }

    /// <summary>Оценка (2..5). Выставляется только после статуса "Принята".</summary>
    public int? Grade { get; set; }

    /// <summary>Комментарий преподавателя.</summary>
    public string Comment { get; set; }

    public DateTime? SubmittedAt { get; set; }
    public DateTime? GradedAt { get; set; }

    /// <summary>Кто последним менял запись (заполняют хранимые процедуры).</summary>
    public int? UpdatedByUserId { get; set; }
}
