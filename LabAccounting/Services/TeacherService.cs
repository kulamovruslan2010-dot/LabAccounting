using LabAccounting.Data;
using LabAccounting.Models;
using Microsoft.EntityFrameworkCore;

namespace LabAccounting.Services;

/// <summary>Операции преподавателя: списки работ, статусы, оценки, комментарии.</summary>
public class TeacherService
{
    private readonly AppDbContext _db;

    public TeacherService(AppDbContext db) => _db = db;

    /// <summary>Группы, закреплённые за преподавателем.</summary>
    public List<Group> GetTeacherGroups(int userId) =>
        _db.TeacherGroups
           .Where(tg => tg.TeacherUserId == userId)
           .Select(tg => tg.Group)
           .OrderBy(g => g.Name)
           .ToList();

    /// <summary>
    /// Таблица "студент x работа" по группам преподавателя.
    /// Сдачи берутся слева: даже если студент ещё не сдавал работу,
    /// строка есть — только без SubmissionId.
    /// </summary>
    public List<SubmissionRow> GetRows(int teacherUserId, int? groupId)
    {
        var groupIds = _db.TeacherGroups
            .Where(tg => tg.TeacherUserId == teacherUserId)
            .Select(tg => tg.GroupId)
            .ToList();

        if (groupId.HasValue)
            groupIds = groupIds.Where(g => g == groupId.Value).ToList();

        var students = _db.Students
            .Include(s => s.Group)
            .Where(s => groupIds.Contains(s.GroupId))
            .ToList();

        var works = _db.LabWorks
            .Where(lw => groupIds.Contains(lw.GroupId))
            .OrderBy(lw => lw.DueDate)
            .ToList();

        var studentIds = students.Select(s => s.Id).ToList();
        var submissions = _db.Submissions
            .Where(sb => studentIds.Contains(sb.StudentId))
            .ToList();

        var rows = new List<SubmissionRow>();
        foreach (var st in students)
        {
            foreach (var lw in works.Where(w => w.GroupId == st.GroupId))
            {
                var sb = submissions.FirstOrDefault(x => x.StudentId == st.Id && x.LabWorkId == lw.Id);
                rows.Add(new SubmissionRow
                {
                    SubmissionId = sb?.Id,
                    StudentId = st.Id,
                    LabWorkId = lw.Id,
                    GroupId = st.GroupId,
                    StudentName = st.FullName,
                    GroupName = st.Group.Name,
                    WorkTitle = lw.Title,
                    DueDate = lw.DueDate,
                    Status = sb?.Status ?? 0,
                    Grade = sb?.Grade,
                    Comment = sb?.Comment
                });
            }
        }

        return rows
            .OrderBy(r => r.GroupName)
            .ThenBy(r => r.StudentName)
            .ThenBy(r => r.DueDate)
            .ToList();
    }

    /// <summary>Сдача работы (через хранимую процедуру БД).</summary>
    public void Submit(int studentId, int labWorkId) =>
        _db.Database.ExecuteSqlRaw(
            "EXEC dbo.sp_SubmitWork @p0, @p1, @p2",
            studentId, labWorkId, AuthService.CurrentUser.Id);

    /// <summary>Смена статуса (через хранимую процедуру БД).</summary>
    public void SetStatus(int submissionId, SubmissionStatus newStatus) =>
        _db.Database.ExecuteSqlRaw(
            "EXEC dbo.sp_SetSubmissionStatus @p0, @p1, @p2",
            submissionId, (byte)newStatus, AuthService.CurrentUser.Id);

    /// <summary>Принять работу: при необходимости сначала создать сдачу.</summary>
    public void Accept(SubmissionRow row)
    {
        if (row.SubmissionId == null)
        {
            Submit(row.StudentId, row.LabWorkId);
            row.SubmissionId = GetSubmissionId(row.StudentId, row.LabWorkId);
        }
        SetStatus(row.SubmissionId.Value, SubmissionStatus.Accepted);
    }

    /// <summary>Выставление оценки (через хранимую процедуру; аудит пишет триггер БД).</summary>
    public void Grade(SubmissionRow row, int grade, string comment)
    {
        if (row.SubmissionId == null)
            throw new InvalidOperationException(
                "Сначала установите статус «На проверке» или «Принята» — у этой работы пока нет записи о сдаче.");

        _db.Database.ExecuteSqlRaw(
            "EXEC dbo.sp_GradeSubmission @p0, @p1, @p2, @p3",
            row.SubmissionId.Value, grade, string.IsNullOrWhiteSpace(comment) ? DBNull.Value : comment,
            AuthService.CurrentUser.Id);
    }

    /// <summary>Комментарий преподавателя без изменения оценки (уровень EF).</summary>
    public void SetComment(SubmissionRow row, string comment)
    {
        if (row.SubmissionId == null)
            throw new InvalidOperationException("У этой работы пока нет записи о сдаче.");

        var sb = _db.Submissions.Find(row.SubmissionId.Value);
        sb.Comment = comment?.Trim();
        sb.UpdatedByUserId = AuthService.CurrentUser.Id;
        _db.SaveChanges();
    }
}
