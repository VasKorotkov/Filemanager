using AntivirusService;
using AntivirusService.ConfigurationModels;
using AntivirusService.Models;
using FileManagerService.ConfigurationModels;
using FileManagerService.Errors;
using FileManagerService.Exceptions;
using FileManagerService.Factories;
using FileManagerService.Interfaces;
using FileManagerService.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Unicore.Functional;
using Unicore.Functional.Errors;

namespace FileManagerService.Managers
{
    public class UploadManager
    {
        private readonly ILogger<UploadManager> _logger;
        private readonly FileStorageManager _fileStorageService;
        private readonly IOptionsMonitor<AntivirusConfiguration> _antivirusConfig;
        private readonly AVServiceFactory _avServiceFactory;
        private readonly AVResultMapperFactory _avResultMapperFactory;

        public UploadManager(ILogger<UploadManager> logger,
                             FileStorageManager fileStorageService,
                             IOptionsMonitor<AntivirusConfiguration> antivirusConfig,
                             AVServiceFactory avServiceFactory,
                             AVResultMapperFactory avResultMapperFactory)
        {
            _fileStorageService = fileStorageService        ?? throw new ArgumentNullException(nameof(fileStorageService));
            _logger = logger                                ?? throw new ArgumentNullException(nameof(logger));
            _antivirusConfig = antivirusConfig              ?? throw new ArgumentNullException(nameof(antivirusConfig));
            _avServiceFactory = avServiceFactory            ?? throw new ArgumentNullException(nameof(avServiceFactory));
            _avResultMapperFactory = avResultMapperFactory  ?? throw new ArgumentNullException(nameof(avResultMapperFactory));
        }

        public async Task<Either<UploadError, UploadResult>> UploadFile(Stream fileStream, string fileName, string baseUrl, string key = null)
        {
            return await (await _fileStorageService.CreateFile(fileStream, fileName, key))
                .Map(createdFile => CheckFileAndDoAvAction(createdFile, fileName, baseUrl, isKeyPresented: key != null))
                .Reduce(err => Task.FromResult((Either<UploadError, UploadResult>)err));
        }     

        private async Task<Either<UploadError, UploadResult>> CheckFileAndDoAvAction(CreatedFileInfo createdFile, string fileName, string baseUrl, bool isKeyPresented)
        {
            try
            {
                var sw = new Stopwatch();
                sw.Restart();
                var antivirusResult = await CheckFile(createdFile.Hash, createdFile.FilePath);
                var avResultMapper = _avResultMapperFactory.Create();
                var avResultAction = avResultMapper.MapResult(antivirusResult);
                sw.Stop();
                LogScanResult(createdFile.Hash, createdFile.FilePath, antivirusResult, avResultAction, sw.Elapsed);

                _logger.LogInformation($"POST api/uploaded/file . AV result analysis complete: Suggested action: {antivirusResult}");
                string resultKey = null;
                switch (avResultAction)
                {
                    case AVTargetAction.DoNothing:
                        resultKey = createdFile.Hash;
                        break;
                    case AVTargetAction.MoveToTrusted:
                        try
                        {
                            await _fileStorageService.MoveFileAsync(FileStorageCategory.Temp, FileStorageCategory.Uploaded, fileName, createdFile.Hash);
                        }
                        catch (Exception e)
                        {
                            _logger.LogError(e, $"{nameof(UploadFile)}: Can't move file.");
                            return new UploadError($"{nameof(UploadFile)}: Internal conflict.");
                        }
                        await CreateStatisticFile(createdFile.FileLength, fileName, createdFile.Hash);

                        resultKey = createdFile.Hash;
                        break;
                    case AVTargetAction.TryRemove:
                        try
                        {
                            await _fileStorageService.DeleteDirectoryAsync(FileStorageCategory.Temp, fileName, createdFile.Hash);
                        }
                        catch (Exception e)
                        {
                            _logger.LogError(e, $"Error while deleting tmp file.", e);
                        }
                        break;
                    default:
                        _logger.LogWarning($"Internal error unknown target action: {createdFile.FilePath}");
                        return new UploadError($"Internal error unknown target action.");
                }

                var resultProvider = GetUploadedFactory(baseUrl);
                return resultProvider.CreateResult(resultKey, antivirusResult.Code, avResultAction, isKeyPresented);
            }
            catch (Exception e)
            {
                _logger.LogError(e, "POST api/uploaded/file . Internal error.");
                try
                {
                    await (_fileStorageService?.DeleteDirectoryAsync(FileStorageCategory.Temp, fileName, createdFile.Hash) ?? Task.CompletedTask);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "POST api/uploaded/file . Error while deleting tmp file.");
                }
                return new UploadError($"{nameof(UploadFile)}: Internal conflict.");
            }
        }

        private async Task<AVServiceResult> CheckFile(string hash, string filePath)
        {
            var antivirusService = _avServiceFactory.Create(hash);          
            var checkResult = await antivirusService.CheckFileAsync(filePath);
            _logger.LogInformation($"Virus check completed: {filePath}, Code: {checkResult.Code}, Description:{checkResult.Description}, Success:{checkResult.Success}");        
            return checkResult;
        }

        private async Task CreateStatisticFile(long contentLength, string fileName, string hash)
        {
            try
            {
                var statisticFilePath = await _fileStorageService.CreateStatisticFileAsync(contentLength.ToString(), fileName, hash);
                _logger.LogDebug($"{nameof(UploadFile)}: Create filedate ini in: {statisticFilePath}");
            }
            catch (Exception e)
            {
                _logger.LogWarning(e, "{nameof(UploadFile)}: Statistic file was not created.");
            }
        }

        private UploadedResultFactory GetUploadedFactory(string baseUrl)
        {
            var isExtendedResultEnabled = false;
            if (_antivirusConfig.CurrentValue.AntivirusMode == AntivirusMode.Local)
            {
                isExtendedResultEnabled = _antivirusConfig.CurrentValue.LocalAVConfiguration.ExtendingCodesReturning;
            }

            _logger.LogDebug($"Using baseUrl={baseUrl}");
            return new UploadedResultFactory(isExtendedResultEnabled, baseUrl, "File did not pass anti-virus scan.");
        }

        private void LogScanResult(string fileId, string tempFilePath, AVServiceResult checkResult, AVTargetAction targetAction, TimeSpan time)
        {
            var filePathForLogging = Path.GetFullPath(tempFilePath);
            var fileNameForLogging = Path.GetFileName(filePathForLogging);
            var codeForLogging = checkResult.Success.HasValue ? (checkResult.Success.Value ? "0" : "1") : checkResult.Code;
            var statusForLogging = targetAction == AVTargetAction.MoveToTrusted ? 0 : 1;
            var info = "Журналирование этапов проверки:"
                + Environment.NewLine + $"id: " + fileId
                + Environment.NewLine + $"step: " + "result"
                + Environment.NewLine + $"file: {fileNameForLogging}"
                + Environment.NewLine + $"path: {filePathForLogging}"
                + Environment.NewLine + $"waiting_time: {time.ToString("c")}"
                + Environment.NewLine + $"ant_status: {codeForLogging}"
                + Environment.NewLine + $"fileStatus: {statusForLogging}"
                + Environment.NewLine;
            _logger.LogInformation(info);
        }
    }
}
