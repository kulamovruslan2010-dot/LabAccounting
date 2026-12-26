namespace LabAccounting.Services;

/// <summary>Строка подключения и точка инициализации БД.</summary>
public static class Db
{
    /// <summary>
    /// LocalDB ставится вместе с Visual Studio ("SQL Server Express 2019 LocalDB").
    /// При использовании полноценного SQL Server Express замените сервер, например:
    /// "Server=.\SQLEXPRESS;Database=LabAccountingDb;Trusted_Connection=True;..."
    /// </summary>
    public const string ConnectionString =
        @"Server=(localdb)\MSSQLLocalDB;Database=LabAccountingDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True";

    public const string DatabaseName = "LabAccountingDb";

    public static void EnsureCreated() => Database.DatabaseInitializer.EnsureCreated();
}
