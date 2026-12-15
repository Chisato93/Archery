import cv2 as cv
import numpy as np

if __package__:
    from .ImageHandlingConstants import ImageHandlingConstants
else:
    from ImageHandlingConstants import ImageHandlingConstants


class EllipseDetector:
    # エッジ画像の輪郭から楕円候補を抽出する。
    # 例: 輪郭の点数がすべて20未満の場合は空のリストを返す。
    def detect(self, edges):
        contours, _ = cv.findContours(
            edges, cv.RETR_LIST, cv.CHAIN_APPROX_SIMPLE
        )
        candidates = []
        for contour in contours:
            if len(contour) < ImageHandlingConstants.MIN_CONTOUR_POINTS:
                continue
            candidates.append(self.__refine_ellipse(contour))

        return candidates

    # 外れ値を除きながら、輪郭に沿う楕円を再推定する。
    # 例: 100点のうち10点が外れ値なら、残りの90点で再推定する。
    def __refine_ellipse(self, contour):
        points = contour.reshape(-1, 2).astype(np.float32)
        for _ in range(ImageHandlingConstants.ELLIPSE_REFIT_ITERATIONS):
            ellipse = cv.fitEllipse(points.reshape(-1, 1, 2))
            _, axes, _ = ellipse
            if min(axes) <= 0:
                break

            inliers = self.__get_ellipse_inliers(points, ellipse)
            if inliers.all() or np.count_nonzero(inliers) < ImageHandlingConstants.MIN_CONTOUR_POINTS:
                break
            points = points[inliers]

        return cv.fitEllipse(points.reshape(-1, 1, 2))

    # 楕円を単位円に変換し、各点が円周の許容範囲内にあるかを判定する。
    # 例: 許容誤差が0.12の場合、半径1.05の点は残し、半径1.20の点は除く。
    def __get_ellipse_inliers(self, points, ellipse):
        center, axes, angle = ellipse
        radians = np.deg2rad(angle)
        rotation = np.array([
            [np.cos(radians), -np.sin(radians)],
            [np.sin(radians), np.cos(radians)],
        ])
        local = (points - center) @ rotation
        radius = np.linalg.norm(local / (np.array(axes) / 2), axis=1)
        return np.abs(radius - 1) < ImageHandlingConstants.ELLIPSE_INLIER_TOLERANCE
