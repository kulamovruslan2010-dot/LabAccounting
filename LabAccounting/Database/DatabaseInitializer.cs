using System.Text.RegularExpressions;
using LabAccounting.Data;
using LabAccounting.Models;
using LabAccounting.Services;
using Microsoft.Data.SqlClient;

namespace LabAccounting.Database;

/// <summary>
/// Инициализация БД при запуске приложения:
/// 1) создаёт базу, если её нет;
/// 2) выполняет T-SQL скрипт схемы (таблицы, триггер, процедуры, представления);
/// 3) наполняет демо-данными при первом запуске.
/// </summary>
public static class DatabaseInitializer
{
    private static readonly string DatabaseName = Db.DatabaseName;

    public static void EnsureCreated()
    {
        EnsureDatabaseExists();
        ExecuteSchema();
        SeedIfEmpty();
    }

    private static void EnsureDatabaseExists()
    {
        var masterCs = new SqlConnectionStringBuilder(Db.ConnectionString)
        {
            InitialCatalog = "master"
        }.ConnectionString;

        using var conn = new SqlConnection(masterCs);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"IF DB_ID(N'{DatabaseName}') IS NULL CREATE DATABASE [{DatabaseName}];";
        cmd.ExecuteNonQuery();
    }

    private static void ExecuteSchema()
    {
        using var conn = new SqlConnection(Db.ConnectionString);
        conn.Open();

        // Скрипт разделён на пакеты по "GO" — как в SSMS.
        var batches = Regex.Split(SchemaScript.Sql, @"(?m)^GO\s*$");
        foreach (var raw in batches)
        {
            var batch = raw.Trim();
            if (batch.Length == 0) continue;

            using var cmd = conn.CreateCommand();
            cmd.CommandText = batch;
            cmd.ExecuteNonQuery();
        }
    }

    private static void SeedIfEmpty()
    {
        using var db = new AppDbContext();
        if (db.Users.Any()) return; // демо-данные добавляем только один раз

        var groups = new List<Group>
        {
            new() { Name = "ИСП-21" },
            new() { Name = "ИСП-22" }
        };

        var students = new List<Student>
        {
            new() { FullName = "Иванов Иван Иванович",   RecordBookNumber = "211001", Group = groups[0] },
            new() { FullName = "Петров Пётр Сергеевич",  RecordBookNumber = "211002", Group = groups[0] },
            new() { FullName = "Сидорова Анна Олеговна", RecordBookNumber = "221001", Group = groups[1] },
            new() { FullName = "Козлов Дмитрий Ильич",   RecordBookNumber = "221002", Group = groups[1] }
        };

        var today = DateTime.Today;
        var works = new List<LabWork>
        {
            new() { Title = "Лаб. работа 1. Основы SQL",  Description = "Простые выборки и фильтрация", Group = groups[0], DueDate = today.AddDays(7) },
            new() { Title = "Лаб. работа 2. JOIN-запросы", Description = "Соединения таблиц",            Group = groups[0], DueDate = today.AddDays(-3) },
            new() { Title = "Лаб. работа 1. Основы SQL",  Description = "Простые выборки и фильтрация", Group = groups[1], DueDate = today.AddDays(7) }
        };

        var users = new List<User>
        {
            new() { Login = "admin",   PasswordHash = AuthService.Hash("admin123"),   FullName = "Администратор системы",     Role = UserRole.Admin },
            new() { Login = "teacher", PasswordHash = AuthService.Hash("teacher123"), FullName = "Смирнова Елена Викторовна", Role = UserRole.Teacher },
            new() { Login = "student", PasswordHash = AuthService.Hash("student123"), FullName = "Иванов Иван Иванович",      Role = UserRole.Student, Student = students[0] }
        };

        db.Groups.AddRange(groups);
        db.Students.AddRange(students);
        db.LabWorks.AddRange(works);
        db.Users.AddRange(users);
        db.SaveChanges(); // получаем реальные Id для внешних ключей

        var teacher = users.First(u => u.Role == UserRole.Teacher);
        db.TeacherGroups.AddRange(new[]
        {
            new TeacherGroup { TeacherUserId = teacher.Id, GroupId = groups[0].Id },
            new TeacherGroup { TeacherUserId = teacher.Id, GroupId = groups[1].Id }
        });

        // Пара готовых сдач для демонстрации отчётов и аудита
        db.Submissions.AddRange(new[]
        {
            new Submission
            {
                StudentId = students[0].Id, LabWorkId = works[0].Id,
                Status = (byte)SubmissionStatus.Accepted, Grade = 5,
                Comment = "Отличная работа",
                SubmittedAt = DateTime.UtcNow.AddDays(-2),
                GradedAt = DateTime.UtcNow.AddDays(-1),
                UpdatedByUserId = teacher.Id
            },
            new Submission
            {
                StudentId = students[1].Id, LabWorkId = works[0].Id,
                Status = (byte)SubmissionStatus.OnReview,
                SubmittedAt = DateTime.UtcNow,
                UpdatedByUserId = teacher.Id
            }
        });

        db.SaveChanges();
    }
}
