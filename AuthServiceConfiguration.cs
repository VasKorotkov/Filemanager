using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace FileManagerService.ConfigurationModels
{
    public enum AuthModes
    {
        None,
        Jwt,
        Windows
    }

    public class AuthServiceConfiguration
    {
        public string Users { get; set; }
        public string Operators { get; set; }
        public string Administrators { get; set; }
        /// <summary>
        /// Для Jwt авторизации, если сервис запущен в соответствующем режиме
        /// </summary>
        public string ServerSecret { get; set; }
        /// <summary>
        /// Режим работы сервиса: выбранный способ авторизации будет применен
        /// ко всем методам, помеченным [Authorize]
        /// </summary>
        public AuthModes AuthMode { get; set; }       

        public IEnumerable<string> GetUsersList() => Users?.Split(';', StringSplitOptions.RemoveEmptyEntries) ?? Enumerable.Empty<string>();
        public IEnumerable<string> GetOperatorsList() => Operators?.Split(';', StringSplitOptions.RemoveEmptyEntries) ?? Enumerable.Empty<string>();
        public IEnumerable<string> GetAdministratorsList() => Administrators?.Split(';', StringSplitOptions.RemoveEmptyEntries) ?? Enumerable.Empty<string>();
    }
}
