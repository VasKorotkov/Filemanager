using FileManagerService.ConfigurationModels;
using FileManagerService.Interfaces;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Security.Principal;
using System.Threading.Tasks;

namespace FileManagerService.Managers
{
    // todo: -> middleware
    public class AuthorizationManager : IAuthorizationManager
    {
        private IOptionsMonitor<AuthServiceConfiguration> _applicationConfiguration { get; }

        public AuthorizationManager(IOptionsMonitor<AuthServiceConfiguration> applicationConfiguration)
        {
            _applicationConfiguration = applicationConfiguration ?? throw new ArgumentNullException(nameof(applicationConfiguration));
        }

        public bool IsAdmin(IPrincipal user)
        {
            if (string.IsNullOrEmpty(_applicationConfiguration.CurrentValue.Administrators))
                return true;
            return user != null && _applicationConfiguration.CurrentValue.Administrators != null &&
                   _applicationConfiguration.CurrentValue.GetAdministratorsList().Any(user.IsInRole);
        }

        public bool IsOperator(IPrincipal user)
        {
            if (string.IsNullOrEmpty(_applicationConfiguration.CurrentValue.Operators))
                return true;
            return user != null && _applicationConfiguration.CurrentValue.Operators != null &&
                   _applicationConfiguration.CurrentValue.GetOperatorsList().Any(user.IsInRole);
        }

        public bool IsUser(IPrincipal user)
        {
            var users = _applicationConfiguration.CurrentValue.GetUsersList();
            if (users == null)
                return true;

            var allowedUsersRoleName = users.ToList();
            if (!allowedUsersRoleName.Any() || allowedUsersRoleName.Count == 1 && string.IsNullOrEmpty(allowedUsersRoleName.First()))
            {
                return true;
            }
            return user != null && allowedUsersRoleName.Any(user.IsInRole);
        }

        //todo раньше какой-то ад на эту тему был реализован, и в зависимости от того звался IsUser над юзером или реквестом, разный результат был
        public bool AreUsersEmpty => _applicationConfiguration.CurrentValue.GetUsersList().All(string.IsNullOrEmpty);
    }
}
