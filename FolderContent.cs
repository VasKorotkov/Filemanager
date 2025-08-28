using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace FileManagerService.Models
{
    public class FolderContent
    {
        public static FolderContent CreateFolder(string name)
            => new FolderContent { contentType = "folder", contentName = name };
        public static FolderContent CreateFile(string name)
            => new FolderContent { contentType = "file", contentName = name };

        /// <summary>
        ///     MIME тип
        /// </summary>
        public string contentType { get; set; }

        /// <summary>
        ///     Название
        /// </summary>
        public string contentName { get; set; }
    }
}
