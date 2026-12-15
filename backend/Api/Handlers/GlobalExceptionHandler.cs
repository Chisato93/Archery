using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

public sealed class GlobalExceptionHandler : ExceptionFilterAttribute
{
    // 解析中の例外を共通のエラー応答に変換する。
    public override void OnException(ExceptionContext context)
    {
        var http = context.HttpContext;
        if (http.RequestAborted.IsCancellationRequested || http.Response.HasStarted)
            return;

        var error = context.Exception switch
        {
            ScanValidationException validation => validation.Error,
            AnalysisServiceException failure => failure.Error,
            InvalidImageException => Errors.InvalidFormat("画像"),
            FileSizeExceededException => Errors.FileSizeExceeded("画像"),
            AnalysisFailedException => Errors.AnalysisFailed("画像"),
            BadHttpRequestException { StatusCode: 413 } => Errors.PayloadTooLarge,
            BadHttpRequestException { StatusCode: 400 } => Errors.BadRequest,
            _ => Errors.InternalServerError
        };

        if (error == Errors.InternalServerError)
            http.RequestServices.GetRequiredService<ILogger<GlobalExceptionHandler>>()
                .LogError(context.Exception, "画像解析中に予期しないエラーが発生しました。");

        context.Result = new ObjectResult(error) { StatusCode = error.StatusCode };
        context.ExceptionHandled = true;
    }
}
