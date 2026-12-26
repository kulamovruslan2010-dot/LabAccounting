using System.Data;
using LabAccounting.Models;
using Microsoft.Data.SqlClient;

namespace LabAccounting.Services;

/// <summary>
/// Отчёты строятся на представлениях (views) БД — вся агрегация живёт на стороне СУБД.
/// </summary>
public static class ReportService
{
    public const string GroupPerformance = "Успеваемость по группам";
    public const string OverdueWorks = "Просроченные работы";
    public const string SubmissionDynamics = "Динамика сдачи по темам";
    public const string GradeAudit = "История изменений оценок (аудит)";
    public const string StudentProgress = "Успеваемость студентов";

    public static readonly string[] ReportNames =
    {
        GroupPerformance, OverdueWorks, SubmissionDynamics, GradeAudit, StudentProgress
    };

    public static DataTable Load(string reportName, List<string> groupFilter = null)
    {
        var view = reportName switch
        {
            GroupPerformance   => "dbo.vw_GroupPerformance",
            OverdueWorks       => "dbo.vw_OverdueWorks",
            SubmissionDynamics => "dbo.vw_SubmissionDynamics",
            GradeAudit         => "dbo.vw_GradeAudit",
            StudentProgress    => "dbo.vw_StudentProgress",
            _ => throw new ArgumentException("Неизвестный отчёт: " + reportName)
        };

        var table = new DataTable();
        using var conn = new SqlConnection(Db.ConnectionString);
        using var adapter = new SqlDataAdapter($"SELECT * FROM {view}", conn);
        adapter.Fill(table);

        // Преподавателю показываем только его группы
        if (groupFilter != null && groupFilter.Count > 0)
        {
            var filtered = table.Clone();
            foreach (DataRow row in table.Select())
            {
                if (table.Columns.Contains("GroupName") &&
                    !groupFilter.Contains(row["GroupName"].ToString()))
                    continue;
                filtered.ImportRow(row);
            }
            return filtered;
        }

        return table;
    }
}
