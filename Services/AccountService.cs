using System.Data;
using System.Security.Cryptography;
using System.Text;
using Dapper;
using Microsoft.Data.SqlClient;
using WPFAccts.Data;
using WPFAccts.Models;

namespace WPFAccts.Services;

public sealed class AccountService(string directory)
{
    private const int Iterations = 600_000;
    private readonly LocalDatabase _database = new(directory);
    private string? _username;
    private Guid _version;

    private sealed class StoredUser
    {
        public string Username { get; set; } = "";
        public string DisplayName { get; set; } = "";
        public UserRole Role { get; set; }
        public DateTimeOffset CreatedAt { get; set; }
        public byte[] Salt { get; set; } = [];
        public byte[] PasswordHash { get; set; } = [];
        public int Iterations { get; set; }
        public Guid CredentialVersion { get; set; }
        public UserAccount Profile => new(Username, DisplayName, Role, CreatedAt);
    }

    public void Initialize()
    {
        using var db = _database.Open();
    }

    public UserAccount SignIn(string username, string password)
    {
        SignOut();
        using var db = _database.Open();
        var user = db.QuerySingleOrDefault<StoredUser>("""
            SELECT Username, DisplayName, Role, CreatedAt, Salt, PasswordHash, Iterations, CredentialVersion
            FROM dbo.Accounts WHERE Username=@Username
            """, new { Username = username.Trim() });
        if (user is null || !CryptographicOperations.FixedTimeEquals(Hash(password, user.Salt, user.Iterations), user.PasswordHash))
            throw new InvalidOperationException("The username or password is incorrect.");
        _username = user.Username;
        _version = user.CredentialVersion;
        return user.Profile;
    }

    public void SignOut() { _username = null; _version = Guid.Empty; }

    private UserRole RequireSession(SqlConnection db, SqlTransaction? tx = null) =>
        db.QuerySingleOrDefault<UserRole?>("SELECT Role FROM dbo.Accounts WHERE Username=@Username AND CredentialVersion=@Version",
            new { Username = _username, Version = _version }, tx)
        ?? throw new InvalidOperationException("Please sign in again.");

    public IReadOnlyList<UserAccount> GetDirectory()
    {
        using var db = _database.Open();
        RequireSession(db);
        return db.Query<StoredUser>("SELECT Username,DisplayName,Role,CreatedAt FROM dbo.Accounts ORDER BY DisplayName,Username")
            .Select(row => row.Profile).ToList();
    }

    public UserAccount Register(string username, string displayName, string password) =>
        CreateUser(username, displayName, password, requestedRole: null);

    public UserAccount AddUser(string username, string displayName, string password, UserRole role) =>
        CreateUser(username, displayName, password, role);

    private UserAccount CreateUser(string username, string displayName, string password, UserRole? requestedRole)
    {
        username = username.Trim();
        displayName = displayName.Trim();
        if (username.Length is 0 or > 64 || displayName.Length is 0 or > 80)
            throw new InvalidOperationException("Enter a username (1–64 characters) and a display name (1–80 characters).");
        ValidatePassword(password);
        byte[] salt = RandomNumberGenerator.GetBytes(16);
        byte[] hash = Hash(password, salt, Iterations);
        using var db = _database.Open();
        using var tx = db.BeginTransaction(IsolationLevel.Serializable);
        UserRole role;
        if (requestedRole is { } selected)
        {
            if (RequireSession(db, tx) != UserRole.Administrator || !Enum.IsDefined(selected))
                throw new InvalidOperationException("An administrator must select a valid role.");
            role = selected;
        }
        else
        {
            int count = db.ExecuteScalar<int>("SELECT COUNT(*) FROM dbo.Accounts WITH (UPDLOCK,HOLDLOCK)", transaction: tx);
            role = count == 0 ? UserRole.Administrator : UserRole.Viewer;
        }
        var profile = new UserAccount(username, displayName, role, DateTimeOffset.UtcNow);
        var version = Guid.NewGuid();
        try
        {
            db.Execute("""
                INSERT dbo.Accounts (Username,DisplayName,Role,CreatedAt,Salt,PasswordHash,Iterations,CredentialVersion)
                VALUES (@Username,@DisplayName,@Role,@CreatedAt,@Salt,@Hash,@Iterations,@Version)
                """, new { profile.Username, profile.DisplayName, profile.Role, profile.CreatedAt, Salt = salt, Hash = hash, Iterations, Version = version }, tx);
            tx.Commit();
        }
        catch (SqlException e) when (e.Number is 2601 or 2627)
        {
            throw new InvalidOperationException("That username already exists.", e);
        }
        if (requestedRole is null) { _username = username; _version = version; }
        return profile;
    }

    public string IssueRecoveryCode(string username)
    {
        using var db = _database.Open();
        using var tx = db.BeginTransaction(IsolationLevel.RepeatableRead);
        var role = RequireSession(db, tx);
        if (role != UserRole.Administrator && !string.Equals(username, _username, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("You can only generate a code for your own account.");
        string code = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        if (db.Execute("UPDATE dbo.Accounts SET RecoveryHash=@Hash WHERE Username=@Username",
            new { Hash = CodeHash(code), Username = username }, tx) != 1)
            throw new InvalidOperationException("The account could not be found.");
        tx.Commit();
        return code;
    }

    public void ResetPassword(string username, string newPassword)
    {
        ValidatePassword(newPassword);

        byte[] salt = RandomNumberGenerator.GetBytes(16);
        byte[] passwordHash = Hash(newPassword, salt, Iterations);

        using var db = _database.Open();
        int changed = db.Execute("""
        UPDATE dbo.Accounts
        SET Salt              = @Salt,
            PasswordHash      = @PasswordHash,
            Iterations        = @Iterations,
            RecoveryHash      = NULL,
            ResetWindowsSid   = NULL,
            CredentialVersion = NEWID()
        WHERE Username = @Username
          AND ResetWindowsSid = SUSER_SID(ORIGINAL_LOGIN());
        """,
            new
            {
                Username = username.Trim(),
                Salt = salt,
                PasswordHash = passwordHash,
                Iterations
            });

        if (changed != 1)
            throw new InvalidOperationException(
                "This Windows login has no pending reset for that username.");
    }

    private static byte[] CodeHash(string code) =>
        SHA256.HashData(Encoding.ASCII.GetBytes(code.Trim().ToUpperInvariant()));

    private static byte[] Hash(string password, byte[] salt, int iterations) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, 32);

    private static void ValidatePassword(string password)
    {
        if (password.Length is < 12 or > 128 || string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException("Use a password of 12–128 characters that includes a non-space character.");
    }

    public List<LoanApplication> GetLoans()
    {
        using var db = _database.Open();
        RequireSession(db);
        return db.Query<LoanApplication>("SELECT Number,Applicant,Amount,Status,Revision FROM dbo.LoanApplications ORDER BY Number").AsList();
    }

    public byte[] SaveStatus(LoanApplication loan, LoanStatus status)
    {
        if (!LoanReviewAccess.IsMember(LoanReviewAccess.ReviewerGroup))
            throw new InvalidOperationException("LoanReviewers membership is required.");
        if (!Enum.IsDefined(status)) throw new InvalidOperationException("Choose a valid status.");
        using var db = _database.Open();
        using var tx = db.BeginTransaction(IsolationLevel.RepeatableRead);
        RequireSession(db, tx);
        var revision = db.QuerySingleOrDefault<byte[]>("""
            UPDATE dbo.LoanApplications SET Status=@Status OUTPUT inserted.Revision
            WHERE Number=@Number AND Revision=@Revision
            """, new { Status = status, loan.Number, loan.Revision }, tx)
            ?? throw new InvalidOperationException("Another edit changed this application. Refresh the loans and try again.");
        tx.Commit();
        return revision;
    }
}
