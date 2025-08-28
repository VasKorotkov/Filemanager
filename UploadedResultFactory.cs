using AntivirusService.Models;
using FileManagerService.Errors;
using FileManagerService.Models;
using Microsoft.AspNetCore.Http;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Unicore.Functional;

namespace FileManagerService.Factories
{
    public class UploadedResultFactory
    {
        private readonly bool _extendedResultCreation;
        private readonly string _baseUrl;
        private readonly string BaseErrorMessage;

        public UploadedResultFactory(bool extendedResultCreation, string baseUrl, string baseErrorMessage)
        {
            _extendedResultCreation = extendedResultCreation;
            _baseUrl = baseUrl ?? throw new ArgumentNullException(nameof(baseUrl));
            BaseErrorMessage = baseErrorMessage ?? "";
        }

        public Either<UploadError, UploadResult> CreateResult(string key, string resultCode, AVTargetAction targetAction, bool isKeyPresented)
        {
            var msg = isKeyPresented ? _baseUrl.TrimEnd('/') : $"{_baseUrl.TrimEnd('/')}/{key}";

            if (!_extendedResultCreation)
            {
                return string.IsNullOrEmpty(key) || targetAction != AVTargetAction.MoveToTrusted ? 
                    (Either<UploadError, UploadResult>)new UploadError(BaseErrorMessage) : new UploadResult(msg);
            }
            return new UploadResult(JsonConvert.SerializeObject(new UploadFileExtendedResult
            {
                Url = string.IsNullOrEmpty(key) || targetAction != AVTargetAction.MoveToTrusted ? null : msg,
                Key = string.IsNullOrEmpty(key) || targetAction == AVTargetAction.TryRemove ? null : key,
                ScanCode = resultCode,
                ResultAction = targetAction
            }));
        }
    }
}
