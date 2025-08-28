using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace FileManagerService.Models
{
    public class CreatedFileInfo
    {
        public string FilePath { get; }
        public string Hash { get; }
        public long FileLength { get; }

        public CreatedFileInfo(string tempFilePath, string hash, long fileLength)
        {
            FilePath = tempFilePath;
            Hash = hash;
            FileLength = fileLength;
        }
    }
}
