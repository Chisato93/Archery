import cv2 as cv
import numpy as np

if __package__:
    from .EllipseDetector import EllipseDetector
    from .ImageHandlingConstants import ImageHandlingConstants
    from .ImageHandlingExceptions import ImageHandlingError, ImageLoadError, ImageProcessingError, InvalidImageError, TargetNotFoundError
    from .ImageHandlingResult import ImageHandlingResult
    from .ImageLoader import ImageLoader, ImageSource
    from .ImagePreprocessor import ImagePreprocessor
    from .PerspectiveTransformer import PerspectiveTransformer
    from .TargetDetector import TargetDetector
else:
    from EllipseDetector import EllipseDetector
    from ImageHandlingConstants import ImageHandlingConstants
    from ImageHandlingExceptions import ImageHandlingError, ImageLoadError, ImageProcessingError, InvalidImageError, TargetNotFoundError
    from ImageHandlingResult import ImageHandlingResult
    from ImageLoader import ImageLoader, ImageSource
    from ImagePreprocessor import ImagePreprocessor
    from PerspectiveTransformer import PerspectiveTransformer
    from TargetDetector import TargetDetector


__all__ = [
    "ImageHandling", "ImageHandlingConstants", "ImageHandlingResult", "ImageSource",
    "ImageHandlingError", "ImageLoadError", "InvalidImageError", "ImageProcessingError", "TargetNotFoundError",
]


class ImageHandling:
    def __init__(self):
        self.__loader = ImageLoader()
        self.__preprocessor = ImagePreprocessor()
        self.__ellipse_detector = EllipseDetector()
        self.__target_detector = TargetDetector()
        self.original_to_output = None
        self.output_to_original = None

    def preprocess(self, image_path: ImageSource) -> np.ndarray:
        """パス、画像バイト列、バイナリストリームから切り出したBGR画像を返す。

        シーク可能な入力は先頭から読み、元の位置に戻す。シーク不可の場合は現在位置から末尾まで消費する。
        """
        return self.preprocess_with_result(image_path).image

    def preprocess_with_result(self, image_path: ImageSource) -> ImageHandlingResult:
        """切り出したBGR画像と、外周楕円の検出情報および双方向の座標変換行列を返す。"""
        self.original_to_output = None
        self.output_to_original = None
        try:
            image = self.__loader.load(image_path)
            original = cv.cvtColor(np.asarray(image), cv.COLOR_RGB2BGR)
            edges = self.__preprocessor.process(original)
            candidates = self.__ellipse_detector.detect(edges)
            target = self.__target_detector.select(candidates, edges)
            if target is None:
                raise TargetNotFoundError("的が検出されませんでした。")

            transformer = PerspectiveTransformer(original)
            result, transform, center, axes, angle = transformer.transform(target, edges)
            self.output_to_original = np.linalg.inv(transform)
            self.original_to_output = transform
            return ImageHandlingResult(result, center, axes, angle, transform.copy(), self.output_to_original.copy())
        except (cv.error, ValueError, FloatingPointError, OverflowError, np.linalg.LinAlgError) as exc:
            raise ImageProcessingError("画像の前処理に失敗しました。") from exc
