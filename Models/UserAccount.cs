namespace WPFAccts.Models;

public enum UserRole { Viewer, Administrator }

// Only these fields are available to the directory and its bindings.
public sealed record UserAccount(string Username, string DisplayName, UserRole Role, DateTimeOffset CreatedAt)
{
    public DateTime CreatedLocal => CreatedAt.LocalDateTime;
}
