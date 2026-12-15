import cv2 as cv
import numpy as np

if __package__:
    from .ImageHandlingConstants import ImageHandlingConstants
else:
    from ImageHandlingConstants import ImageHandlingConstants


class TargetDetector:
    # 検出用画像の範囲内で輪郭と一致する同心楕円を探す。
    # 例: 1600×1200のエッジ画像では、範囲外の点を支持点に含めない。
    def select(self, candidates, edges):
        height, width = edges.shape[:2]
        distance = cv.distanceTransform(255 - edges, cv.DIST_L2, ImageHandlingConstants.DISTANCE_MASK_SIZE)
        valid = []
        for ellipse in candidates:
            (cx, cy), axes, angle = ellipse
            if not np.isfinite([cx, cy, *axes, angle]).all():
                continue
            if min(axes) < ImageHandlingConstants.MIN_AXIS_LENGTH or max(axes) / min(axes) > ImageHandlingConstants.MAX_AXIS_RATIO:
                continue
            if not (0 <= cx < width and 0 <= cy < height):
                continue
            if (
                np.prod(axes) < width * height * ImageHandlingConstants.MIN_AXES_PRODUCT_RATIO
                or max(axes) > max(width, height) * ImageHandlingConstants.MAX_AXIS_IMAGE_RATIO
            ):
                continue
            t = np.linspace(0, 2 * np.pi, ImageHandlingConstants.ELLIPSE_SAMPLE_COUNT, endpoint=False)
            local = np.column_stack((np.cos(t) * axes[0] / 2, np.sin(t) * axes[1] / 2))
            a = np.deg2rad(angle)
            rotation = np.array([[np.cos(a), -np.sin(a)], [np.sin(a), np.cos(a)]])
            samples = np.rint(local @ rotation.T + (cx, cy)).astype(int)
            x, y = samples.T
            inside = (x >= 0) & (x < width) & (y >= 0) & (y < height)
            supported = np.zeros(ImageHandlingConstants.ELLIPSE_SAMPLE_COUNT, dtype=bool)
            tolerance = max(ImageHandlingConstants.MIN_EDGE_DISTANCE, min(axes) * ImageHandlingConstants.EDGE_DISTANCE_AXIS_RATIO)
            supported[inside] = distance[y[inside], x[inside]] <= tolerance
            sectors = supported.reshape(ImageHandlingConstants.SECTOR_COUNT, ImageHandlingConstants.SAMPLES_PER_SECTOR)
            if np.count_nonzero(sectors.mean(axis=1) >= ImageHandlingConstants.MIN_SECTOR_SUPPORT) >= ImageHandlingConstants.MIN_SUPPORTED_SECTORS:
                valid.append(ellipse)

        for outer in sorted(valid, key=lambda e: np.prod(e[1]), reverse=True):
            center, axes, angle = outer
            for inner_center, inner_axes, inner_angle in valid:
                ratios = np.sort(inner_axes) / np.sort(axes)
                center_gap = np.linalg.norm(np.array(center) - inner_center)
                angle_gap = abs(angle - inner_angle) % 180
                angle_matches = min(angle_gap, 180 - angle_gap) < ImageHandlingConstants.MAX_RING_ANGLE_GAP
                if (np.all((ratios > ImageHandlingConstants.INNER_RING_RATIO_MIN) & (ratios < ImageHandlingConstants.INNER_RING_RATIO_MAX))
                        and abs(ratios[0] - ratios[1]) < ImageHandlingConstants.MAX_RING_RATIO_DIFFERENCE
                        and center_gap < min(axes) * ImageHandlingConstants.MAX_CENTER_GAP_RATIO
                        and (max(axes) / min(axes) < ImageHandlingConstants.NEAR_CIRCULAR_AXIS_RATIO or angle_matches)):
                    return outer, (inner_center, inner_axes, inner_angle)
        return None
