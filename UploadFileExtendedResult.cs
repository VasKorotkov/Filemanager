using AntivirusService.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace FileManagerService.Models
{
    public class UploadFileExtendedResult
    {
        public string Url { get; set; }
        public string Key { get; set; }
        public string ScanCode { get; set; }
        public AVTargetAction ResultAction { get; set; }
    }
}
