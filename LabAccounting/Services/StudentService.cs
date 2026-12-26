using LabAccounting.Data;
using LabAccounting.Models;
using Microsoft.EntityFrameworkCore;

namespace LabAccounting.Services;

/// <summary>Операции студента: только просмотр своих работ и сдача работы на проверку.</summary>
public class StudentService
{
    private readonly AppDbContext _db;

    public StudentService(AppDbContext db) => _db = db;

    /// <summary>Все работы группы студента с его статусами и оценками.</summary>
    public List<SubmissionRow> GetRows(int userId)
    {
        var user = _db.Users.Include(u => u.Student).First(u => u.Id == userId);

        if (user.StudentId == null)
            throw new InvalidOperationException(
                "К учётной записи не привязан студент. Обратитесь к администратору.");

        var student = user.Student;
        _db.Entry(student).Reference(s => s.Group).Load();

        var works = _db.LabWorks
            .Where(lw => lw.GroupId == student.GroupId)
            .OrderBy(lw => lw.DueDate)
            .ToList();

        var submissions = _db.Submissions
            .Where(sb => sb.StudentId == student.Id)
            .ToList();

        return works.Select(lw =>
        {
            var sb = submissions.FirstOrDefault(x => x.LabWorkId == lw.Id);
            return new SubmissionRow
            {
                SubmissionId = sb?.Id,
                StudentId = student.Id,
                LabWorkId = lw.Id,
                GroupId = student.GroupId,
                StudentName = student.FullName,
                GroupName = student.Group.Name,
                WorkTitle = lw.Title,
                DueDate = lw.DueDate,
                Status = sb?.Status ?? 0,
                Grade = sb?.Grade,
                Comment = sb?.Comment
            };
        }).ToList();
    }

    /// <summary>Сдача работы на проверку (через хранимую процедуру).</summary>
    public void Submit(int studentId, int labWorkId) =>
        _db.Database.ExecuteSqlRaw(
            "EXEC dbo.sp_SubmitWork @p0, @p1, @p2",
            studentId, labWorkId, AuthService.CurrentUser.Id);
}
