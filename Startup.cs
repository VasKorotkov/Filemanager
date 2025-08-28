using System;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

using AntivirusService;
using AntivirusService.ConfigurationModels;
using AntivirusService.Services;

using Cascana.Backend.Core.Configurations;
using Cascana.ConfigProviders.CascanaDefaultProviders;
using Cascana.Contracts.CommonModels;

using EasyNetQ;
using EasyNetQ.SharedComponents.Extensions;

using FileManagerService.ConfigurationModels;
using FileManagerService.Extensions;
using FileManagerService.Factories;
using FileManagerService.Interfaces;
using FileManagerService.Managers;
using FileManagerService.Middleware;
using FileManagerService.Utils;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authentication.Negotiate;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.IISIntegration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

using ShtormTech.WebApps;

using Unicore.Functional;

namespace FileManagerService
{
    public class Startup
    {
        private const string HealthMiddlewarePath = "/health";
        private static ILogger<Startup> _logger;
        private readonly bool _isDevelopmentEnvironment;
        public IConfiguration Configuration { get; }

        public Startup(IWebHostEnvironment env, IConfiguration configuration)
        {
            var builder = new ConfigurationBuilder()
                .SetBasePath(env.ContentRootPath);

            _isDevelopmentEnvironment = env.IsDevelopment();
            builder.AddCascanaDefaultProviders();
            Configuration = builder.Build();
        }

        public void ConfigureServices(IServiceCollection services)
        {
            ConfigureCors(services);

            services.AddSwagger(Assembly.GetExecutingAssembly()?.CustomAttributes ?? Enumerable.Empty<CustomAttributeData>());
            services.AddControllers();
            if (_isDevelopmentEnvironment)
            {
                services.AddScoped<IAuthorizationManager, DebugAuthorizationManager>();
            }
            else
            {
                services.AddScoped<IAuthorizationManager, AuthorizationManager>();
            }
            
            services.AddHealthChecks();
            var fileManagerConfigSection = Configuration.GetSection("FileManagerConfiguration");
            services.Configure<FileManagerConfiguration>(fileManagerConfigSection);
            var authConfigSection = Configuration.GetSection("AuthServiceConfiguration");
            services.Configure<AuthServiceConfiguration>(authConfigSection);
            services.Configure<UploadConfiguration>(Configuration.GetSection("UploadConfiguration"));
            services.Configure<AntivirusConfiguration>(Configuration.GetSection("AntivirusConfiguration"));
            services.AddScoped<DirectFileStorageManagerFactory>();
            services.AddScoped<FileStorageManager>();
            services.AddScoped<ScreenVideoStorageManager>();
            services.AddScoped<UploadManager>();
            services.AddScoped<AVServiceFactory>();
            services.AddScoped<AVResultMapperFactory>();
            services.AddScoped<CmdExecutor>();
            services.AddScoped<ProcessExecutor>();

            switch (authConfigSection.Get<AuthServiceConfiguration>().AuthMode)
            {
                case AuthModes.None:
                    ConfigureDebugAnonymousAuthorization(services);
                    break;
                case AuthModes.Jwt:
                    ConfigureBearerAuthorization(services, fileManagerConfigSection.Get<FileManagerConfiguration>());
                    break;
                case AuthModes.Windows:
                    ConfigureWindowsAuthorization(services);
                    break;
            }
        }

        private void ConfigureDebugAnonymousAuthorization(IServiceCollection services)
        {
            services.AddAuthentication("Custom Scheme").AddScheme<DebugAuthorizationOptions, DebugAuthenticationHandler>("Custom Scheme", null);
            services.AddSingleton<IPostConfigureOptions<DebugAuthorizationOptions>, DebugAuthorizationPostConfOptions>();
        }

        private void ConfigureWindowsAuthorization(IServiceCollection services)
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                services.AddAuthentication(IISDefaults.AuthenticationScheme);
            }
            else
            {
                services
                    .AddAuthentication(NegotiateDefaults.AuthenticationScheme)
                    .AddNegotiateWithLdap(Configuration.GetSection("LdapConnectionOptions"));
            }
        }

        private void ConfigureBearerAuthorization(IServiceCollection services, FileManagerConfiguration config)
        {
            var serverSecret = config
                .When(c => !string.IsNullOrEmpty(c.CredmanJwtAppName))
                .Map(c => GetSecretFromCredMan(services, c)
                    .Reduce(() => throw new ArgumentException("Can't receive credentials")))
                .Reduce(() => Configuration.GetSection("AuthServiceConfiguration").Get<AuthServiceConfiguration>().ServerSecret);

            services
               .AddAuthentication(options =>
               {
                   options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                   options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
               }).AddJwtBearer(options =>
               {
                   options.RequireHttpsMetadata = !_isDevelopmentEnvironment;
                   options.TokenValidationParameters = new TokenValidationParameters
                   {
                       ValidateIssuer = false,
                       ValidateAudience = false,
                       ValidateLifetime = false, //TODO: надо сделать разные схемы для сервисных токенов и клиентских
                       IssuerSigningKey = new SymmetricSecurityKey(Encoding.ASCII.GetBytes(serverSecret)),
                       ValidateIssuerSigningKey = true,
                   };
               });
        }

        public void Configure(IApplicationBuilder app, IWebHostEnvironment env, ILogger<Startup> logger)
        {
            _logger = logger;

            if (env.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();
            }

            app.UseSwaggerWithProxyDetermination();
            app.UseSwaggerUI(c =>
                {
                    string swaggerJsonBasePath = string.IsNullOrWhiteSpace(c.RoutePrefix) ? "." : "..";
                    c.SwaggerEndpoint($"{swaggerJsonBasePath}/swagger/v1/swagger.yaml", "FileManagerService");
                });

            app.UseCors("CorsPolicy");
            app.UseRouting();
            
            if (Configuration.GetSection("AuthServiceConfiguration").Get<AuthServiceConfiguration>().AuthMode == AuthModes.Jwt)
            {
                app.UseMiddleware<RouteValidatorMiddleware>();
            }

            app.UseAuthentication();
            app.UseAuthorization();            
            app.UseEndpoints(endpoints =>
            {
                endpoints.MapControllers();
            });
            app.UseHealthChecks(HealthMiddlewarePath);
        }

        private void ConfigureCors(IServiceCollection services)
        {
            var origins = Configuration.GetSection("FileManagerConfiguration")
                                       .Get<FileManagerConfiguration>()
                                       .AllowedHosts
                                       .Split(',')
                                       .Where(s => !string.IsNullOrEmpty(s)).ToArray();
            
            services.AddCors(options => options.AddPolicy("CorsPolicy",
                builder =>
                {
                    builder.AllowAnyMethod().AllowAnyHeader();
                    if (origins.Any())
                        builder.WithOrigins(origins).AllowCredentials();
                    else
                    {
                        builder.AllowAnyOrigin();
                    }
                }));
        }

        private Option<string> GetSecretFromCredMan(IServiceCollection services, FileManagerConfiguration config)
        {

            var bus = services.CreateRabbitBus(Configuration.GetSection("RabbitmqConnectionConfiguration").Get<RabbitmqConnectionConfiguration>(), modelsConfig => { });
            try
            {
                var creds = bus.Rpc.Request<CredentialsRequest, CredentialsResponse>(new CredentialsRequest
                    { ApplicationName = config.CredmanJwtAppName });
                return creds.Credentials[config.CredmanJwtSecretName];
            }
            catch (Exception)
            { 
                return None<string>.Value;
            }
        }
    }
}
