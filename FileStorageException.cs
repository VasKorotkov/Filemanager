using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace FileManagerService.Exceptions
{
    public class FileStorageException : Exception
    {
        public string Error { get; }
        public FileStorageException(string error) : this(error, error) { }
        public FileStorageException(string error, string message) : this(error, message, null) { }
        public FileStorageException(string error, string message, Exception innerException) : base(message, innerException)
        {
            Error = error;
        }
        public override string Message => $"{base.Message}, Error: {Error}";
    }
}
