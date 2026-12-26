namespace LabAccounting.Models;

/// <summary>Учебная группа.</summary>
public class Group
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;

    public List<Student> Students { get; set; } = new();
    public List<LabWork> LabWorks { get; set; } = new();
}
