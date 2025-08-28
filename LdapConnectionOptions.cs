namespace FileManagerService.ConfigurationModels
{
    public class LdapConnectionOptions
    {
        public string FullDomainName { get; set; } = default!;

        public string Server { get; set; } = default!;

        public int Port { get; set; }

        public string? Login { get; set; }

        public string? Password { get; set; }
    }
}
