using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using NextGenBytes.ERP.Application.Common;

namespace NextGenBytes.ERP.Api.Filters;

public sealed class EnvelopeResultFilter : IAsyncResultFilter
{
    public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        if (context.Result is ObjectResult objectResult &&
            objectResult.StatusCode is null or (>= 200 and < 300) &&
            objectResult.Value is not null)
        {
            var valueType = objectResult.Value.GetType();
            var isApiResponse = valueType.IsGenericType &&
                                valueType.GetGenericTypeDefinition() == typeof(ApiResponse<>);

            if (!isApiResponse && valueType.GetProperty("success") is null)
            {
                objectResult.Value = new
                {
                    success = true,
                    data = objectResult.Value,
                    message = (string?)null,
                    traceId = context.HttpContext.TraceIdentifier
                };
            }
        }

        await next();
    }
}
