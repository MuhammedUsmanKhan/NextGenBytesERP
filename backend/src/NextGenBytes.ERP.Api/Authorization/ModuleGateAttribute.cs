using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NextGenBytes.ERP.Application.Common.Options;

namespace NextGenBytes.ERP.Api.Authorization;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class ModuleGateAttribute : Attribute, IAsyncResourceFilter
{
    public IReadOnlyList<string> ModuleNames { get; }

    public ModuleGateAttribute(params string[] moduleNames)
    {
        if (moduleNames is null || moduleNames.Length == 0)
            throw new ArgumentException("At least one module name is required.", nameof(moduleNames));

        ModuleNames = moduleNames;
    }

    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        var moduleOptions = context.HttpContext.RequestServices
            .GetRequiredService<IOptionsSnapshot<ModuleOptions>>().Value;

        if (!ModuleNames.Any(moduleOptions.IsEnabled))
        {
            var message = ModuleNames.Count == 1
                ? $"Module '{ModuleNames[0]}' is disabled in this deployment."
                : $"Required module ({string.Join(" or ", ModuleNames)}) is disabled in this deployment.";

            context.Result = new NotFoundObjectResult(new
            {
                success = false,
                message,
                traceId = context.HttpContext.TraceIdentifier
            });
            return;
        }

        await next();
    }
}

