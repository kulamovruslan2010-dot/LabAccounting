using System.Security.Cryptography;
using System.Text;
using LabAccounting.Data;
using LabAccounting.Models;
using Microsoft.EntityFrameworkCore;

namespace LabAccounting.Services;

/// <summary>Авторизация по логину и паролю (пароль хранится как SHA-256 хеш).</summary>
public static class AuthService
{
    /// <summary>Текущий пользователь после успешного входа.</summary>
    public static User CurrentUser { get; private set; }

    public static User Login(string login, string password)
    {
        if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException("Введите логин и пароль.");

        using var db = new AppDbContext();

        var user = db.Users
            .Include(u => u.Student)
            .ThenInclude(s => s.Group)
            .FirstOrDefault(u => u.Login == login.Trim());

        if (user == null || !user.IsActive)
            throw new InvalidOperationException("Пользователь не найден или учётная запись отключена.");

        if (user.PasswordHash != Hash(password))
            throw new InvalidOperationException("Неверный пароль.");

        CurrentUser = user;
        return user;
    }

    /// <summary>Хеширование пароля (в БД хранится хеш, а не сам пароль).</summary>
    public static string Hash(string password)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(password));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
