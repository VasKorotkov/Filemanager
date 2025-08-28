using Newtonsoft.Json;

namespace FileManagerService.Models
{
    public class MetaInfoModel
    {
        [JsonConstructor]
        public MetaInfoModel(string sourceFileName)
        {
            SourceFileName = sourceFileName;
        }

        public string SourceFileName { get; }
    }
}
