using AntivirusService;
using AntivirusService.ConfigurationModels;
using AntivirusService.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace FileManagerService.Factories
{
    public class AVServiceFactory
    {
        private readonly IOptionsMonitor<AntivirusConfiguration> _config;
        private readonly ILogger<ICAP> _iCapLogger;
        private readonly ILogger<CmdAVService> _cmdLogger;
        private readonly CmdExecutor _cmdExecutor;
        private readonly ProcessExecutor _processExecutor;

        public AVServiceFactory(IOptionsMonitor<AntivirusConfiguration> config,
                                ILogger<ICAP> iCapLogger,
                                ILogger<CmdAVService> cmdLogger,
                                CmdExecutor cmdExecutor,
                                ProcessExecutor processExecutor)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _iCapLogger = iCapLogger ?? throw new ArgumentNullException(nameof(iCapLogger));
            _cmdLogger = cmdLogger ?? throw new ArgumentNullException(nameof(cmdLogger));
            _cmdExecutor = cmdExecutor ?? throw new ArgumentNullException(nameof(cmdExecutor));
            _processExecutor = processExecutor ?? throw new ArgumentNullException(nameof(processExecutor));
        }

        public IAVService Create(string fileId)
        {
            var config = _config.CurrentValue;        

            switch (config.AntivirusMode)
            {
                case AntivirusMode.ICAP:
                    if (config.SkipScan)
                    {
                        return new EmptyAVService(config.ICapConfiguration.SkipScanAVServiceResultProvider);
                    }
                    return new ICAPAVService(_iCapLogger, config.ICapConfiguration.ChunkSize, config.ICapConfiguration.Servers);
                case AntivirusMode.Local:
                    if (config.SkipScan)
                    {
                        return new EmptyAVService(config.LocalAVConfiguration.SkipScanAVServiceResultProvider);
                    }
                    var fileNamePattern = config.LocalAVConfiguration.TargetFilePathParameter;
                    var timeout = config.LocalAVConfiguration.CmdTimeout.HasValue ? TimeSpan.FromSeconds(config.LocalAVConfiguration.CmdTimeout.Value) : (TimeSpan?)null;
                    var command = config.LocalAVConfiguration.Command;
                    if (!string.IsNullOrEmpty(command))
                    {
                        return new CmdAVService(_cmdLogger,
                                                timeout,
                                                LocalAVConfiguration.TimeoutAVResultCode,
                                                _cmdExecutor,
                                                fileName => command.Replace(fileNamePattern, $"\"{Path.GetFullPath(fileName)}\""),
                                                fileId);
                    }
                    var process = config.LocalAVConfiguration.Process;
                    var parameters = config.LocalAVConfiguration.ProcessCommandParameters;
                    return new CmdAVService(_cmdLogger,
                                            timeout,
                                            LocalAVConfiguration.TimeoutAVResultCode,
                                            _processExecutor,
                                            process,
                                            fileName => parameters.Replace(fileNamePattern, $"\"{Path.GetFullPath(fileName)}\""),
                                            fileId);
                default:
                    throw new InvalidOperationException($"Unknown av config object {_config.CurrentValue.AntivirusMode}");
            }
        }
    }
}
