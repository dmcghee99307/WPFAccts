using System.Data;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dapper;
using Microsoft.Data.SqlClient;
using WPFAccts.Models;

namespace WPFAccts.Data;

public sealed class LocalDatabase
{
    public const string Server = @"PHROSOFT\SQLEXPRESS";
    public const string Name = "WCFAccts";
    private readonly string _directory;
    private readonly object _gate = new();
    private bool _initialized;

    public LocalDatabase(string directory) => _directory = directory;

    private static SqlConnection Connect(string database)
    {
        var settings = new SqlConnectionStringBuilder
        {
            DataSource = Server, InitialCatalog = database, IntegratedSecurity = true,
            TrustServerCertificate = true, ConnectTimeout = 8, ApplicationName = "WPFAccts"
        };
        var connection = new SqlConnection(settings.ConnectionString);
        try { connection.Open(); return connection; }
        catch { connection.Dispose(); throw; }
    }

    public SqlConnection Open()
    {
        lock (_gate)
        {
            if (!_initialized)
            {
                Initialize();
                _initialized = true;
            }
        }
        return Connect(Name);
    }

    private void Initialize()
    {
        using (var master = Connect("master"))
        {
            if (master.ExecuteScalar<int>("SELECT COUNT(*) FROM sys.databases WHERE name = @Name", new { Name }) == 0)
            {
                master.Execute("""
                    DECLARE @lock int;
                    EXEC @lock = sys.sp_getapplock @Resource=N'WPFAccts.Create', @LockMode='Exclusive',
                        @LockOwner='Session', @LockTimeout=10000;
                    IF @lock < 0 THROW 50000, 'Could not lock database creation.', 1;
                    BEGIN TRY
                        IF DB_ID(N'WCFAccts') IS NULL
                            EXEC (N'CREATE DATABASE [WCFAccts]');
                    END TRY
                    BEGIN CATCH
                        EXEC sys.sp_releaseapplock @Resource=N'WPFAccts.Create', @LockOwner='Session';
                        THROW;
                    END CATCH;
                    EXEC sys.sp_releaseapplock @Resource=N'WPFAccts.Create', @LockOwner='Session';
                    """);
            }
        }

        using var db = Connect(Name);
        using var tx = db.BeginTransaction();
        db.Execute("""
            DECLARE @lock int;
            EXEC @lock=sys.sp_getapplock @Resource=N'WPFAccts.Schema', @LockMode='Exclusive',
                @LockOwner='Transaction', @LockTimeout=10000;
            IF @lock < 0 THROW 50001, 'Could not lock schema initialization.', 1;
            """, transaction: tx);
        if (db.ExecuteScalar<int>("SELECT IIF(OBJECT_ID(N'dbo.SchemaVersions', N'U') IS NULL, 0, 1)", transaction: tx) == 0)
        {
            using var stream = typeof(LocalDatabase).Assembly.GetManifestResourceStream("WPFAccts.Data.Schema.sql")
                ?? throw new InvalidOperationException("Database schema resource is missing.");
            using var reader = new StreamReader(stream);
            db.Execute(reader.ReadToEnd(), transaction: tx);
            ImportAccounts(db, tx);
        }
        else if (db.ExecuteScalar<int>("SELECT MAX(Version) FROM dbo.SchemaVersions", transaction: tx) != 1)
            throw new InvalidOperationException("This application does not support the installed WCFAccts schema.");
        tx.Commit();
    }

    private sealed record LegacyAccount(UserAccount Profile, byte[] Salt, byte[] Hash, int Iterations);

    private void ImportAccounts(SqlConnection db, SqlTransaction tx)
    {
        List<LegacyAccount>? accounts;
        try
        {
            using var file = File.OpenRead(Path.Combine(_directory, "accounts.json"));
            var options = new JsonSerializerOptions { Converters = { new JsonStringEnumConverter<UserRole>() } };
            accounts = JsonSerializer.Deserialize<List<LegacyAccount>>(file, options);
        }
        catch (FileNotFoundException) { return; }
        catch (DirectoryNotFoundException) { return; }

        if (accounts is not { Count: > 0 }) throw new InvalidDataException("Invalid legacy account file.");
        foreach (var account in accounts)
        {
            if (account?.Profile is not { } p || !Enum.IsDefined(p.Role) || string.IsNullOrWhiteSpace(p.Username)
                || string.IsNullOrWhiteSpace(p.DisplayName) || account.Iterations != 600000
                || account.Salt is not { Length: 16 } || account.Hash is not { Length: 32 })
                throw new InvalidDataException("Invalid legacy credential record.");
            db.Execute("""
                INSERT dbo.Accounts (Username, DisplayName, Role, CreatedAt, Salt, PasswordHash, Iterations)
                VALUES (@Username, @DisplayName, @Role, @CreatedAt, @Salt, @Hash, @Iterations)
                """, new { p.Username, p.DisplayName, p.Role, p.CreatedAt, account.Salt, account.Hash, account.Iterations }, tx);
        }
    }
}
