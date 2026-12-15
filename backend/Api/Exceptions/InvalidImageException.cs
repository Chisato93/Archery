public sealed class InvalidImageException(string? message = null, Exception? innerException = null)
    : Exception(message, innerException);
