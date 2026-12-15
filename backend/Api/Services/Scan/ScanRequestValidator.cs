public static class ScanRequestValidator
{
    private const long MaxImageBytes = 10 * 1024 * 1024;

    public static async Task<IFormFile> ValidateAsync(ScanRequestDto request, CancellationToken cancellationToken)
    {
        if (request.ExpectedArrowCount is < 2 or > 6)
            throw new ScanValidationException(Errors.BadRequest);

        // Image なし
        var image = request.Image;
        if (image is null || image.Length == 0)
            throw new ScanValidationException(Errors.MissingField("画像"));

        // 画像サイズの上限を超えている場合
        if (image.Length > MaxImageBytes)
            throw new FileSizeExceededException();

        // 画像以外のデータと未対応の画像形式を区別
        var type = image.ContentType.Split(';')[0].Trim().ToLowerInvariant();
        if (!type.StartsWith("image/", StringComparison.Ordinal))
            throw new InvalidImageException();

        if (type is not ("image/jpeg" or "image/jpg" or "image/png"))
            throw new ScanValidationException(Errors.UnsupportedFormat("画像"));

        // ファイルの先頭を確認し、解析には先頭から読み込めるストリームを渡す。
        await using (var probe = image.OpenReadStream())
        {
            var header = new byte[8];
            if (await probe.ReadAtLeastAsync(header, header.Length, false, cancellationToken) < header.Length
                || !IsSupportedImage(header))
                throw new InvalidImageException();
        }

        return image;
    }

    // JPEG・PNG の先頭バイトを検証する。
    // 例: PNG と申告されたテキストは解析サーバーへ送信しない。
    private static bool IsSupportedImage(byte[] header) =>
        header is [0xFF, 0xD8, 0xFF, ..] or [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
}
