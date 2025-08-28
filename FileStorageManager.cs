using FileManagerService.ConfigurationModels;
using FileManagerService.Errors;
using FileManagerService.Exceptions;
using FileManagerService.Models;
using FileManagerService.Utils;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Unicore.Functional;

namespace FileManagerService.Managers
{
    public class FileStorageManager
    {
        private const int MinChunkSize = 1;
        private const int MaxChunkSize = 128 * 1024 * 1024;
        private const string UploadedFilesPathPart = "files";
        private const string TrustedStorageFilesPart = "files";
        private const string StatisticFilesPathPart = "filedates";
        //в оригинале было stat.ini, но в клинере ищется stat.txt
        private const string StatisticFileName = "stat.ini";
        private const string MetainfoFileName = "metainf.json";
        private const string ContentPseudonymFileName = "content";

        private readonly ILogger<FileStorageManager> _logger;
        private readonly IOptionsMonitor<FileManagerConfiguration> _config;

        //todo не нравится мне эта зацепленность на состояние елси когда-нибудь схема хранилища меняться будет выкосить это чудо
        private string CurrentTimeStampDirectory { get; }
        //todo не нравится мне эта зацепленность на состояние елси когда-нибудь схема хранилища меняться будет выкосить это чудо
        private DateTime CurrentTimestamp { get; }

        private static string CreateTimeTmpPath(DateTime time)
            => Path.Combine(time.Year.ToString("0000"), time.Month.ToString("00"),
                time.Day.ToString("00"), time.Hour.ToString("00"), time.Minute.ToString("00"));

        public FileStorageManager(ILogger<FileStorageManager> logger, IOptionsMonitor<FileManagerConfiguration> config)
        {
            _logger = logger;
            _config = config;
            if (_config.CurrentValue.ChunkSize < MinChunkSize)
            {
                throw new ArgumentException("chunkSize < MinChunkSize");
            }
            if (_config.CurrentValue.ChunkSize > MaxChunkSize)
            {
                throw new ArgumentException("chunkSize > MaxChunkSize");
            }
            CurrentTimeStampDirectory = CreateTimeTmpPath(DateTime.Now);
            CurrentTimestamp = DateTime.UtcNow;
        }

        public async Task<Either<UploadError, CreatedFileInfo>> CreateFile(Stream stream, string fileName, string key = null)
        {
            try
            {
                var createdInfo = await CreateFileCore(FileStorageCategory.Temp, stream, fileName, key);
                _logger.LogDebug($"Save file: {fileName} to Temp store: {createdInfo.FilePath}");
                return createdInfo;
            }
            catch (FileStorageException e)
            {
                _logger.LogError(e, $"Conflict: {e.Error} ({fileName})");
                return new UploadError($"{e.Error} ({fileName})");
            }
        }

        public string GetKeyByName(FileStorageCategory category, string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                throw new ArgumentNullException(nameof(name));
            }

            var key = InvalidateKeyAndName(name, null);
            return key;
        }

        public Task<string> CreateStatisticFileAsync(string content, string fileName,
          string key = null, CancellationToken ct = default)
        {
            key = InvalidateKeyAndName(fileName, key);
            var filePath = Path.Combine(_config.CurrentValue.UploadedPath, StatisticFilesPathPart, CurrentTimeStampDirectory,
                key, StatisticFileName);
            using (var fs = IOTools.CreateFileStream(filePath, FileMode.CreateNew, FileAccess.Write))
            {
                //такая логика была в старом коде, но content всегда передавался null и как следствие ничего в файл не писалось
                //var buffer = await Task.Run(() => new UTF8Encoding(true).GetBytes(content), ct);
                //await fs.WriteAsync(buffer, 0, buffer.Length, ct);
            }
            return Task.FromResult(filePath);
        }

        public async Task<string> MoveFileAsync(FileStorageCategory sourceCategory, FileStorageCategory targetCategory,
            string fileName, string key = null, CancellationToken ct = default)
        {
            key = InvalidateKeyAndName(fileName, key);
            var sourceContentFilePath = CreateFilePath(sourceCategory, BuildPseudonymFileName(fileName), key);
            var targetContentFilePath = CreateFilePath(targetCategory, BuildPseudonymFileName(fileName), key);
            var sourceMetainfoPath = CreateFilePath(sourceCategory, MetainfoFileName, key);
            var targetMetainfoPath = CreateFilePath(targetCategory, MetainfoFileName, key);
            try
            {
                IOTools.OsMoveFile(sourceContentFilePath, targetContentFilePath);
                try
                {
                    IOTools.OsMoveFile(sourceMetainfoPath, targetMetainfoPath);
                    _logger.LogDebug($"Файл был перемещен нативными средствами ОС {sourceContentFilePath} в {targetContentFilePath}");
                    DeleteDirectoryFullSafeWithLog(sourceCategory, key);
                    return targetContentFilePath;
                }
                catch (IOException e)
                {
                    _logger.LogWarning(e, $"Не удалось переместить файл метаданных нативными средствами ОС {sourceMetainfoPath} в {targetMetainfoPath}");
                    IOTools.OsMoveFile(targetContentFilePath, sourceContentFilePath);
                }               
            }
            catch (IOException e)
            {
                //круто бы, конечно, проверять на хрезалт и отличать ошибки после еоторых имеет смысл продолжать и нет... Но оно стандартом неописано, а ОС-специфично
                _logger.LogWarning(e, $"Не удалось переместить файл нативными средствами ОС {sourceContentFilePath} в {targetContentFilePath}");
            }

            try
            {
                using (var input = IOTools.CreateFileStream(sourceContentFilePath, FileMode.Open, FileAccess.Read))
                using (var output = IOTools.CreateFileStream(targetContentFilePath, FileMode.CreateNew, FileAccess.Write))
                {
                    await input.CopyToAsync(output, _config.CurrentValue.ChunkSize, ct);
                }
                try
                {
                    using (var input = IOTools.CreateFileStream(sourceMetainfoPath, FileMode.Open, FileAccess.Read))
                    using (var output = IOTools.CreateFileStream(targetMetainfoPath, FileMode.CreateNew, FileAccess.Write))
                    {
                        await input.CopyToAsync(output, _config.CurrentValue.ChunkSize, ct);
                    }
                }
                catch (Exception e)
                {
                    _logger.LogWarning(e, $"Ошибка перемещения файла метаданных {sourceMetainfoPath} в {targetMetainfoPath}");
                    using (var input = IOTools.CreateFileStream(targetContentFilePath, FileMode.Open, FileAccess.Read))
                    using (var output = IOTools.CreateFileStream(sourceContentFilePath, FileMode.CreateNew, FileAccess.Write))
                    {
                        await input.CopyToAsync(output, _config.CurrentValue.ChunkSize, ct);
                    }
                    throw;
                }
            }
            catch (Exception e)
            {
                _logger.LogWarning(e, $"Ошибка перемещения файла {sourceContentFilePath} в {targetContentFilePath}");
                DeleteDirectoryFullSafeWithLog(targetCategory, key);
                throw;
            }
            DeleteDirectoryFullSafeWithLog(sourceCategory, key);
            return targetContentFilePath;
        }

        public Task DeleteDirectoryAsync(FileStorageCategory category, string fileName,
            string key = null, CancellationToken ct = default)
        {
            key = InvalidateKeyAndName(fileName, key);
            DeleteDirectoryCore(category, key);
            return Task.CompletedTask;
        }

        public Task<(string Name, Stream Body)> OpenStoredFileAsync(string key, CancellationToken ct = default)
            => OpenStoredFileAsync(FileStorageCategory.Uploaded, key, ct);

        private void DeleteDirectoryCore(FileStorageCategory category, string key)
        {
            switch (category)
            {
                case FileStorageCategory.Temp:
                    {
                        var path = CreateDirectoryPath(category, key);
                        IOTools.DeleteDirectory(path, true);
                        break;
                    }
                case FileStorageCategory.Uploaded:
                    {
                        var path = CreateDirectoryPath(category, key);
                        IOTools.DeleteDirectory(path, true);
                        break;
                    }
                case FileStorageCategory.Trusted:
                default:
                    throw new FileStorageException($"Unsupported {nameof(FileStorageCategory)} {category}");
            }
        }

        private void DeleteDirectoryFullSafeWithLog(FileStorageCategory category, string key)
        {
            try
            {
                DeleteDirectoryCore(category, key);
            }
            catch (Exception e)
            {
                _logger.LogWarning(e, $"Не удалось удалить файл категории {category} с ключом {key}");
            }
        }

        private string GenerateHash(string fileName) => SHA1.GetHash(fileName, CurrentTimestamp);

        private bool ValidateKey(string key)
        {
            if (key == null)
            {
                return false;
            }
            if (key.Length != 40)
            {
                return false;
            }
            //todo check avaliable symbols 0-9 A-F
            return true;
        }

        private string InvalidateKeyAndName(string fileName, string key, bool regenerate = false)
        {
            //todo mb here need just to getfileName
            if (!string.Equals(fileName, Path.GetFileName(fileName)))
            {
                throw new ArgumentException($"{fileName} is not a file name");
            }
            if (key == null)
            {
                return GenerateHash(fileName);
            }
            if (!ValidateKey(key))
            {
                throw new ArgumentException($"!ValidateKey(key) key: {key}");
            }
            if (regenerate && !string.Equals(key, GenerateHash(fileName)))
            {
                throw new ArgumentException("regenerate && !string.Equals(key, GenerateHash(fileName))");
            }
            return key;
        }

        private string CreateDirectoryPath(FileStorageCategory category, string key)
        {
            switch (category)
            {
                case FileStorageCategory.Temp:
                    return Path.Combine(_config.CurrentValue.TempPath, CurrentTimeStampDirectory, key);
                case FileStorageCategory.Uploaded:
                    return Path.Combine(_config.CurrentValue.UploadedPath, UploadedFilesPathPart, key.Substring(0, 2)
                        , key.Substring(2, 2), key.Substring(4, 36));
                case FileStorageCategory.Trusted:
                default:
                    throw new FileStorageException($"Unsupported {nameof(FileStorageCategory)} {category}");
            }
        }

        private string CreateFilePath(FileStorageCategory category, string fileName, string key)
            => Path.Combine(CreateDirectoryPath(category, key), fileName);

        private async Task<CreatedFileInfo> CreateFileCore(FileStorageCategory category, Stream stream, string fileName, string key = null, CancellationToken ct = default)
        {
            if (stream == null)
            {
                throw new ArgumentNullException(nameof(stream));
            }
            if (!stream.CanRead)
            {
                throw new ArgumentException("!stream.CanRead");
            }
            key = InvalidateKeyAndName(fileName, key);
            var filePath = CreateFilePath(category, BuildPseudonymFileName(fileName), key);
            if (File.Exists(filePath))
            {
                throw new FileStorageException("Please try again later", $"File already exist: {filePath}");
            }

            try
            {
                using var fs = IOTools.CreateFileStream(filePath, FileMode.CreateNew, FileAccess.Write);
                await stream.CopyToAsync(fs, _config.CurrentValue.ChunkSize, ct);
                var metainfo = JsonConvert.SerializeObject(new MetaInfoModel(fileName));
                await File.WriteAllTextAsync(CreateFilePath(category, MetainfoFileName, key), metainfo);
            }
            catch (Exception e)
            {
                _logger.LogWarning(e, $"Ошибка создания файла {fileName} ({filePath})");
                DeleteDirectoryFullSafeWithLog(category, key);
                throw;
            }

            return new CreatedFileInfo(filePath, key, stream.Length);
        }

        private Task<(string Name, Stream Body)> OpenStoredFileAsync(FileStorageCategory category,
            string key, CancellationToken ct = default)
        {
            _logger.LogDebug($"Fired {nameof(OpenStoredFileAsync)} with key {key}");
            if (!ValidateKey(key))
            {
                throw new FileStorageException("Wrong hash.");
            }
            _logger.LogDebug($"Key {key} validated successfully");

            var pathToFolder = CreateDirectoryPath(category, key);
            _logger.LogDebug($"Opening path: {pathToFolder}");

            var metadataFilePath = Path.Combine(pathToFolder, MetainfoFileName);

            return File.Exists(metadataFilePath) 
                ?
                OpenFileFromMetaInformation(metadataFilePath, pathToFolder)
                :
                OpenRawStoredFile(key, pathToFolder);
        }

        private async Task<(string Name, Stream Body)> OpenFileFromMetaInformation(string metadataFilePath, string pathToFolder)
        {
            var sourceFileName = await BuildFileNameFromMetadata(metadataFilePath);
            _logger.LogDebug($"SourceFileName built: {sourceFileName}");
            var fullSourceFilePath = Path.Combine(pathToFolder, sourceFileName);
            var fullStoredFilePath = $"{Path.Combine(pathToFolder, ContentPseudonymFileName)}{Path.GetExtension(sourceFileName)}";
            return (Name: Path.GetFileName(fullSourceFilePath), Body: (Stream)IOTools.CreateFileStream(fullStoredFilePath, FileMode.Open, FileAccess.Read));         
        }

        private Task<(string Name, Stream Body)> OpenRawStoredFile(string key, string pathToFolder)
        {
            string[] directoryFilePaths = null;
            try
            {
                directoryFilePaths = Directory.GetFiles(pathToFolder);
                _logger.LogDebug($"File pathes retrieved:\n{string.Join("\n", (directoryFilePaths ?? new string[0]))})\n");
            }
            catch (DirectoryNotFoundException e)
            {
                _logger.LogDebug(e, $"Для хэша {key} не найдена директория {pathToFolder}");
                throw new FileStorageException("Wrong hash.", "File not found", e);
            }
            if (directoryFilePaths == null || 0 >= directoryFilePaths.Length)
            {
                throw new FileStorageException("Wrong hash.", "File not found");
            }

            var fileName = Path.GetFileName(directoryFilePaths.FirstOrDefault());
            var fileStream = (Stream)IOTools.CreateFileStream(directoryFilePaths.FirstOrDefault(), FileMode.Open, FileAccess.Read);

            return Task.FromResult((Name: fileName, Body: fileStream));
        }

        private async Task<string> BuildFileNameFromMetadata(string metadataFilePath)
        {
            try
            {
                var metainfoString = await File.ReadAllTextAsync(metadataFilePath);
                var metainfo = JsonConvert.DeserializeObject<MetaInfoModel>(metainfoString);
                return metainfo != null ? metainfo.SourceFileName : string.Empty;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error reading file metainfo");
                return string.Empty;
            }
        }

        private string BuildPseudonymFileName(string rawName) => $"{ContentPseudonymFileName}{Path.GetExtension(rawName)}";
    }
}
