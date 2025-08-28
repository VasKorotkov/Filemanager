using FileManagerService.Exceptions;
using FileManagerService.Factories;
using FileManagerService.Interfaces;
using FileManagerService.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Net.Http.Headers;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Policy;
using System.Threading.Tasks;

namespace FileManagerService.Controllers
{
    /// <summary>
    ///     Предоставляет API для работы с файлами в Trusted хранилище
    /// </summary>
    /// <response code="401">Пользователь не авторизован</response>
    /// <response code="403">Доступ запрещён</response>
    /// <response code="500">Ошибка сервиса</response>
    [Route("api/trusted/[controller]")]
    [ApiController]
    public class FileController : ControllerBase
    {
        private readonly ILogger<FileController> _logger;
        private readonly IAuthorizationManager _authorizationManager;
        private readonly DirectFileStorageManagerFactory _directFileStorageManagerFactory;

        public FileController(ILogger<FileController> logger,
                              IAuthorizationManager authorizationManager,
                              DirectFileStorageManagerFactory directFileStorageManagerFactory)
        {
            _logger = logger;
            _authorizationManager = authorizationManager;
            _directFileStorageManagerFactory = directFileStorageManagerFactory;
        }

        /// <summary>
        ///     Получить файл
        /// </summary>
        /// <param name="filePath">Путь к файлу</param>
        /// <response code="200">Запрошенный файл</response>
        /// <response code="409">Ошибка при получении файла</response>
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> GetFile([Required]string filePath)
        {
            _logger.LogDebug($"Started {nameof(GetFile)}");

            if (!_authorizationManager.IsAdmin(User) && !_authorizationManager.IsOperator(User))
            {
                _logger.LogWarning($"{nameof(GetFile)} 401 - Unauthorized: Access is denied due to invalid credentials.");
                return new UnauthorizedObjectResult("Access is denied due to invalid credentials.");
            }

            try
            {
                var fileStorageManager = _directFileStorageManagerFactory.Create(FileStorageCategory.Trusted);

                var stream = await fileStorageManager.OpenFileAsync(filePath);

                var result = File(stream, Utils.Utils.GetMimeTypeByFileExtension(filePath));
                var contentHeader = $"{System.Net.Mime.DispositionTypeNames.Attachment}; filename=\"{WebUtility.UrlEncode(Path.GetFileName(filePath))}\"";
                _logger.LogDebug($"Trying to set ContentDisposition header for file {filePath}: [{contentHeader}]");

                Response.Headers[HeaderNames.ContentDisposition] = contentHeader;

                _logger.LogDebug($"Finished {nameof(GetFile)}");
                return result;
            }
            catch (Exception e) when (e is OutOfStorageException || e is DirectoryNotFoundException)
            {           
                _logger.LogError(e, $"{nameof(GetFile)} Folder: {filePath} can't found.");
                return StatusCode(StatusCodes.Status409Conflict, $"{filePath} not found.");
            }
            catch (Exception e)
            {
                _logger.LogError(e, $"{nameof(GetFile)} Can't download file.");
                return StatusCode(StatusCodes.Status409Conflict, $"Can't download file." + " Exception message: {e.Message}");
            }
        }

        /// <summary>
        ///     Загрузить файл
        /// </summary>
        /// <param name="folder">Путь к папке</param>
        /// <param name="files">Список файлов</param>
        /// <remarks>
        ///     Записывает файл из httpRequest.Files в поддиректорию доверенного хранилища, вычитывает относительный путь до поддиректории как "folder" из любого источника httpRequest.Params
        /// </remarks>
        /// <response code="200">Файл загружен</response>
        /// <response code="409">Ошибка при загрузке файла</response>
        [Authorize]
        [HttpPost]
        public async Task<IActionResult> PostFile([FromForm]string folder, [FromForm(Name = "file")]IList<IFormFile> files)
        {
            _logger.LogDebug("Started POST api/trusted/file .");

            if (!_authorizationManager.IsAdmin(User))
            {
                _logger.LogWarning("POST api/trusted/file . 401 - Unauthorized: Access is denied due to invalid credentials.");
                return new UnauthorizedObjectResult("Access is denied due to invalid credentials.");
            }          

            _logger.LogDebug($"Files count: {files.Count}");
            if (files.Count != 1)
            {
                _logger.LogError($"{nameof(PostFile)} Should be one file in request");
                return BadRequest("Should be one file in request");
            }

            var a = Request.Form.Files;

            var file = files.First();
            var filePath = file.FileName;

            try
            {
                var fileName = Path.GetFileName(filePath);
                var fullPath = Path.Combine(folder, fileName);
                var fileStorageManager = _directFileStorageManagerFactory.Create(FileStorageCategory.Trusted);
                await fileStorageManager.CreateFileAsync(fullPath, file.OpenReadStream());
                _logger.LogInformation("Save file in trusted zone: " + fileName);
            }
            catch (FileStorageException e)
            {
                _logger.LogError(e, "Can't save file");
                return StatusCode(StatusCodes.Status409Conflict, $"Can't save file. {e.Error}");
            }
            catch (Exception e)
            {
                _logger.LogError(e, "POST api/trusted/file . " + "Can't save file. ");
                return StatusCode(StatusCodes.Status409Conflict, $"Can't save file. Exception message: {e.Message}");
            }

            _logger.LogDebug("Finished POST api/trusted/file .");
            return Ok("File uploaded");
        }

        /// <summary>
        ///     Загрузить файл
        /// </summary>
        /// <param name="path">Путь к папке</param>
        /// <param name="files">Список файлов</param>
        /// <remarks>
        ///     Записывает файл из httpRequest.Files в указаный путь в доверенном хранилище, вычитывает относительный путь как "path" из любого источника httpRequest.Params
        /// </remarks>
        /// <response code="200">Файл загружен</response>
        /// <response code="409">Ошибка при загрузке файла</response>
        [Authorize]
        [HttpPut]
        public async Task<IActionResult> PutFile([FromForm]string path, [FromForm(Name = "file")]IList<IFormFile> files)
        {
            _logger.LogDebug("Started PUT api/trusted/file .");

            if (!_authorizationManager.IsAdmin(User))
            {
                _logger.LogWarning($"{nameof(PutFile)} 401 - Unauthorized: Access is denied due to invalid credentials.");
                return new UnauthorizedObjectResult("Access is denied due to invalid credentials.");
            }
     
            if (files.Count != 1)
            {
                _logger.LogError("PUT api/trusted/file . " + "Should be one file in request");
                return BadRequest( "Should be one file in request");
            }

            var file = files.First();

            try
            {
                var fileStorageManager = _directFileStorageManagerFactory.Create(FileStorageCategory.Trusted);
                await fileStorageManager.CreateFileAsync(path, file.OpenReadStream(), false);
                _logger.LogDebug($"Save file in trusted zone: {path}");

                _logger.LogDebug("Finished PUT api/trusted/file .");
                return Ok("Successful operation.");
            }
            catch (Exception e)
            {
                _logger.LogError(e, "PUT api/trusted/file . Can't put new file.");
                return StatusCode(StatusCodes.Status409Conflict, $"Can't PUT file. Exception message: {e.Message}");
            }
        }

        /// <summary>
        ///     Удалить файл
        /// </summary>
        /// <param name="filePath">Путь к файлу</param>
        /// <remarks>
        ///     Удаляет файл из доверенного хранилища, вычитывает относительный путь до файла как "filePath" из любого источника httpRequest.Params
        /// </remarks>
        /// <response code="200">Файл удалён</response>
        /// <response code="409">Ошибка при удалении файла</response>
        [Authorize]
        [HttpDelete]
        public IActionResult DeleteFile([Required]string filePath)
        {
            _logger.LogDebug("Started DELETE api/trusted/file .");

            if (!_authorizationManager.IsAdmin(User))
            {
                _logger.LogWarning($"{nameof(DeleteFile)} 401 - Unauthorized: Access is denied due to invalid credentials.");
                return new UnauthorizedObjectResult("Access is denied due to invalid credentials.");
            }

            try
            {
                var fileStorageManager = _directFileStorageManagerFactory.Create(FileStorageCategory.Trusted);
                fileStorageManager.DeleteFile(filePath);

                _logger.LogDebug("Finished DELETE api/trusted/file .");
                return Ok("File deleted.");
            }
            catch (Exception e)
            {
                _logger.LogError(e, "DELETE api/trusted/file . Can't delete folder.");
                return StatusCode(StatusCodes.Status409Conflict, $"Can't delete folder. Exception message: {e.Message}");
            }
        }
    }
}