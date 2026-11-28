using System.ComponentModel;

namespace WPFAccts.Models;

public enum LoanStatus { Submitted, Reviewing, Approved, Declined }

public sealed class LoanApplication : INotifyPropertyChanged
{
    public string Number { get; private set; } = "";
    public string Applicant { get; private set; } = "";
    public decimal Amount { get; private set; }
    public LoanStatus Status { get; private set; }
    public byte[] Revision { get; private set; } = [];

    internal void Apply(LoanStatus status, byte[] revision)
    {
        Status = status;
        Revision = revision;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Status)));
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
