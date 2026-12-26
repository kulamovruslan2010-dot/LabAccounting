using LabAccounting.Data;
using LabAccounting.Models;

namespace LabAccounting.Services;

/// <summary>
/// Операции администратора: справочники (группы, работы), пользователи,
/// связи преподаватель-группа, импорт студентов.
/// Валидация выполняется до обращения к БД, чтобы пользователь получал
/// понятные сообщения вместо системных ошибок.
/// </summary>
public class AdminService
{
    private readonly AppDbContext _db;

    public AdminService(AppDbContext db) => _db = db;

    // ---------- Группы ----------

    public List<Group> GetGroups() =>
        _db.Groups.OrderBy(g => g.Name).ToList();

    public void SaveGroups()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var g in _db.Groups.Local)
        {
            if (string.IsNullOrWhiteSpace(g.Name))
                throw new InvalidOperationException("У каждой группы должно быть название.");

            if (!seen.Add(g.Name.Trim()))
                throw new InvalidOperationException($"Дубликат группы: «{g.Name.Trim()}».");

            g.Name = g.Name.Trim();
        }
        _db.SaveChanges();
    }

    public void DeleteGroup(Group group)
    {
        bool hasStudents = _db.Students.Any(s => s.GroupId == group.Id);
        if (hasStudents)
            throw new InvalidOperationException(
                "Нельзя удалить группу: в ней числятся студенты. Сначала перенесите или удалите их.");

        bool hasWorks = _db.LabWorks.Any(lw => lw.GroupId == group.Id);
        if (hasWorks)
            throw new InvalidOperationException("Нельзя удалить группу: к ней привязаны лабораторные работы.");

        _db.Groups.Remove(group);
        _db.SaveChanges();
    }

    // ---------- Лабораторные работы ----------

    public List<LabWork> GetLabWorks() =>
        _db.LabWorks.Include(lw => lw.Group).OrderBy(lw => lw.DueDate).ToList();

    public void SaveLabWorks()
    {
        foreach (var lw in _db.LabWorks.Local)
        {
            if (string.IsNullOrWhiteSpace(lw.Title))
                throw new InvalidOperationException("У каждой работы должно быть название.");
            if (lw.GroupId <= 0)
                throw new InvalidOperationException($"Для работы «{lw.Title}» не выбрана группа.");
            if (lw.DueDate == default)
                throw new InvalidOperationException($"Для работы «{lw.Title}» не указан дедлайн.");

            lw.Title = lw.Title.Trim();
            lw.DueDate = lw.DueDate.Date;
        }
        _db.SaveChanges();
    }

    public void DeleteLabWork(LabWork work)
    {
        bool hasSubmissions = _db.Submissions.Any(sb => sb.LabWorkId == work.Id);
        if (hasSubmissions)
            throw new InvalidOperationException(
                "Нельзя удалить работу: по ней уже есть сдачи и оценки. Удалите сначала сдачи.");

        _db.LabWorks.Remove(work);
        _db.SaveChanges();
    }

    // ---------- Пользователи ----------

    public List<User> GetUsers() =>
        _db.Users.Include(u => u.Student).OrderBy(u => u.Login).ToList();

    public void SaveUsers(string defaultPassword)
    {
        var logins = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var u in _db.Users.Local)
        {
            if (string.IsNullOrWhiteSpace(u.Login))
                throw new InvalidOperationException("У каждой учётной записи должен быть логин.");
            if (string.IsNullOrWhiteSpace(u.FullName))
                throw new InvalidOperationException($"Для «{u.Login}» не указано ФИО.");

            if (!logins.Add(u.Login.Trim()))
                throw new InvalidOperationException($"Дубликат логина: «{u.Login.Trim()}».");
            u.Login = u.Login.Trim();

            if (u.Role == UserRole.Student && u.StudentId == null)
                throw new InvalidOperationException($"Для студента «{u.Login}» не выбран студент из списка.");

            // Новый пользователь получает пароль по умолчанию, заданный в поле окна.
            if (u.Id == 0)
                u.PasswordHash = AuthService.Hash(string.IsNullOrWhiteSpace(defaultPassword) ? "12345" : defaultPassword);
        }
        _db.SaveChanges();
    }

    public void ResetPassword(User user, string newPassword)
    {
        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 5)
            throw new InvalidOperationException("Пароль должен содержать минимум 5 символов.");
        user.PasswordHash = AuthService.Hash(newPassword);
        _db.SaveChanges();
    }

    public void DeleteUser(User user)
    {
        if (user.Id == AuthService.CurrentUser.Id)
            throw new InvalidOperationException("Нельзя удалить собственную учётную запись.");

        bool usedInAudit = _db.AuditLogs.Any(a => a.ChangedByUserId == user.Id);
        bool updatedSubmissions = _db.Submissions.Any(sb => sb.UpdatedByUserId == user.Id);
        bool hasTeacherGroups = _db.TeacherGroups.Any(tg => tg.TeacherUserId == user.Id);
        if (usedInAudit || updatedSubmissions || hasTeacherGroups)
            throw new InvalidOperationException(
                "Нельзя удалить пользователя: он упоминается в аудите, сдачах или связях с группами. Отключите учётную запись вместо удаления.");

        _db.Users.Remove(user);
        _db.SaveChanges();
    }

    // ---------- Связи преподаватель — группа ----------

    public List<TeacherGroup> GetTeacherGroups() =>
        _db.TeacherGroups.Include(tg => tg.Teacher).Include(tg => tg.Group).ToList();

    public void SaveTeacherGroups()
    {
        foreach (var tg in _db.TeacherGroups.Local)
        {
            if (tg.TeacherUserId <= 0 || tg.GroupId <= 0)
                throw new InvalidOperationException("Заполните преподавателя и группу в каждой строке.");

            var teacher = _db.Users.Find(tg.TeacherUserId);
            if (teacher == null || teacher.Role != UserRole.Teacher)
                throw new InvalidOperationException("Назначать группы можно только пользователям с ролью «Преподаватель».");
        }
        _db.SaveChanges();
    }
}
