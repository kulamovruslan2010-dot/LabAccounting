using System.Windows;
using LabAccounting.Database;
using Microsoft.Data.SqlClient;

namespace LabAccounting;

/// <summary>
/// Точка входа приложения. Перед показом окна входа проверяет и,
/// при необходимости, создаёт базу данных (LocalDB).
/// </summary>
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            // Создание БД, схемы (таблиц, процедур, триггера, представлений) и демо-данных.
            Db.EnsureCreated();
        }
        catch (SqlException ex)
        {
            MessageBox.Show(
                "Не удалось подключиться к SQL Server (LocalDB).\n\n" +
                "Проверьте, что SQL Server Express LocalDB установлен: выполните в командной строке\n" +
                "    sqllocaldb info\n" +
                "Если список пуст — выполните:\n" +
                "    sqllocaldb create MSSQLLocalDB\n    sqllocaldb start MSSQLLocalDB\n\n" +
                "Текст ошибки:\n" + ex.Message,
                "Ошибка подключения к базе данных",
                MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
        }
    }
}
