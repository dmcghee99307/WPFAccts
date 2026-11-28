using System.Windows;
using System.Windows.Controls;

namespace WPFAccts.Controls;

public partial class PasswordEntry : UserControl
{
    public PasswordEntry()
    {
        InitializeComponent();
        IsVisibleChanged += (_, _) => { if (!IsVisible) Clear(); };
    }

    private bool Showing => Revealed.Visibility == Visibility.Visible;
    public string Password => Showing ? Revealed.Text : Masked.Password;

    private void TogglePassword(object sender, RoutedEventArgs e)
    {
        if (Showing)
        {
            Masked.Password = Revealed.Text;
            SetShowing(false);
            Masked.Focus();
        }
        else
        {
            Revealed.Text = Masked.Password;
            Masked.Clear();
            SetShowing(true);
            Revealed.Focus();
            Revealed.CaretIndex = Revealed.Text.Length;
        }
    }

    public void Clear()
    {
        Masked.Clear();
        SetShowing(false);
    }

    private void SetShowing(bool show)
    {
        if (!show) Revealed.Clear();
        Revealed.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        Masked.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
        Caption.Target = show ? Revealed : Masked;
        LinkText.Text = show ? "Hide password" : "Show password";
    }
}
