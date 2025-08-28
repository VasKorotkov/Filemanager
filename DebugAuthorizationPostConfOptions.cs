using Microsoft.Extensions.Options;


namespace FileManagerService.ConfigurationModels
{
    public class DebugAuthorizationPostConfOptions : IPostConfigureOptions<DebugAuthorizationOptions>
    {
        public void PostConfigure(string name, DebugAuthorizationOptions options)
        {

        }
    }
}
