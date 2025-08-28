using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace FileManagerService.Models
{
    public class UploadResult
    {
        public string Message { get; }
        public UploadResult(string message)
        {
            Message = message;
        }
    }
}
