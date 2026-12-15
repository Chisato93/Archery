public sealed class ScanValidationException(Error error) : Exception(error.Code)
{
    public Error Error { get; } = error;
}
