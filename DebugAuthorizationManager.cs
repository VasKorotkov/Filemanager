using FileManagerService.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Principal;
using System.Threading.Tasks;

namespace FileManagerService.Managers
{
    public class DebugAuthorizationManager : IAuthorizationManager
    {
        public bool AreUsersEmpty => false;

        public bool IsAdmin(IPrincipal user) => true;

        public bool IsOperator(IPrincipal user) => true;

        public bool IsUser(IPrincipal user) => true;
    }
}
