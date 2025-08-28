using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using AntivirusService;
using AntivirusService.ConfigurationModels;
using AntivirusService.Models;
using FileManagerService.ConfigurationModels;
using FileManagerService.Exceptions;
using FileManagerService.Factories;
using FileManagerService.Interfaces;
using FileManagerService.Managers;
using FileManagerService.Models;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Unicore.Functional;

namespace FileManagerService.Controllers
{
    /// <summary>
    ///     Предоставляет API для работы с файлами
    /// </summary>
    /// <response code="401">Пользователь не авторизован</response>
    /// <response code="403">Доступ запрещён</response>
    /// <response code="500">Ошибка сервиса</response>
    [Route("api/[controller]")]
    [ApiController]
    public class UploadedController : ControllerBase
    {
        private readonly ILogger<UploadedController> _logger;
        private readonly IAuthorizationManager _authorizationManager;
        private readonly UploadManager _uploadManager;
        private readonly IOptionsMonitor<UploadConfiguration> _uploadConfig;
        private readonly IOptionsMonitor<FileManagerConfiguration> _fileConfig;
        private readonly FileStorageManager _fileStorageManager;

        public UploadedController(ILogger<UploadedController> logger,
                                  IAuthorizationManager authorizationManager,
                                  UploadManager uploadManager,
                                  IOptionsMonitor<UploadConfiguration> uploadConfig,
                                  IOptionsMonitor<FileManagerConfiguration> fileConfig,
                                  FileStorageManager fileStorageManager)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _authorizationManager = authorizationManager   ?? throw new ArgumentNullException(nameof(authorizationManager));
            _uploadManager = uploadManager                 ?? throw new ArgumentNullException(nameof(uploadManager));
            _uploadConfig = uploadConfig                   ?? throw new ArgumentNullException(nameof(uploadConfig));
            _fileConfig = fileConfig ?? throw new ArgumentNullException(nameof(fileConfig));
            _fileStorageManager = fileStorageManager       ?? throw new ArgumentNullException(nameof(fileStorageManager));
        }

        /// <summary>
        ///     Загружает файл в соответствующее по результатам проверки АВ хранилище
        /// </summary>
        /// <param name="files">Список файлов</param>
        /// <response code="200">Файл загружен</response>
        /// <response code="409">Ошибка при загрузке файла</response>
        /// <response code="413">Файл слишком большой</response>
        [Authorize]
        [HttpPost("file")]
        public async Task<IActionResult> PostFile([FromForm(Name = "file")]IList<IFormFile> files, [FromQuery] bool returnLocalUrl)
        {
            _logger.LogDebug($"Started {nameof(PostFile)}");

            //todo middleware and attributes
            if (!_authorizationManager.AreUsersEmpty && !_authorizationManager.IsAdmin(User) && !_authorizationManager.IsOperator(User))
            {
                _logger.LogWarning($"{nameof(PostFile)} 401 - Unauthorized: Access is denied due to invalid credentials.");
                return new UnauthorizedObjectResult("Access is denied due to invalid credentials.");
            }
            if (files.Count != 1)
            {
                _logger.LogError($"{nameof(PostFile)} Should be one file in request");
                return BadRequest("Should be one file in request");
            }

            var file = files.First();
            var fileName = Path.GetFileName(file.FileName);
            if (file.Length > _uploadConfig.CurrentValue.MaxUploadableFileLength)
            {
                _logger.LogError($"{nameof(PostFile)} conflict. File too large {fileName}");
                return StatusCode(StatusCodes.Status413RequestEntityTooLarge, $"File too large");
            }

            var result = (await _uploadManager.UploadFile(files.First().OpenReadStream(), fileName, returnLocalUrl ? BuildLocalBaseUrl(): BuildBaseUrl(), key: null))
                .Map(uploadResult => StatusCode(StatusCodes.Status200OK, uploadResult.Message))
                .Reduce(uploadErr => StatusCode(StatusCodes.Status409Conflict, uploadErr.Message));

            _logger.LogDebug($"Finished POST api/uploaded/file. Response Code: {result.StatusCode}, Response body: {result.Value.ToString()}");
            return result;
        }

        /// <summary>
        ///     Получить файл
        /// </summary>
        /// <param name="hash">Хеш-сумма</param>
        /// <param name="filename">Имя файла</param>
        /// <response code="200">Запрошенный файл</response>
        /// <response code="409">Ошибка при получении файла</response>
        [HttpGet("file/{hash}/{filename}")]
        [ApiExplorerSettings(IgnoreApi = true)]
        public Task<IActionResult> GetFile(string hash, string filename)
        {
            return GetFile(hash);
        }

        /// <summary>
        ///     Получить файл по хеш-сумме
        /// </summary>
        /// <param name="hash">Хеш-сумма</param>
        /// <remarks>
        ///     Достает файл из хранилища (сначала ищет в доверенном, потом в не-доверенном)
        /// </remarks>
        /// <response code="200">Запрошенный файл</response>
        /// <response code="409">Ошибка при получении файла</response>
        [HttpGet("file/{hash}")]
        public async Task<IActionResult> GetFile(string hash)
        {
            _logger.LogDebug($"Starteded {nameof(GetFile)} with {nameof(hash)}={hash}");

            if (!_authorizationManager.IsUser(User) && !_authorizationManager.IsAdmin(User) && !_authorizationManager.IsOperator(User))
            {
                _logger.LogWarning($"{nameof(PostFile)} 401 - Unauthorized: Access is denied due to invalid credentials.");
                return new UnauthorizedObjectResult("Access is denied due to invalid credentials.");
            }

            try
            {
                var (fileName, stream) = await _fileStorageManager.OpenStoredFileAsync(hash);
                _logger.LogDebug($"Filestream for key {hash} built successfully");

                var result = File(stream, Utils.Utils.GetMimeTypeByFileExtension(fileName));

                var contentHeader = $"{System.Net.Mime.DispositionTypeNames.Attachment}; filename=\"{WebUtility.UrlEncode(Path.GetFileName(fileName))}\"";
                _logger.LogDebug($"Trying to set ContentDisposition header for key {hash}: [{contentHeader}]");

                Response.Headers[HeaderNames.ContentDisposition] = contentHeader;

                if (Utils.Utils.IsAudioFile(fileName))
                {
                    Response.Headers.Add(HeaderNames.ContentRange, new ContentRangeHeaderValue(0, stream.Length - 1, stream.Length).ToString());
                    Response.Headers.Add(HeaderNames.AcceptRanges, "bytes");
                }

                _logger.LogDebug($"Finished {nameof(GetFile)} for key {hash}");
                return result;
            }
            catch (FileStorageException e)
            {
                _logger.LogError(e, "GET api/uploaded/file . Bad request.");
                return StatusCode(StatusCodes.Status409Conflict, e.Error);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"GET api/uploaded/file . Can't download with hash: {hash}");
                return StatusCode(StatusCodes.Status409Conflict, "Can't download. Internal conflict");
            }
        }

        private string BuildBaseUrl() => $"{_fileConfig.CurrentValue.BaseUrl}/api/uploaded/file";
        
        private string BuildLocalBaseUrl() => $"{_fileConfig.CurrentValue.LocalBaseUrl}/api/uploaded/file";
    }
}