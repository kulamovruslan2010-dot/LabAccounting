namespace LabAccounting.Models;

/// <summary>Учётная запись пользователя системы (админ, преподаватель или студент).</summary>
public class User
{
    public int Id { get; set; }
    public string Login { get; set; } = string.Empty;
    /// <summary>SHA-256 хеш пароля в hex-строке.</summary>
    public string PasswordHash { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    /// <summary>Для роли "студент" — ссылка на запись студента.</summary>
    public int? StudentId { get; set; }
    public bool IsActive { get; set; } = true;

    public Student Student { get; set; }
}
