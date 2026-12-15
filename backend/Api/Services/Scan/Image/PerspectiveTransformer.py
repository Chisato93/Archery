import cv2 as cv
import numpy as np

if __package__:
    from .ImageHandlingConstants import ImageHandlingConstants
    from .ImageHandlingExceptions import ImageProcessingError, TargetNotFoundError
    from .ImagePreprocessor import ImagePreprocessor
else:
    from ImageHandlingConstants import ImageHandlingConstants
    from ImageHandlingExceptions import ImageProcessingError, TargetNotFoundError
    from ImagePreprocessor import ImagePreprocessor


class PerspectiveTransformer:
    def __init__(self, image):
        self.__image = image

    def transform(self, target, edges):
        result, transform = self.__crop_target(target, edges)
        center, axes, angle = self.__original_ellipse(target[0], edges)
        return result, transform, center, axes, angle

    # 縦横の縮小率と画素中心のずれを戻し、外周楕円の長径・短径と長軸角度を求める。
    # 例: 半分に縮小した画像の直径200×100pxの楕円は、元画像では400×200pxになる。
    def __original_ellipse(self, ellipse, edges):
        center, axes, angle = ellipse
        inverse = np.linalg.inv(self.__resize_transform(self.__image, edges))
        x, y, _ = inverse @ [*center, 1]
        radians = np.deg2rad(angle)
        rotation = np.array([[np.cos(radians), -np.sin(radians)], [np.sin(radians), np.cos(radians)]])
        directions, lengths, _ = np.linalg.svd(inverse[:2, :2] @ rotation @ np.diag(axes))
        major_angle = float(np.rad2deg(np.arctan2(directions[1, 0], directions[0, 0]))) % 180
        if np.isclose(lengths[0], lengths[1], rtol=1e-12):
            major_angle = 0.0
        return (float(x), float(y)), (float(lengths[0]), float(lengths[1])), major_angle

    # 検出した外周と内周から切り出し方法を選び、元画像から出力画像への変換行列も返す。
    # 例: 正面から撮影した同心円では、余白を含めた矩形を切り出す。
    def __crop_target(self, target, edges):
        outer, inner = target
        center, axes, angle = outer
        offset = np.linalg.norm(np.subtract(center, inner[0]))
        if max(axes) / min(axes) > ImageHandlingConstants.FRONT_AXIS_RATIO or offset > min(axes) * ImageHandlingConstants.FRONT_CENTER_OFFSET:
            return self.__rectify_target(outer, inner, edges)

        factor = 1 + ImageHandlingConstants.TARGET_MARGIN
        box = cv.boxPoints((
            center,
            (axes[0] * factor, axes[1] * factor),
            angle,
        ))

        height, width = self.__image.shape[:2]
        box = self.__to_original_coordinates(box, edges)
        x1, y1 = np.clip(np.floor(box.min(axis=0)), [0, 0], [width, height]).astype(int)
        x2, y2 = np.clip(np.ceil(box.max(axis=0)), [0, 0], [width, height]).astype(int)

        if x2 <= x1 or y2 <= y1:
            raise TargetNotFoundError("的の領域を切り出せませんでした。")
        cropped = self.__image[y1:y2, x1:x2]
        result = ImagePreprocessor.resize(cropped, copy_if_unchanged=True)
        translation = np.array([[1., 0., -x1], [0., 1., -y1], [0., 0., 1.]])
        return result, self.__resize_transform(cropped, result) @ translation

    # 画素中心の位置を考慮して、リサイズ前後の座標を対応させる。
    # 例: 半分に縮小すると、元画像の (0.5, 0.5) は (0, 0) に移る。
    def __resize_transform(self, source, output):
        sx, sy = np.divide(output.shape[1::-1], source.shape[1::-1])
        return np.array([[sx, 0, (sx - 1) / 2], [0, sy, (sy - 1) / 2], [0, 0, 1]])

    # 楕円の中心を原点に移し、軸方向の回転を残さず単位円に変換する。
    # 例: 軸に平行な直径200×100の楕円は、横を100、縦を50で割る。
    def __unit_circle_transform(self, ellipse):
        center, axes, angle = ellipse
        a = np.deg2rad(angle)
        rotation = np.array([[np.cos(a), -np.sin(a)], [np.sin(a), np.cos(a)]])
        linear = rotation @ np.diag(2 / np.asarray(axes)) @ rotation.T
        transform = np.eye(3)
        transform[:2, :2] = linear
        transform[:2, 2] = -linear @ center
        return transform

    # 外周を単位円にした座標系で、二つの同心円の投影中心を求める。
    # 例: 正面から見た同心円では中心が原点となり、追加の射影補正は不要。
    def __perspective_transform(self, outer, inner):
        normalize = self.__unit_circle_transform(outer)
        relative = self.__unit_circle_transform(inner) @ np.linalg.inv(normalize)
        circle = np.diag([1., 1., -1.])
        conic = relative.T @ circle @ relative
        values, vectors = np.linalg.eig(circle @ conic)
        if not np.allclose(values.imag, 0) or not np.isfinite(values).all():
            raise ImageProcessingError("同心円から射影変換を推定できませんでした。")

        # 単位円内の固有点を原点へ移し、外周を単位円のまま保つ。
        center = vectors[:, np.argmin(values.real)].real
        if np.linalg.norm(center[:2]) >= abs(center[2]):
            raise ImageProcessingError("同心円から射影変換を推定できませんでした。")
        offset = center[:2] / center[2]
        gamma = 1 / np.sqrt(1 - offset @ offset)
        correction = np.eye(3)
        correction[:2, :2] += gamma**2 / (gamma + 1) * np.outer(offset, offset)
        correction[2, :2] = correction[:2, 2] = -gamma * offset
        correction[2, 2] = gamma
        inverse = np.linalg.inv(correction)
        corrected = inverse.T @ conic @ inverse
        axes = np.linalg.eigvalsh(corrected[:2, :2])
        if axes[0] <= 0 or axes[1] > axes[0] * ImageHandlingConstants.MAX_RECTIFIED_AXIS_RATIO**2:
            raise ImageProcessingError("同心円から射影変換を推定できませんでした。")
        return correction @ normalize

    # 元画像から一度の射影変換で余白付きの正方形を生成する。
    # 例: 外径1000px、余白率0.15の場合は1150×1150pxに補正する。
    def __rectify_target(self, outer, inner, edges):
        transform = self.__perspective_transform(outer, inner)
        resize = self.__resize_transform(self.__image, edges)
        margin = 1 + ImageHandlingConstants.TARGET_MARGIN
        diameter = max(outer[1]) / min(resize[0, 0], resize[1, 1])
        side = min(ImageHandlingConstants.MAX_SIZE, round(diameter * margin))
        center = (side - 1) / 2
        radius = center / margin
        canvas = np.array([[radius, 0, center], [0, radius, center], [0, 0, 1]])
        matrix = canvas @ transform @ resize
        return cv.warpPerspective(self.__image, matrix, (side, side)), matrix

    # 縮小時の丸め誤差を考慮し、横と縦の実寸比で元画像の座標に戻す。
    # 例: 1600×1200から3200×2400に戻すと、(300, 200) は (600, 400) になる。
    def __to_original_coordinates(self, box, edges):
        height, width = self.__image.shape[:2]
        edge_height, edge_width = edges.shape[:2]
        return box * np.array([width / edge_width, height / edge_height])
