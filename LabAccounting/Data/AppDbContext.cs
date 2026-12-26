using LabAccounting.Models;
using LabAccounting.Services;
using Microsoft.EntityFrameworkCore;

namespace LabAccounting.Data;

/// <summary>
/// Контекст EF Core. Отображение настроено под таблицы, которые создаёт
/// T-SQL скрипт DatabaseInitializer (это же демонстрирует работу EF поверх готовой схемы).
/// </summary>
public class AppDbContext : DbContext
{
    public DbSet<Group> Groups => Set<Group>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<User> Users => Set<User>();
    public DbSet<LabWork> LabWorks => Set<LabWork>();
    public DbSet<Submission> Submissions => Set<Submission>();
    public DbSet<TeacherGroup> TeacherGroups => Set<TeacherGroup>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder.UseSqlServer(Db.ConnectionString);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Group>(e =>
        {
            e.ToTable("Groups");
            e.Property(x => x.Name).HasMaxLength(50).IsRequired();
        });

        modelBuilder.Entity<Student>(e =>
        {
            e.ToTable("Students");
            e.Property(x => x.FullName).HasMaxLength(150).IsRequired();
            e.Property(x => x.RecordBookNumber).HasMaxLength(20).IsRequired();
            e.HasOne(x => x.Group).WithMany(g => g.Students).HasForeignKey(x => x.GroupId);
            e.HasIndex(x => x.RecordBookNumber).IsUnique();
        });

        modelBuilder.Entity<User>(e =>
        {
            e.ToTable("Users");
            e.Property(x => x.Login).HasMaxLength(50).IsRequired();
            e.Property(x => x.PasswordHash).HasMaxLength(64).IsRequired();
            e.Property(x => x.FullName).HasMaxLength(150).IsRequired();
            e.Property(x => x.Role).HasConversion<byte>();
            e.HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentId);
            e.HasIndex(x => x.Login).IsUnique();
        });

        modelBuilder.Entity<LabWork>(e =>
        {
            e.ToTable("LabWorks");
            e.Property(x => x.Title).HasMaxLength(150).IsRequired();
            e.Property(x => x.Description).HasMaxLength(500);
            e.HasOne(x => x.Group).WithMany(g => g.LabWorks).HasForeignKey(x => x.GroupId);
        });

        modelBuilder.Entity<Submission>(e =>
        {
            e.ToTable("Submissions");
            e.Property(x => x.Comment).HasMaxLength(500);
            e.Property(x => x.Status).HasConversion<byte>();
            e.HasOne(x => x.Student).WithMany(s => s.Submissions).HasForeignKey(x => x.StudentId);
            e.HasOne(x => x.LabWork).WithMany(lw => lw.Submissions).HasForeignKey(x => x.LabWorkId);
            // Одна сдача на пару студент + работа — гарантируется и в БД (UQ), и в модели.
            e.HasIndex(x => new { x.StudentId, x.LabWorkId }).IsUnique();
        });

        modelBuilder.Entity<TeacherGroup>(e =>
        {
            e.ToTable("TeacherGroups");
            e.HasOne(x => x.Teacher).WithMany().HasForeignKey(x => x.TeacherUserId);
            e.HasOne(x => x.Group).WithMany().HasForeignKey(x => x.GroupId);
            e.HasIndex(x => new { x.TeacherUserId, x.GroupId }).IsUnique();
        });

        modelBuilder.Entity<AuditLog>(e =>
        {
            e.ToTable("AuditLog");
            e.HasOne(x => x.Submission).WithMany().HasForeignKey(x => x.SubmissionId);
            e.HasOne(x => x.ChangedBy).WithMany().HasForeignKey(x => x.ChangedByUserId);
        });
    }
}
