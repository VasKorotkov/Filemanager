using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Unicore.Functional.Errors;

namespace FileManagerService.Errors
{
    public class ScreenVideoError : Error
    {
        public string Message { get; }
        public ScreenVideoError(string message)
        {
            Message = message;
        }
    }

    public class ScreenVideoNotFoundError : ScreenVideoError
    {
        public ScreenVideoNotFoundError(string message) : base(message)
        {
        }
    }
}
