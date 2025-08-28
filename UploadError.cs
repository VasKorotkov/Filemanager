using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Unicore.Functional.Errors;

namespace FileManagerService.Errors
{
    public class UploadError : Error
    {
        public string Message { get; }
        public UploadError(string message)
        {
            Message = message;
        }
    }
}
