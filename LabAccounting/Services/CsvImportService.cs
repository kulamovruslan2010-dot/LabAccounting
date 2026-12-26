using System.Text;
using LabAccounting.Data;
using LabAccounting.Models;

namespace LabAccounting.Services;

/// <summary>
/// Массовый импорт студентов из CSV.
/// Формат строки: Номер зачётки ; ФИО ; Группа (разделитель ; или ,).
/// Первая строка-шапка распознаётся автоматически.
/// Валидные строки добавляются в рамках транзакции, проблемные —
/// пропускаются с записью в отчёт.
/// </summary>
public static class CsvImportService
{
    static CsvImportService()
    {
        // Для корректного чтения файлов в кодировке Windows-1251 (Excel по умолчанию)
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public static ImportResult Import(string filePath)
    {
        string[] lines = ReadLines(filePath);

        var result = new ImportResult();

        using var db = new AppDbContext();
        using var transaction = db.Database.BeginTransaction();

        var existingBooks = db.Students
            .Select(s => s.RecordBookNumber)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var groupsByName = db.Groups
            .ToDictionary(g => g.Name.Trim(), g => g, StringComparer.OrdinalIgnoreCase);

        var seenInFile = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        int lineNumber = 0;
        foreach (var rawLine in lines)
        {
            lineNumber++;
            var line = rawLine.Trim();
            if (line.Length == 0) continue;
            if (IsHeader(line)) continue;

            char separator = DetectSeparator(line);
            var parts = line.Split(separator);

            if (parts.Length < 3)
            {
                result.Errors.Add($"Строка {lineNumber}: ожидается формат «Зачётка;ФИО;Группа».");
                continue;
            }

            string recordBook = parts[0].Trim();
            string fullName = parts[1].Trim();
            string groupName = parts[2].Trim();

            if (recordBook.Length == 0 || fullName.Length == 0 || groupName.Length == 0)
            {
                result.Errors.Add($"Строка {lineNumber}: все поля обязательны.");
                result.Skipped++;
                continue;
            }

            if (seenInFile.Contains(recordBook) || existingBooks.Contains(recordBook))
            {
                result.Errors.Add($"Строка {lineNumber}: студент с зачёткой «{recordBook}» уже есть.");
                result.Skipped++;
                continue;
            }

            if (!groupsByName.TryGetValue(groupName, out var group))
            {
                group = new Group { Name = groupName };
                db.Groups.Add(group);
                groupsByName[groupName] = group;
                result.CreatedGroups.Add(groupName);
            }

            db.Students.Add(new Student
            {
                FullName = fullName,
                RecordBookNumber = recordBook,
                GroupId = group.Id
            });
            existingBooks.Add(recordBook);
            seenInFile.Add(recordBook);
            result.Added++;
        }

        db.SaveChanges();
        transaction.Commit();
        return result;
    }

    private static string[] ReadLines(string filePath)
    {
        if (!File.Exists(filePath))
            throw new InvalidOperationException("Файл не найден: " + filePath);

        var utf8 = File.ReadAllBytes(filePath);
        var text = Encoding.UTF8.GetString(utf8);

        // Если файл в Windows-1251, UTF-8 даст символы замены — перечитываем в 1251.
        if (text.Contains('\uFFFD'))
            text = Encoding.GetEncoding(1251).GetString(utf8);

        return text.Replace("\r\n", "\n").Split('\n');
    }

    private static bool IsHeader(string line) =>
        line.Contains("зачетк", StringComparison.OrdinalIgnoreCase) ||
        line.Contains("зачётк", StringComparison.OrdinalIgnoreCase) ||
        line.Contains("фио", StringComparison.OrdinalIgnoreCase) ||
        line.Contains("фамили", StringComparison.OrdinalIgnoreCase);

    private static char DetectSeparator(string line) =>
        line.Count(c => c == ';') >= line.Count(c => c == ',') ? ';' : ',';
}
