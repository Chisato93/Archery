using System.Net;

public static class HttpStatuses
{
    // 100 リクエストの残りを送信してよい場合。
    public const int Continue = (int)HttpStatusCode.Continue;

    // 101 通信プロトコルを切り替える場合。
    public const int SwitchingProtocols = (int)HttpStatusCode.SwitchingProtocols;

    // 200 リクエストの処理が成功した場合。
    public const int OK = (int)HttpStatusCode.OK;

    // 201 新しいリソースを作成した場合。
    public const int Created = (int)HttpStatusCode.Created;

    // 202 リクエストを受け付け、処理がまだ完了していない場合。
    public const int Accepted = (int)HttpStatusCode.Accepted;

    // 204 処理が成功し、レスポンス本文を返さない場合。
    public const int NoContent = (int)HttpStatusCode.NoContent;

    // 301 リソースが別のURLに恒久的に移動した場合。
    public const int MovedPermanently = (int)HttpStatusCode.MovedPermanently;

    // 302 リソースが一時的に別のURLで利用できる場合。
    public const int Found = (int)HttpStatusCode.Found;

    // 304 リソースに変更がなく、キャッシュを再利用できる場合。
    public const int NotModified = (int)HttpStatusCode.NotModified;

    // 400 リクエストの形式が正しくない場合。
    public const int BadRequest = (int)HttpStatusCode.BadRequest;

    // 401 認証情報がないか、無効な場合。
    public const int Unauthorized = (int)HttpStatusCode.Unauthorized;

    // 403 操作に必要な権限がない場合。
    public const int Forbidden = (int)HttpStatusCode.Forbidden;

    // 404 指定されたリソースが存在しない場合。
    public const int NotFound = (int)HttpStatusCode.NotFound;

    // 405 指定されたHTTPメソッドが許可されていない場合。
    public const int MethodNotAllowed = (int)HttpStatusCode.MethodNotAllowed;

    // 408 制限時間内にリクエストを受信できなかった場合。
    public const int RequestTimeout = (int)HttpStatusCode.RequestTimeout;

    // 409 リクエストが現在のデータと競合する場合。
    public const int Conflict = (int)HttpStatusCode.Conflict;

    // 413 リクエスト本文のサイズが上限を超えた場合。
    public const int PayloadTooLarge = (int)HttpStatusCode.RequestEntityTooLarge;

    // 415 リクエストのメディアタイプに対応していない場合。
    public const int UnsupportedMediaType = (int)HttpStatusCode.UnsupportedMediaType;

    // 422 形式は正しいものの、内容を処理できない場合。
    public const int UnprocessableEntity = (int)HttpStatusCode.UnprocessableEntity;

    // 429 一定時間内のリクエスト数が上限を超えた場合。
    public const int TooManyRequests = (int)HttpStatusCode.TooManyRequests;

    // 500 サーバー内部で予期しないエラーが発生した場合。
    public const int InternalServerError = (int)HttpStatusCode.InternalServerError;

    // 502 ゲートウェイが上流サーバーから不正な応答を受け取った場合。
    public const int BadGateway = (int)HttpStatusCode.BadGateway;

    // 503 過負荷やメンテナンスにより一時的に処理できない場合。
    public const int ServiceUnavailable = (int)HttpStatusCode.ServiceUnavailable;

    // 504 上流サーバーからの応答が制限時間内に届かなかった場合。
    public const int GatewayTimeout = (int)HttpStatusCode.GatewayTimeout;
}
