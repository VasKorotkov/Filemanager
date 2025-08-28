using FileManagerService.Exceptions;
using FileManagerService.Utils;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace FileManagerService.Managers
{
    public class DirectFileStorageManager
    {
        private const int MinChunkSize = 1;
        private const int MaxChunkSize = 128 * 1024 * 1024;
        private readonly ILogger<DirectFileStorageManager> _logger;
        private readonly string _root;
        private readonly int _chunkSize;

        public DirectFileStorageManager(ILogger<DirectFileStorageManager> logger, string root, int chunkSize)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _root = Path.GetFullPath(root);
            if (chunkSize < MinChunkSize)
            {
                throw new ArgumentException("chunkSize < MinChunkSize");
            }
            if (chunkSize > MaxChunkSize)
            {
                throw new ArgumentException("chunkSize > MaxChunkSize");
            }
            _chunkSize = chunkSize;
        }

        private void DeleteFileFullSafeWithLog(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception e)
            {
                _logger.LogWarning(e, $"Не удалось удалить файл {path}");
            }
        }

        private string InvalidatePath(string path)
        {
            if (path == null)
            {
                throw new ArgumentNullException(nameof(path));
            }
            var fullPath = Path.GetFullPath(Path.Combine(_root, path.TrimStart('\\', '/')));
            if (!fullPath.StartsWith(_root, StringComparison.InvariantCultureIgnoreCase))
            {
                throw new OutOfStorageException($"Root: {_root}, Path: {fullPath}");
            }
            return fullPath;
        }

        public (IEnumerable<string> Directoties, IEnumerable<string> Files) EnumerateDirectory(string path)
        {
            var fullPath = InvalidatePath(path);
            var directory = new DirectoryInfo(fullPath);
            return (Directoties: directory.EnumerateDirectories().Select(di => di.Name),
                Files: directory.EnumerateFiles().Select(fi => fi.Name));
        }

        public void CreateDirectory(string path)
        {
            var fullPath = InvalidatePath(path);
            Directory.CreateDirectory(fullPath);
        }

        public void MoveDirectory(string sourcePath, string targetPath)
        {
            var sourceFullPath = InvalidatePath(sourcePath);
            var targetFullPath = InvalidatePath(targetPath);
            Directory.Move(sourceFullPath, targetFullPath);
        }

        public void DeleteDirectory(string path, bool recursive = false)
        {
            var fullPath = InvalidatePath(path);
            IOTools.DeleteDirectory(fullPath, recursive);
        }

        public async Task CreateFileAsync(string path, Stream body, bool createNew = true, CancellationToken ct = default)
        {
            var fullPath = InvalidatePath(path);
            if (body == null)
            {
                throw new ArgumentNullException(nameof(body));
            }
            if (!body.CanRead)
            {
                throw new ArgumentException("!body.CanRead");
            }
            if (createNew && File.Exists(fullPath))
            {
                throw new FileStorageException("File already exists.", $"File already exists: {fullPath}");
            }

            try
            {
                using (var fs = IOTools.CreateFileStream(fullPath, createNew ? FileMode.CreateNew : FileMode.Create, FileAccess.Write))
                {
                    await body.CopyToAsync(fs, _chunkSize, ct);
                }
            }
            catch (Exception e)
            {
                _logger.LogWarning(e, $"Ошибка создания файла {fullPath}");
                DeleteFileFullSafeWithLog(fullPath);
                throw;
            }
        }

        public Task<Stream> OpenFileAsync(string path, CancellationToken ct = default)
        {
            var fullPath = InvalidatePath(path);
            return Task.FromResult((Stream)IOTools.CreateFileStream(fullPath, FileMode.Open, FileAccess.Read));
        }

        public void DeleteFile(string path)
        {
            var fullPath = InvalidatePath(path);
            try
            {
                File.Delete(fullPath);
            }
            catch (DirectoryNotFoundException e)
            {
                _logger.LogDebug(e, $"Не удалось удалить файл {path}");
            }
        }
    }
}
