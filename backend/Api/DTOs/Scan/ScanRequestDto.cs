using Microsoft.AspNetCore.Http;

public class ScanRequestDto
{
    public int ExpectedArrowCount { get; init; } = 4;
    public IFormFile? Image { get; init; }
}