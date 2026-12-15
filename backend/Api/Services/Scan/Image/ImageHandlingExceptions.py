class ImageHandlingError(Exception):
    """画像処理で呼び出し元が識別できる例外の基底クラス。"""


class ImageLoadError(ImageHandlingError):
    """画像ファイルやストリームにアクセスできない場合の例外。"""


class InvalidImageError(ImageHandlingError):
    """画像データを正常に読み取れない場合の例外。"""


class ImageProcessingError(ImageHandlingError):
    """画像の前処理に失敗した場合の例外。"""


class TargetNotFoundError(ImageHandlingError):
    """画像から有効な的の領域を取得できなかった場合の例外。"""
