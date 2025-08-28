using FileManagerService.ConfigurationModels;
using FileManagerService.Errors;
using FileManagerService.Extensions;
using FileManagerService.Managers;
using FileManagerService.Utils;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using System.Web;
using Unicore.Functional;

namespace FileManagerService.Controllers
{
    /// <summary>
    ///     Предоставляет API для получения записей экрана
    /// </summary>
    /// <response code="401">Пользователь не авторизован</response>
    /// <response code="403">Доступ запрещён</response>
    /// <response code="500">Ошибка сервиса</response>
    [Route("api/screenvideo")]
    [ApiController]
    public class ScreenVideoController : ControllerBase
    {
        private readonly ILogger<ScreenVideoController> _logger;
        private ScreenVideoStorageManager _screenVideoStorageManager;
        private readonly IOptionsMonitor<FileManagerConfiguration> _config;

        public ScreenVideoController(ILogger<ScreenVideoController> logger, ScreenVideoStorageManager screenVideoStorageManager, IOptionsMonitor<FileManagerConfiguration> config)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _screenVideoStorageManager = screenVideoStorageManager ?? throw new ArgumentNullException(nameof(screenVideoStorageManager));
        }

        /// <summary>
        ///     Получить список url к записям экрана по номеру обращения
        /// </summary>
        /// <param name="requestId">Номер обращения</param>
        /// <response code="200">Список url к записям экрана</response>
        /// <response code="409">Ошибка при получении списка папок</response>
        [Authorize]
        [HttpGet("all")]
        [ProducesResponseType(typeof(IEnumerable<string>), (int)HttpStatusCode.OK)]
        public IActionResult GetScreenVideos([Required]string requestId)
        {
            _logger.LogDebug("Started GET api/screenvideo/all");
            
            return _screenVideoStorageManager.GetFileList(requestId)
                    .Reduce(err => Enumerable.Empty<string>(), err => err is ScreenVideoNotFoundError)
                    .Map(fileList =>
                    {
                        _logger.LogDebug("Finished GET api/screenvideo/all");
                        fileList = fileList.Select(f => BuildFileUrl(f));
                        return (IActionResult)Ok(JsonConvert.SerializeObject(fileList));
                    })
                    .Reduce(err => StatusCode(StatusCodes.Status500InternalServerError));
        }

        /// <summary>
        ///     Получить запись экрана
        /// </summary>
        /// <param name="fileName">Название файла</param>
        /// <response code="200">Запись экрана</response>
        /// <response code="404">Файл не найден</response>
        [Authorize]
        [HttpGet("get")]
        public IActionResult GetFile([Required]string fileName)
        {
            _logger.LogDebug("Started GET api/screenvideo/get");

            fileName = Uri.UnescapeDataString(fileName);
            _logger.LogDebug($"Requested file: {fileName}");

            if (!ValidateBasePath(fileName, _config.CurrentValue.ScreenVideosPath))
            {
                return StatusCode(StatusCodes.Status403Forbidden, $"Requested path is forbidden");
            }

            return TryGetFileStream(fileName);
        }

        private bool ValidateBasePath(string fileName, string basePath)
        {
            basePath = basePath.EndsWith(Path.DirectorySeparatorChar) ? basePath : basePath + Path.DirectorySeparatorChar;
            return fileName.StartsWith(basePath);
        }

        private string BuildFileUrl(string fileName)
        {
            var uri = string.IsNullOrEmpty(_config.CurrentValue.LocalBaseUrl) ?
                new Uri($"{Request.Scheme}{Uri.SchemeDelimiter}{Request.Host}/api/screenvideo/get").AddQuery("fileName", fileName)
                :
                new Uri($"{_config.CurrentValue.LocalBaseUrl}/api/screenvideo/get").AddQuery("fileName", fileName);

            return uri.ToString();
        }

        private IActionResult TryGetFileStream(string fileName)
        {
            try
            {
                var fileStream = (Stream)IOTools.CreateFileStream(fileName, FileMode.Open, FileAccess.Read);
                IActionResult result = File(fileStream, Utils.Utils.GetMimeTypeByFileExtension(fileName));
                Response.Headers[HeaderNames.ContentDisposition] = new System.Net.Mime.ContentDisposition
                {
                    FileName = HttpUtility.UrlEncode(Path.GetFileName(fileName), Encoding.UTF8),
                    DispositionType = System.Net.Mime.DispositionTypeNames.Attachment,
                }.ToString();
                Response.ContentType = Utils.Utils.GetMimeTypeByFileExtension(fileName);

                _logger.LogDebug("Finished GET api/screenvideo/get");
                return result;
            }
            catch (FileNotFoundException ex)
            {
                _logger.LogError(ex, $"Error opening file {fileName}: file was not found");
                return StatusCode(StatusCodes.Status404NotFound, $"File not found");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error opening file {fileName}");
            }
            return StatusCode(StatusCodes.Status500InternalServerError);
        }
    }
}
