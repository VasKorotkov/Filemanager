namespace FileManagerService.ConfigurationModels
{
    public class FileManagerConfiguration
    {
        public string AllowedHosts { get; set; } = string.Empty;

        public string TrustedPath { get; set; }
        public string UploadedPath { get; set; }
        public string TempPath { get; set; }
        public string ScreenVideosPath { get; set; }
        public int ChunkSize { get; set; }
        public string BaseUrl { get; set; }
        public string AllowedForJwtBaseRoutes { get; set; } = "/api/uploaded";

        public string CredmanJwtAppName { get; set; }
        public string CredmanJwtSecretName { get; set; } = "Password";
        public string LocalBaseUrl { get; set; }
    }
}
