using System.Windows;
using System.Windows.Controls;
using WPFAccts.Models;
using WPFAccts.Services;
using WPFAccts.ViewModels;

namespace WPFAccts;

public partial class MainWindow : Window
{
    private readonly DirectoryViewModel _model;
    public MainWindow() : this(new AccountService(App.DataFolder)) { }

    public MainWindow(AccountService accounts)
    {
        InitializeComponent();
        DataContext = _model = new DirectoryViewModel(accounts);
        ContentRendered += PrepareSignIn;
    }

    private async void PrepareSignIn(object? sender, EventArgs e)
    {
        ContentRendered -= PrepareSignIn;
        AuthForm.IsEnabled = false;
        try { await _model.PrepareSignIn(); }
        finally { AuthForm.IsEnabled = true; LoginName.Focus(); }
    }

    private void Navigate(AuthMode mode)
    {
        LoginPassword.Clear();
     
        _model.Navigate(mode);
        LoginName.Focus();
    }

    private void Register(object sender, RoutedEventArgs e) => Navigate(AuthMode.Register);
    private void Reset(object sender, RoutedEventArgs e) => Navigate(AuthMode.Reset);
    private void Login(object sender, RoutedEventArgs e) => Navigate(AuthMode.SignIn);

    private void Authenticate(object sender, RoutedEventArgs e)
    {
        if (_model.Authenticate(LoginPassword.Password))
            Pages.SelectedIndex = 0;
        LoginPassword.Clear();
        
    }

    private void SignOut(object sender, RoutedEventArgs e)
    {
        _model.SignOut();
        Pages.SelectedIndex = 0;
        LoginName.Focus();
    }

    private void AddUser(object sender, RoutedEventArgs e)
    {
        if (_model.AddUser(NewPassword.Password)) NewDisplay.Focus();
        NewPassword.Clear();
    }

    private void MyCode(object sender, RoutedEventArgs e) => ShowCode(null);

    private void SelectedCode(object sender, RoutedEventArgs e)
    {
        if (UserGrid.SelectedItem is UserAccount user) ShowCode(user.Username);
        else MessageBox.Show(this, "Select a user in the directory first.", "Recovery code");
    }

    private void ShowCode(string? target)
    {
        string? code = _model.IssueRecoveryCode(target);
        if (code is null) return;
        var panel = new StackPanel { Margin = new Thickness(20) };
        panel.Children.Add(new TextBlock { Text = $"Save this single-use code for {target ?? "your account"}. It replaces any previous code.", TextWrapping = TextWrapping.Wrap });
        var field = new TextBox { Text = code, IsReadOnly = true, Margin = new Thickness(0, 10, 0, 10) };
        panel.Children.Add(field);
        var close = new Button { Content = "Done", IsDefault = true, HorizontalAlignment = HorizontalAlignment.Right };
        panel.Children.Add(close);
        var dialog = new Window { Title = "Password recovery code", Content = panel, Owner = this,
            Width = 420, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        close.Click += (_, _) => dialog.Close();
        dialog.ShowDialog();
        field.Clear();
    }
}
