using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace FileManagerService.Exceptions
{
    public class OutOfStorageException : Exception
    {
        public OutOfStorageException() { }
        public OutOfStorageException(string message) : base(message) { }
        public OutOfStorageException(string message, Exception innerException) : base(message, innerException) { }
    }
}
