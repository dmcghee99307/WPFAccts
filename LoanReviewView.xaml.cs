using System.Windows;
using System.Windows.Controls;
using WPFAccts.Models;
using WPFAccts.ViewModels;

namespace WPFAccts;

public partial class LoanReviewView : UserControl
{
    public LoanReviewView()
    {
        InitializeComponent();
        StatusColumn.IsReadOnly = true;
        DataContextChanged += (_, e) => StatusColumn.IsReadOnly = e.NewValue is not DirectoryViewModel { CanReview: true };
    }

    public static IReadOnlyList<LoanStatus> Statuses { get; } = Enum.GetValues<LoanStatus>();

    private void Refresh(object sender, RoutedEventArgs e) => ((DirectoryViewModel)DataContext).RefreshLoans();

    private void SaveEdit(object sender, DataGridCellEditEndingEventArgs e)
    {
        if (e.EditAction != DataGridEditAction.Commit || e.Column != StatusColumn ||
            e.Row.Item is not LoanApplication loan || e.EditingElement is not ContentPresenter presenter) return;
        var editor = (ComboBox)presenter.ContentTemplate.FindName("StatusEditor", presenter);
        if (editor.SelectedItem is LoanStatus selected && selected != loan.Status)
            ((DirectoryViewModel)DataContext).SaveStatus(loan, selected);
    }
}
