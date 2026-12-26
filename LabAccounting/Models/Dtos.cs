using System.ComponentModel.DataAnnotations;

namespace LabAccounting.Models;

/// <summary>
/// Строка таблицы "студент x работа" — используется в окнах преподавателя и студента.
/// </summary>
public class SubmissionRow
{
    public int? SubmissionId { get; set; }      // null — сдача ещё не создана
    public int StudentId { get; set; }
    public int LabWorkId { get; set; }
    public int GroupId { get; set; }

    public string StudentName { get; set; }
    public string GroupName { get; set; }
    public string WorkTitle { get; set; }
    public DateTime DueDate { get; set; }

    public byte Status { get; set; }
    public string StatusText => SubmissionStatusText.Name(Status);

    public int? Grade { get; set; }
    public string Comment { get; set; }

    /// <summary>Дедлайн прошёл, но работа ещё не принята.</summary>
    public bool IsOverdue =>
        (SubmissionId == null || Status != (byte)SubmissionStatus.Accepted)
        && DueDate.Date < DateTime.Today;
}

/// <summary>Пара "значение — подпись" для ComboBox (роли и прочее).</summary>
public class LookupItem
{
    public int Id { get; set; }
    public string Name { get; set; }

    public LookupItem(int id, string name) { Id = id; Name = name; }
    public override string ToString() => Name;
}

/// <summary>Итог импорта CSV.</summary>
public class ImportResult
{
    public int Added { get; set; }
    public int Skipped { get; set; }
    public List<string> CreatedGroups { get; } = new();
    public List<string> Errors { get; } = new();

    public string BuildReport() =>
        $"Добавлено студентов: {Added}\nПропущено: {Skipped}" +
        (CreatedGroups.Count > 0
            ? "\nСозданы группы: " + string.Join(", ", CreatedGroups.Distinct())
            : "") +
        (Errors.Count > 0
            ? "\n\nОшибки:\n" + string.Join("\n", Errors)
            : "\nОшибок нет.");
}
