public sealed class AnalysisFailedException(string? message = null, Exception? innerException = null)
    : Exception(message, innerException);
