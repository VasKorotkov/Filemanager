using FileManagerService.Exceptions;
using FileManagerService.Factories;
using FileManagerService.Interfaces;
using FileManagerService.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Linq;
using System.Net;

namespace FileManagerService.Controllers
{
    /// <summary>
    ///     Предоставляет API для работы с файловыми директориями
    /// </summary>
    /// <response code="401">Пользователь не авторизован</response>
    /// <response code="403">Доступ запрещён</response>
    /// <response code="500">Ошибка сервиса</response>
    [Route("api/trusted/[controller]")]
    [ApiController]
    public class FolderController : ControllerBase
    {
        private readonly ILogger<FolderController> _logger;
        private readonly IAuthorizationManager _authorizationManager;
        private readonly DirectFileStorageManagerFactory _directFileStorageManagerFactory;

        public FolderController(ILogger<FolderController> logger, IAuthorizationManager authorizationManager, DirectFileStorageManagerFactory directFileStorageManagerFactory)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _authorizationManager = authorizationManager ?? throw new ArgumentNullException(nameof(authorizationManager));
            _directFileStorageManagerFactory = directFileStorageManagerFactory ?? throw new ArgumentNullException(nameof(directFileStorageManagerFactory));
        }


        /// <summary>
        ///     Получить список подпапок и файлов директории в доверенном хранилище
        /// </summary>
        /// <param name="folder">Путь к папке</param>
        /// <remarks>
        ///     Получает список подпапок и файлов директории в доверенном хранилище, вычитывает относительный путь до папки как "folder" из любого источника httpRequest.Params
        /// </remarks>
        /// <response code="200">Список FolderContent и FileContent</response>
        /// <response code="409">Ошибка при получении списка папок</response>
        [Authorize]
        [HttpGet]
        [ProducesResponseType(typeof(List<FolderContent>), (int)HttpStatusCode.OK)]
        public IActionResult GetFolder([Required]string folder)
        {
            _logger.LogDebug("Started GET api/trusted/folder .");

            if (!_authorizationManager.IsAdmin(User) && !_authorizationManager.IsOperator(User))
            {
                _logger.LogWarning("GET api/trusted/folder . 401 - Unauthorized: Access is denied due to invalid credentials.");
                return Unauthorized("Access is denied due to invalid credentials.");
            }           

            _logger.LogDebug("GET api/trusted/folder . Folder: " + folder);

            try
            {
                var result = new List<FolderContent>();

                var fileStorageManager = _directFileStorageManagerFactory.Create(FileStorageCategory.Trusted);
                try
                {
                    var (directories, files) = fileStorageManager.EnumerateDirectory(folder);
                    result.AddRange(directories.Select(FolderContent.CreateFolder));
                    result.AddRange(files.Select(FolderContent.CreateFile));
                }
                catch (OutOfStorageException e)
                {
                    _logger.LogError($"GET api/trusted/folder . Folder: {folder} can't found.", e);
                    return  StatusCode(StatusCodes.Status409Conflict, $"{folder} not found.");
                }
                catch (DirectoryNotFoundException e)
                {
                    _logger.LogError($"GET api/trusted/folder . Folder: {folder} can't found.", e);
                    return  StatusCode(StatusCodes.Status409Conflict, $"{folder} not found.");
                }

                _logger.LogDebug($"GET api/trusted/folder . DIR: {result}");
                _logger.LogDebug("Finished GET api/trusted/folder .");

                return Ok(result);
            }
            catch (Exception e)
            {
                _logger.LogError("GET api/trusted/folder . Can't get folder content. ", e);
                return  StatusCode(StatusCodes.Status409Conflict, $"Can't get folder content. Exception message: {e.Message}");
            }
        }

        /// <summary>
        ///      Создать папку в доверенном хранилище
        /// </summary>
        /// <param name="folder">Путь к папке/param>
        /// <remarks>
        ///     Создает папку в доверенном хранилище, вычитывает относительный путь до папки как "folder" из любого источника httpRequest.Params
        /// </remarks>
        /// <response code="200">Папка создана</response>
        /// <response code="409">Ошибка при создании папки</response>
        [Authorize]
        [HttpPost]
        public IActionResult PostFolder([FromForm]string folder)
        {
            _logger.LogDebug("Started POST api/trusted/folder .");

            if (!_authorizationManager.IsAdmin(User))
            {
                _logger.LogWarning("POST api/trusted/folder . 401 - Unauthorized: Access is denied due to invalid credentials.");
                return Unauthorized("Access is denied due to invalid credentials.");
            }
            _logger.LogDebug($"POST api/trusted/folder . Folder: {folder}");

            try
            {
                var fileStorageManager = _directFileStorageManagerFactory.Create(FileStorageCategory.Trusted);
                fileStorageManager.CreateDirectory(folder);

                _logger.LogDebug("Finished POST api/trusted/folder .");
                return Ok( "Folder created");
            }
            catch (Exception e)
            {
                _logger.LogError("POST api/trusted/folder . Can't create folder. ", e);
                return  StatusCode(StatusCodes.Status409Conflict, $"Can't create folder. " + "Exception message: {e.Message}");
            }
        }

        /// <summary>
        ///     Переместить папку из одного места доверенного хранилища в другое
        /// </summary>
        /// <param name="existedFolder">Путь к существующей папке</param>
        /// <param name="newFolder">Путь к новой папке</param>
        /// <remarks>
        ///     Перемещает папку из одного места доверенного хранилища в другое, вычитывает относительный путь до папки
        ///     источника как "existedFolder", а путь до папки назначения как "newFolder" из любого источника httpRequest.Params
        /// </remarks>
        /// <response code="200">Папка перемещена</response>
        /// <response code="409">Ошибка при перемещении папки</response>
        [Authorize]
        [HttpPut]
        public IActionResult PutFolder([FromForm]string existedFolder, [FromForm]string newFolder)
        {
            _logger.LogDebug("Started PUT api/trusted/folder .");

            if (!_authorizationManager.IsAdmin(User))
            {
                _logger.LogWarning("PUT api/trusted/folder . 401 - Unauthorized: Access is denied due to invalid credentials.");
                return Unauthorized("Access is denied due to invalid credentials.");
            }

            try
            {
                var fileStorageManager = _directFileStorageManagerFactory.Create(FileStorageCategory.Trusted);
                fileStorageManager.MoveDirectory(existedFolder, newFolder);

                _logger.LogDebug("Finished PUT api/trusted/folder .");
                return Ok( "Folder moved");
            }
            catch (Exception ex)
            {
                _logger.LogError($"PUT api/trusted/folder .Can't put folder. {existedFolder} to {newFolder}", ex);
                return  StatusCode(StatusCodes.Status409Conflict, "Can't put folder. " + "Exception message: " + ex.Message);
            }
        }

        /// <summary>
        ///     Удалить папку
        /// </summary>
        /// <param name="folder">Путь к папке</param>
        /// <remarks>
        ///     Удаляет папку из доверенного хранилища, вычитывает относительный путь до папки как "folder" из любого источника httpRequest.Params
        /// </remarks>
        /// <response code="200">Папка удалена</response>
        /// <response code="409">Ошибка при удалении папки</response>
        [Authorize]
        [HttpDelete]
        public IActionResult DeleteFolder(string folder)
        {
            _logger.LogDebug("Started DELETE api/trusted/folder .");

            if (!_authorizationManager.IsAdmin(User))
            {
                _logger.LogWarning("DELETE api/trusted/folder . 401 - Unauthorized: Access is denied due to invalid credentials.");
                return Unauthorized("Access is denied due to invalid credentials.");
            }

            try
            {
                var fileStorageManager = _directFileStorageManagerFactory.Create(FileStorageCategory.Trusted);
                fileStorageManager.DeleteDirectory(folder, true);

                _logger.LogWarning("Finished DELETE api/trusted/folder .");
                return Ok( "Folder deleted");
            }
            catch (Exception e)
            {
                _logger.LogError("DELETE api/trusted/folder . Can't delete. ", e);
                return  StatusCode(StatusCodes.Status409Conflict, $"Can't delete. Exception message: {e.Message}");
            }
        }
    }
}
