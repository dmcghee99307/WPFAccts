# WPFAccts

Open `WPFAccts.sln` and press **F5** to launch the .NET 10 WPF sample. The sign-in form appears first. Sign in with your existing account or choose **Create login credentials**. Successful sign-in opens **Loan applications**. The **Account directory** tab contains user management and recovery codes.

## SQL Express setup

The app uses Dapper and Microsoft.Data.SqlClient. It connects to **PHROSOFT\SQLEXPRESS** with the current Windows identity and opens **WCFAccts**. The app username and password authenticate the user within WPFAccts. Windows authentication controls the connection to SQL Server.

On first launch the Windows identity running setup needs permission to create the database, or a DBA can pre-create an empty `WCFAccts` database and grant schema creation rights there. SQL Express places the database files in its configured data directories. You can also initialize the same database from PowerShell in the project folder:

```powershell
dotnet run --project .\WPFAccts.csproj -- --initialize-database
```

Initialization creates these tables once:

| Table | Purpose |
| --- | --- |
| `dbo.Accounts` | Directory profiles, roles, salted PBKDF2-SHA256 password hashes, single-use recovery code hashes and credential versions. |
| `dbo.LoanApplications` | Loan amounts, applicants, statuses and a SQL Server row version for concurrent edits. |
| `dbo.SchemaVersions` | Tracks completion of schema creation, seed data and account import. |

The initializer seeds two loan applications and imports existing account profiles and password hashes from `%LOCALAPPDATA%\WPFAccts\accounts.json` for the Windows account performing first setup. The schema, seed and import commit together. A failed migration can be retried after correcting the error. The old JSON file is retained as a backup. Subsequent changes are stored in SQL Server. For a new, empty account directory, the first registered user becomes administrator and later registrations receive the Viewer role.

To verify in SQL Server Management Studio, choose Windows Authentication, connect to `PHROSOFT\SQLEXPRESS`, and run:

```sql
USE [WCFAccts];
SELECT DB_NAME() AS DatabaseName, SUSER_SNAME() AS WindowsLogin;
SELECT Number, Applicant, Amount, Status FROM dbo.LoanApplications ORDER BY Number;
SELECT COUNT(*) AS AccountCount FROM dbo.Accounts;
```

## Password reset

While signed in, choose **Account directory → Get my recovery code** and store the code privately. At the sign-in screen choose **Reset password**, enter the username, code and new password, then sign in again. Each code works once. Issuing a replacement invalidates the previous code. An authenticated directory administrator can select a user and choose **Issue code for selected user** if that user has lost their code. Create a recovery code for the first administrator while its password is known.

## Trace the workflow

- In `MainWindow.xaml`, the sign-in form binds to `DirectoryViewModel`. The loan and directory tabs become visible after authentication.
- In `Services/AccountService.cs`, Dapper parameterizes user input. Account registration serializes the first-administrator decision. A reset replaces the salt and password hash, consumes the recovery code, and invalidates existing sessions for subsequent database operations.
- Signed-in users can view loans. The local Windows group `LoanReviewers` grants status editing independently of directory roles. Double-click a status or press **F2**, choose a value, and press **Enter** to save. **Esc** cancels. A conflicting save asks you to refresh. Updates persist across restarts.
- In `Data/LocalDatabase.cs` and `Data/Schema.sql`, trace how Windows authentication, database initialization and legacy import work. This desktop interview sample relies on trusted Windows users with direct database access.
