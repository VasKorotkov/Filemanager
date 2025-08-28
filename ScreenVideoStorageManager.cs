using FileManagerService.ConfigurationModels;
using FileManagerService.Errors;
using FileManagerService.Exceptions;
using FileManagerService.Factories;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Unicore.Functional;

namespace FileManagerService.Managers
{
    public class ScreenVideoStorageManager
    {
        private readonly IOptionsMonitor<FileManagerConfiguration> _config;
        private readonly ILogger<ScreenVideoStorageManager> _logger;
        private readonly DirectFileStorageManagerFactory _fileStorageManagerFactory;

        public ScreenVideoStorageManager(IOptionsMonitor<FileManagerConfiguration> config,
                                         ILogger<ScreenVideoStorageManager> logger,
                                         DirectFileStorageManagerFactory fileStorageManagerFactory)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _fileStorageManagerFactory = fileStorageManagerFactory ?? throw new ArgumentNullException(nameof(fileStorageManagerFactory));
        }

        public Either<ScreenVideoError, IEnumerable<string>> GetFileList(string folderName)
        {
            try
            {
                return Directory.GetFiles(Path.Combine(_config.CurrentValue.ScreenVideosPath, folderName));
            }
            catch (IOException ex) when (!(ex is DirectoryNotFoundException))
            {
                _logger.LogError(ex, $"Requested path is invalid");
                return new ScreenVideoError($"Requested path is invalid");
            }
            catch (DirectoryNotFoundException ex)
            {
                _logger.LogError(ex, $"Requested folder was not found");
                return new ScreenVideoNotFoundError($"Requested folder was not found");
            }
        }

        public async Task<Either<ScreenVideoError, Stream>> GetFile(string fileName)
        {
            var fileStorageManager = _fileStorageManagerFactory.Create(root: _config.CurrentValue.ScreenVideosPath);
            try
            {
                return await fileStorageManager.OpenFileAsync(fileName);
            }
            catch (IOException ex) when (!(ex is FileNotFoundException))
            {
                _logger.LogError(ex, $"Unable to read file: IOException");
                return new ScreenVideoError($"Unable to read file: IOException");
            }
            catch (FileNotFoundException ex)
            {
                _logger.LogError(ex, $"Requested file was not found");
                return new ScreenVideoNotFoundError($"File was not found");
            }
            catch (Exception ex) when (ex is ArgumentException || ex is OutOfStorageException)
            {
                _logger.LogError(ex, $"Unable to read file");
                return new ScreenVideoError($"Unable to read file");
            }
        }
    }
}
