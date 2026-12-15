from io import BytesIO, UnsupportedOperation
from os import PathLike
from typing import BinaryIO, Union

from PIL import Image, ImageOps

if __package__:
    from .ImageHandlingExceptions import ImageLoadError, InvalidImageError
else:
    from ImageHandlingExceptions import ImageLoadError, InvalidImageError


ImageSource = Union[str, PathLike, bytes, BinaryIO]


class ImageLoader:
    # 入力形式に応じて画像を開き、呼び出し元のストリームは閉じない。
    # 例: PNGのパスと同じPNGのバイト列から同一のRGB画像を取得する。
    def load(self, source: ImageSource) -> Image.Image:
        if isinstance(source, (str, PathLike)):
            try:
                with open(source, "rb") as file:
                    return self.__decode_image(file)
            except (OSError, ValueError) as exc:
                raise ImageLoadError("画像ファイルを読み込めませんでした。") from exc

        data = source if isinstance(source, bytes) else self.__read_stream(source)
        with BytesIO(data) as buffer:
            return self.__decode_image(buffer)

    # シーク可能な入力は読み取り後に元の位置へ戻す。
    # 例: 先頭から8バイト読んだストリームでも画像全体を取得し、位置を8に戻す。
    def __read_stream(self, stream: BinaryIO) -> bytes:
        if not callable(getattr(stream, "read", None)):
            raise InvalidImageError("画像のバイナリデータを指定してください。")
        try:
            try:
                position = stream.tell() if stream.seekable() else None
            except (AttributeError, UnsupportedOperation):
                position = None
            try:
                if position is not None:
                    stream.seek(0)
                data = stream.read()
            finally:
                if position is not None:
                    stream.seek(position)
        except (OSError, ValueError) as exc:
            raise ImageLoadError("画像ストリームを読み込めませんでした。") from exc
        if not isinstance(data, bytes):
            raise InvalidImageError("画像のバイナリデータを指定してください。")
        return data

    # 入力形式にかかわらず画像の向きを補正してRGBに統一する。
    # 例: EXIFで90度回転を指定された横長のJPEGは縦長の画像になる。
    def __decode_image(self, source: BinaryIO) -> Image.Image:
        try:
            with Image.open(source) as image:
                return ImageOps.exif_transpose(image).convert("RGB")
        except OSError as exc:
            if exc.errno is not None:
                raise
            raise InvalidImageError("画像データが無効です。") from exc
        except (ValueError, SyntaxError, EOFError, Image.DecompressionBombError) as exc:
            raise InvalidImageError("画像データが無効です。") from exc
