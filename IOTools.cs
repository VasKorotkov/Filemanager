using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace FileManagerService.Utils
{
    // todo: refactor
    public class IOTools
    {
        public static void OsMoveFile(string srcFile, string dstFile)
        {
            if (!File.Exists(srcFile))
            {
                throw new FileNotFoundException($"File not found {srcFile}");
            }
            CreateDir(Path.GetDirectoryName(dstFile));
            File.Move(srcFile, dstFile);
        }

        public static FileStream CreateFileStream(string filePath,
            FileMode fileMode,
            FileAccess access = FileAccess.ReadWrite,
            FileShare share = FileShare.Read)
        {
            switch (fileMode)
            {
                case FileMode.Append:
                case FileMode.Create:
                case FileMode.CreateNew:
                case FileMode.OpenOrCreate when access == FileAccess.Write || access == FileAccess.ReadWrite:
                case FileMode.Truncate:
                    var dirPath = Path.GetDirectoryName(filePath);
                    Directory.CreateDirectory(dirPath);
                    break;
            }

            return new FileStream(filePath, fileMode, access, share);
        }

        public static bool DeleteDirectory(string path, bool recursive = false)
        {
            try
            {
                Directory.Delete(path, recursive);
                return true;
            }
            catch (DirectoryNotFoundException)
            {
                return false;
            }
        }

        public static bool CreateDir(string path)
        {
            try
            {
                if (Directory.Exists(path))
                {
                    return true;
                }
                Directory.CreateDirectory(path);
            }
            catch
            {
                return false;
            }
            return true;
        }

        public static bool CreateFile(string path, string fileName, string data)
        {
            try
            {
                string fullPath = Path.Combine(path, fileName);
                if (File.Exists(fullPath))
                {
                    return false;
                }

                CreateDir(path);

                using (FileStream fs = File.Create(fullPath))
                {
                    Byte[] info = new UTF8Encoding(true).GetBytes(data);
                    fs.Write(info, 0, info.Length);
                }
            }

            catch (Exception ex)
            {
                return false;
            }
            return true;
        }

        public static bool SafeDelDir(string path)
        {
            try
            {
                if (Directory.Exists(path))
                {
                    Directory.Delete(path, true);
                }
            }
            catch (Exception ex)
            {
                return false;
            }
            return true;
        }

        public static long DirSize(DirectoryInfo d)
        {
            long Size = 0;
            FileInfo[] fis = d.GetFiles();
            foreach (FileInfo fi in fis)
            {
                Size += fi.Length;
            }
            DirectoryInfo[] dis = d.GetDirectories();
            foreach (DirectoryInfo di in dis)
            {
                Size += DirSize(di);
            }
            return (Size);
        }
    }
}
