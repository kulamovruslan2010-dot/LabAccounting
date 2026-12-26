namespace LabAccounting.Models;

/// <summary>Связь "преподаватель — группа": какие группы ведёт преподаватель.</summary>
public class TeacherGroup
{
    public int Id { get; set; }
    public int TeacherUserId { get; set; }
    public User Teacher { get; set; }

    public int GroupId { get; set; }
    public Group Group { get; set; }
}
