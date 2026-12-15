public sealed record Error(
    string Code,
    string Message,
    int StatusCode
);

public static class Errors
{
    // リクエストの形式が正しくない場合。
    public static readonly Error BadRequest = new("BAD_REQUEST", "リクエストの内容をご確認ください。", HttpStatuses.BadRequest);

    // リクエストに必須項目が含まれていない場合。
    public static Error MissingField(string fieldName) => new("MISSING_FIELD", $"{fieldName}がないため、再度ご確認ください。", HttpStatuses.BadRequest);

    // 送信されたデータの形式が正しくない場合。
    public static Error InvalidFormat(string target) => new("INVALID_FORMAT", $"{target}の形式が正しくありません。", HttpStatuses.BadRequest);

    // 認証情報がないか、無効な場合。
    public static readonly Error Unauthorized = new("UNAUTHORIZED", "認証が必要です。ログインしてください。", HttpStatuses.Unauthorized);

    // 操作に必要な権限がない場合。
    public static readonly Error Forbidden = new("FORBIDDEN", "この操作を行う権限がありません。", HttpStatuses.Forbidden);

    // 指定されたリソースが存在しない場合。
    public static readonly Error NotFound = new("NOT_FOUND", "指定されたリソースが見つかりません。", HttpStatuses.NotFound);

    // 指定されたHTTPメソッドが許可されていない場合。
    public static readonly Error MethodNotAllowed = new("METHOD_NOT_ALLOWED", "このHTTPメソッドは使用できません。", HttpStatuses.MethodNotAllowed);

    // 制限時間内にリクエストを受信できなかった場合。
    public static readonly Error RequestTimeout = new("REQUEST_TIMEOUT", "リクエストの受信がタイムアウトしました。", HttpStatuses.RequestTimeout);

    // リクエストが現在のデータと競合する場合。
    public static readonly Error Conflict = new("CONFLICT", "データが競合しています。最新の状態をご確認ください。", HttpStatuses.Conflict);

    // リクエスト本文のサイズが上限を超えた場合。
    public static readonly Error PayloadTooLarge = new("PAYLOAD_TOO_LARGE", "送信データのサイズが上限を超えています。", HttpStatuses.PayloadTooLarge);

    // 送信されたファイルのサイズが上限を超えた場合。
    public static Error FileSizeExceeded(string target) => new("FILE_SIZE_EXCEEDED", $"{target}のサイズが上限を超えています。", HttpStatuses.PayloadTooLarge);

    // リクエストのメディアタイプに対応していない場合。
    public static readonly Error UnsupportedMediaType = new("UNSUPPORTED_MEDIA_TYPE", "このデータ形式には対応していません。", HttpStatuses.UnsupportedMediaType);

    // 送信されたデータの形式に対応していない場合。
    public static Error UnsupportedFormat(string target) => new("UNSUPPORTED_FORMAT", $"指定された{target}の形式には対応していません。", HttpStatuses.UnsupportedMediaType);

    // 形式は正しいものの、内容を処理できない場合。
    public static readonly Error UnprocessableEntity = new("UNPROCESSABLE_ENTITY", "入力内容をご確認ください。", HttpStatuses.UnprocessableEntity);

    // 受信したデータの解析に失敗した場合。
    public static Error AnalysisFailed(string target) => new("ANALYSIS_FAILED", $"{target}の解析に失敗しました。", HttpStatuses.UnprocessableEntity);

    // 一定時間内のリクエスト数が上限を超えた場合。
    public static readonly Error TooManyRequests = new("TOO_MANY_REQUESTS", "リクエストが多すぎます。しばらくしてから再度お試しください。", HttpStatuses.TooManyRequests);

    // サーバー内部で予期しないエラーが発生した場合。
    public static readonly Error InternalServerError = new("INTERNAL_SERVER_ERROR", "サーバー内部でエラーが発生しました。", HttpStatuses.InternalServerError);

    // ゲートウェイが上流サーバーから不正な応答を受け取った場合。
    public static readonly Error BadGateway = new("BAD_GATEWAY", "サーバー間の通信でエラーが発生しました。", HttpStatuses.BadGateway);

    // 採点機能が設定されていない場合。
    public static readonly Error ScorerUnavailable = new("SCORER_UNAVAILABLE", "採点機能が設定されていません。", HttpStatuses.ServiceUnavailable);

    // 過負荷やメンテナンスにより一時的に処理できない場合。
    public static readonly Error ServiceUnavailable = new("SERVICE_UNAVAILABLE", "現在サービスをご利用いただけません。しばらくしてから再度お試しください。", HttpStatuses.ServiceUnavailable);

    // 上流サーバーからの応答が制限時間内に届かなかった場合。
    public static readonly Error GatewayTimeout = new("GATEWAY_TIMEOUT", "サーバーからの応答がタイムアウトしました。", HttpStatuses.GatewayTimeout);
}
