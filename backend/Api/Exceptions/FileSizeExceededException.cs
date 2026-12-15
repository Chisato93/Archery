public sealed class FileSizeExceededException(string? message = null, Exception? innerException = null)
    : Exception(message, innerException);
