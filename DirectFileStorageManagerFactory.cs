using FileManagerService.ConfigurationModels;
using FileManagerService.Managers;
using FileManagerService.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace FileManagerService.Factories
{
    public class DirectFileStorageManagerFactory
    {
        private readonly ILogger<DirectFileStorageManager> _logger;
        private readonly IOptionsMonitor<FileManagerConfiguration> _config;

        public DirectFileStorageManagerFactory(IOptionsMonitor<FileManagerConfiguration> config, ILogger<DirectFileStorageManager> logger)
        {
            _config = config;
            _logger = logger;
        }

        public DirectFileStorageManager Create(FileStorageCategory category) => new DirectFileStorageManager(_logger, GetRoot(category), _config.CurrentValue.ChunkSize);

        public DirectFileStorageManager Create(string root) => new DirectFileStorageManager(_logger, root, _config.CurrentValue.ChunkSize);

        private string GetRoot(FileStorageCategory category)
        {
            //todo заменить на что-нить типо RootPathProvider
            switch (category)
            {
                case FileStorageCategory.Temp:
                    return _config.CurrentValue.TempPath;
                case FileStorageCategory.Uploaded:
                    return _config.CurrentValue.UploadedPath;
                case FileStorageCategory.Trusted:
                    return _config.CurrentValue.TrustedPath;
                default:
                    throw new InvalidOperationException($"Unknown categoty {category}");
            }
        }
    }
}
