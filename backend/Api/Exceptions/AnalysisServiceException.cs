public sealed class AnalysisServiceException(Error error, Exception? cause = null)
    : Exception(error.Code, cause)
{
    public Error Error { get; } = error;
}
