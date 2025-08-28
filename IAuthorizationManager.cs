using System.Security.Principal;

namespace FileManagerService.Interfaces
{
    public interface IAuthorizationManager
    {
        bool AreUsersEmpty { get; }

        bool IsAdmin(IPrincipal user);
        bool IsOperator(IPrincipal user);
        bool IsUser(IPrincipal user);
    }
}