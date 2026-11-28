using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using WPFAccts.Models;
using WPFAccts.Services;

namespace WPFAccts.ViewModels;

public enum AuthMode { SignIn, Register, Reset }

public sealed class DirectoryViewModel(AccountService accounts) : INotifyPropertyChanged
{
    private UserAccount? _user;
    private AuthMode _mode;
    private string _status = "", _username = "", _displayName = "";
    private UserRole _selectedRole;

    public ObservableCollection<UserAccount> Users { get; } = [];
    public ObservableCollection<LoanApplication> Loans { get; } = [];
    public IReadOnlyList<UserRole> Roles { get; } = Enum.GetValues<UserRole>();
    public bool SignedIn => _user is not null;
    public bool SignedOut => !SignedIn;
    public bool CanAddUsers => _user?.Role == UserRole.Administrator;
    public bool CanReview { get; } = LoanReviewAccess.IsMember(LoanReviewAccess.ReviewerGroup);
    public string ReviewNote => CanReview ? "Double-click a status to edit. Enter saves the change." :
        $"View only. Members of {LoanReviewAccess.ReviewerGroup} can edit the status.";
    public string SessionLabel => _user is null ? "" : $"{_user.DisplayName}  ·  {_user.Role}";
    public bool CreatingCredentials => _mode == AuthMode.Register;
    public bool Resetting => _mode == AuthMode.Reset;
    public bool LoginMode => _mode == AuthMode.SignIn;
    public string AuthTitle => _mode switch { AuthMode.Register => "Create login credentials", AuthMode.Reset => "Reset password", _ => "Sign in" };
    public string AuthButton => CreatingCredentials ? "Create account" : AuthTitle;
    public string Status { get => _status; private set => Set(ref _status, value); }
    public string Username { get => _username; set => Set(ref _username, value); }
    public string DisplayName { get => _displayName; set => Set(ref _displayName, value); }
    public UserRole SelectedRole { get => _selectedRole; set => Set(ref _selectedRole, value); }

    public async Task PrepareSignIn()
    {
        Status = "Opening the local WCFAccts database…";
        try
        {
            await Task.Run(accounts.Initialize);
            Status = "";
        }
        catch (Exception ex) when (ex is SqlException or IOException or UnauthorizedAccessException
            or InvalidOperationException or JsonException or InvalidDataException)
        {
            Status = @"Could not initialize WCFAccts. Check Windows access to PHROSOFT\SQLEXPRESS and the old account file, then retry.";
        }
    }

    public void Navigate(AuthMode mode)
    {
        _mode = mode;
        DisplayName = ""; Status = "";
        Changed(nameof(CreatingCredentials)); Changed(nameof(Resetting)); Changed(nameof(LoginMode));
        Changed(nameof(AuthTitle)); Changed(nameof(AuthButton));
    }

    public bool Authenticate(string password)
    {
        if (Resetting)
        {
            Run(() =>
            {
                accounts.ResetPassword(Username, password);
                Navigate(AuthMode.SignIn);
                Status = "Password reset. Sign in with your new password.";
            });
            return false;
        }

        bool ok = Run(() =>
        {
            var user = CreatingCredentials ? accounts.Register(Username, DisplayName, password) : accounts.SignIn(Username, password);
            LoadLoans();
            var directory = accounts.GetDirectory();
            Users.Clear();
            foreach (var profile in directory) Users.Add(profile);
            SetSession(user);
            ResetFields();
        });
        if (!ok) { accounts.SignOut(); Users.Clear(); Loans.Clear(); }
        return ok;
    }

    public bool AddUser(string password) => Run(() =>
    {
        var profile = accounts.AddUser(Username, DisplayName, password, SelectedRole);
        Users.Add(profile);
        ResetFields();
        Status = $"Added {profile.DisplayName}.";
    });

    public string? IssueRecoveryCode(string? target)
    {
        string? code = null;
        Run(() => code = accounts.IssueRecoveryCode(target ?? _user?.Username ?? ""));
        return code;
    }

    public bool SaveStatus(LoanApplication loan, LoanStatus status) => Run(() =>
    {
        var revision = accounts.SaveStatus(loan, status);
        loan.Apply(status, revision);
        Status = $"Saved {loan.Number}.";
    });

    public void RefreshLoans() => Run(LoadLoans);

    private void LoadLoans()
    {
        var rows = accounts.GetLoans();
        Loans.Clear();
        foreach (var loan in rows) Loans.Add(loan);
    }

    public void SignOut()
    {
        accounts.SignOut();
        SetSession(null);
        Users.Clear(); Loans.Clear();
        ResetFields();
        Navigate(AuthMode.SignIn);
    }

    private void SetSession(UserAccount? user)
    {
        _user = user;
        Changed(nameof(SignedIn)); Changed(nameof(SignedOut)); Changed(nameof(CanAddUsers)); Changed(nameof(SessionLabel));
    }

    private void ResetFields()
    {
        Username = ""; DisplayName = ""; SelectedRole = UserRole.Viewer; Status = "";
    }

    private bool Run(Action action)
    {
        Status = "";
        try { action(); return true; }
        catch (SqlException) { Status = "Could not complete the operation in WCFAccts. Check the local SQL Server instance and retry."; }
        catch (InvalidOperationException ex) { Status = ex.Message; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        { Status = "Account storage could not be initialized. Check the legacy account file and folder access."; }
        return false;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void Changed([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value; Changed(name);
    }
}
