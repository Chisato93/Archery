import cv2 as cv

if __package__:
    from .ImageHandlingConstants import ImageHandlingConstants
else:
    from ImageHandlingConstants import ImageHandlingConstants


class ImagePreprocessor:
    def process(self, image):
        reduced = self.resize(image)
        return self.__detect_edges(self.__remove_noise(reduced))

    # 検出用画像だけを平滑化し、元画像の細部を保持する。
    # 例: 3200×2400の元画像は変更せず、1600×1200の画像にぼかしを適用する。
    def __remove_noise(self, image):
        return cv.GaussianBlur(
            image,
            ImageHandlingConstants.BLUR_KERNEL_SIZE,
            ImageHandlingConstants.BLUR_SIGMA
        )

    # 平滑化した画像から輪郭を抽出する。
    # 例: 色の変化がない画像では全画素が0になる。
    def __detect_edges(self, blurred):
        return cv.Canny(
            blurred,
            ImageHandlingConstants.EDGE_THRESHOLD_LOW,
            ImageHandlingConstants.EDGE_THRESHOLD_HIGH
        )

    # 縦横比を維持し、長辺が上限を超える場合だけ縮小する。
    # 例: 3200×2400 → 1600×1200、800×600 → 800×600。
    @staticmethod
    def resize(image, *, copy_if_unchanged=False):
        height, width = image.shape[:2]
        if max(width, height) <= ImageHandlingConstants.MAX_SIZE:
            return image.copy() if copy_if_unchanged else image
        scale = ImageHandlingConstants.MAX_SIZE / max(width, height)
        new_width = max(1, round(width * scale))
        new_height = max(1, round(height * scale))
        return cv.resize(image, (new_width, new_height))
