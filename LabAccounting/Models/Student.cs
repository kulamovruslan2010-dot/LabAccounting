namespace LabAccounting.Models;

/// <summary>Студент (учётная запись пользователя может быть привязана к студенту).</summary>
public class Student
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string RecordBookNumber { get; set; } = string.Empty;

    public int GroupId { get; set; }
    public Group Group { get; set; }

    public List<Submission> Submissions { get; set; } = new();
}
