using FileManagerService.ConfigurationModels;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Unicore.Functional;
using Unicore.Functional.Errors;

namespace FileManagerService.Middleware
{
    public class RouteError : Error { }

    public class RouteValidatorMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<RouteValidatorMiddleware> _logger;
        private readonly IOptionsMonitor<FileManagerConfiguration> _config;

        public RouteValidatorMiddleware(RequestDelegate next, ILogger<RouteValidatorMiddleware> logger, IOptionsMonitor<FileManagerConfiguration> config)
        {
            _next = next;
            _logger = logger;
            _config = config;
        }

        public Task Invoke(HttpContext httpContext)
        {
            var allowedBasePaths = _config.CurrentValue.AllowedForJwtBaseRoutes
                .NoneIfNull()
                .Reduce(() => string.Empty)
                .Split(';', StringSplitOptions.RemoveEmptyEntries)
                .Select(controllerNames => controllerNames.ToLower());

            if (allowedBasePaths.Any())
            {
                return httpContext.Request.Path.Value
                    .NoneIfNull()
                    .Map(route => route.ToLower())
                    .MapOptional(route => allowedBasePaths.Any(allowedBasePath => route.StartsWith(allowedBasePath)) ? Option.None<Error>() : new RouteError()
                    )
                    .Map(err =>
                    {
                        _logger.LogInformation($"{nameof(RouteValidatorMiddleware)} has blocked request to {httpContext.Request.Path}");
                        httpContext.Response.StatusCode = 404;
                        return Task.CompletedTask;
                    })
                    .Reduce(() =>
                    {
                        _logger.LogInformation($"{nameof(RouteValidatorMiddleware)} allowed request to {httpContext.Request.Path}");
                        return _next(httpContext);
                    });
            }

            return _next(httpContext);         
        }
    }
}
