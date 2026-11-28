using System.Security;
using System.Security.Principal;

namespace WPFAccts.Services;

internal static class LoanReviewAccess
{
    internal static string ReviewerGroup => $@"{Environment.MachineName}\LoanReviewers";

    internal static bool IsMember(string group)
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var sid = (SecurityIdentifier)new NTAccount(group).Translate(typeof(SecurityIdentifier));
            return new WindowsPrincipal(identity).IsInRole(sid);
        }
        catch (SystemException ex) when (ex is IdentityNotMappedException or SecurityException
            or UnauthorizedAccessException || ex.GetType() == typeof(SystemException))
        {
            // A missing group or unavailable Windows account lookup leaves the grid viewable.
            return false;
        }
    }
}
