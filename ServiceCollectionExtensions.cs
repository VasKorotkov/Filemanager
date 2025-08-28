using System;
using System.Collections.Generic;
using System.DirectoryServices.Protocols;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using FileManagerService.ConfigurationModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi.Models;

namespace FileManagerService.Extensions
{
    public static class ServiceCollectionExtensions
    {
        /// <summary>
        ///     Добавить документацию swagger
        /// </summary>
        /// <param name="services">Список сервисов</param>
        /// <param name="customAttributes">Список атрибутов</param>
        public static IServiceCollection AddSwagger(this IServiceCollection services, IEnumerable<CustomAttributeData> customAttributes) => services
            .AddSwaggerGen(options =>
            {
                static string? AttributeReader<TAttr>(IEnumerable<CustomAttributeData> attributes)
                {
                    CustomAttributeTypedArgument? attr = attributes.FirstOrDefault(a => a.AttributeType == typeof(TAttr))?.ConstructorArguments.FirstOrDefault();
                    return (attr != null && attr.HasValue) ? attr.Value.Value?.ToString() : null;
                }

                options.SwaggerDoc("v1", new OpenApiInfo
                {
                    Version = AttributeReader<AssemblyVersionAttribute>(customAttributes) ?? AttributeReader<AssemblyFileVersionAttribute>(customAttributes),
                    Title = AttributeReader<AssemblyTitleAttribute>(customAttributes),
                    Description = AttributeReader<AssemblyDescriptionAttribute>(customAttributes)
                });

                var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
                var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
                options.IncludeXmlComments(xmlPath, true);
            });

        /// <summary>
        ///     Добавить аутентификацию на базе negotiate + ldap
        /// </summary>
        /// <param name="builder">Билдер</param>
        /// <param name="section">JSON-секция с настройками ldap подключения</param>
        public static AuthenticationBuilder AddNegotiateWithLdap(this AuthenticationBuilder builder, IConfigurationSection section)
        {
            var ldapConnectionOptions = section.Get<LdapConnectionOptions>();

            builder.AddNegotiate(options =>
            {
                options.EnableLdap(ldapSettings =>
                {
                    if (ldapConnectionOptions is not null)
                    {
                        ldapSettings.Domain = ldapConnectionOptions.FullDomainName.ToUpperInvariant();
                        ldapSettings.LdapConnection = CreateNewLdapConnection(ldapConnectionOptions, true);
                    }

                    //	вместо создания коннекшена самим - можно так, но учитывать, что указывать надо не УД МАШИНЫ, а УД какой-то сервисной УЗ, которая имеет доступ
                    //	без установки этого флага в false тоже всё ломается (хотя по-умолчанию он true)
                    ldapSettings.EnableLdapClaimResolution = false;
                });
            });

            return builder;

            static LdapConnection CreateNewLdapConnection(LdapConnectionOptions options, bool autoBind)
            {
                if (options is null) throw new ArgumentNullException(nameof(options));

                var ldapDirIdentifier = options.Port > 0
                    ? new LdapDirectoryIdentifier(options.Server, options.Port)
                    : new LdapDirectoryIdentifier(options.Server);

                LdapConnection result;
                if (string.IsNullOrEmpty(options.Login))
                {
                    result = new LdapConnection(ldapDirIdentifier);
                }
                else
                {
                    var credential = new NetworkCredential(options.Login, options.Password);
                    result = new LdapConnection(ldapDirIdentifier, credential, AuthType.Basic);
                }

                result.AutoBind = autoBind;
                result.SessionOptions.ProtocolVersion = 3;
                return result;
            }
        }
    }
}
