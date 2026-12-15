"""Score supplied center points on a ten-zone color chart, without locating marks."""
from collections.abc import Callable
from dataclasses import dataclass
from math import atan2, ceil, cos, degrees, hypot, isfinite, radians, sin

import cv2 as cv
import numpy as np

from .Image.ImageHandlingResult import ImageHandlingResult
from .Image.ImageHandlingExceptions import TargetNotFoundError
from .scan_results import ConfirmedShot

Point = tuple[float, float]


@dataclass(frozen=True)
class ColorTarget:
    """Center and outer radius in the rectified image, measured in pixels."""

    center: Point
    radius: float
    axes: Point | None = None
    angle: float = 0.0

    # Reject unusable geometry before converting pixel distances to scores.
    # Example: a zero radius cannot define any scoring zone.
    def __post_init__(self):
        dimensions = self.axes or (self.radius, self.radius)
        if (
            not all(isfinite(v) for v in (*self.center, self.radius, *dimensions, self.angle))
            or self.radius <= 0
            or min(dimensions) <= 0
        ):
            raise ValueError("Invalid target geometry")

    @classmethod
    def from_image(cls, prepared: ImageHandlingResult):
        hsv = cv.cvtColor(prepared.image, cv.COLOR_BGR2HSV)
        blue = cv.inRange(hsv, (85, 70, 60), (135, 255, 255))
        contours, _ = cv.findContours(blue, cv.RETR_EXTERNAL, cv.CHAIN_APPROX_NONE)
        for contour in sorted(contours, key=cv.contourArea, reverse=True):
            if cv.contourArea(contour) < 0.05 * blue.size:
                break
            if len(contour) < 5:
                continue
            center, diameters, angle = cv.fitEllipse(contour)
            if min(diameters) <= 0 or max(diameters) > 1.3 * min(diameters):
                continue
            # The outer edge of blue is six of the ten equal radial zones.
            axes = tuple(float(diameter) / 1.2 for diameter in diameters)
            target = cls(center, sum(axes) / 2, axes, float(angle))
            if target._matches_bands(hsv):
                return target
        raise TargetNotFoundError("Ten-zone color target not confirmed")

    # Check the midpoint of each paired color band, avoiding printed lines.
    # Example: a lone blue disk lacks the yellow, red, black and white bands.
    def _matches_bands(self, hsv):
        angles = np.arange(48) * (2 * np.pi / 48)
        axes = self.axes or (self.radius, self.radius)
        rotation = radians(self.angle)
        dx = axes[0] * np.cos(angles) * cos(rotation) - axes[1] * np.sin(angles) * sin(rotation)
        dy = axes[0] * np.cos(angles) * sin(rotation) + axes[1] * np.sin(angles) * cos(rotation)
        fraction = (np.arange(10)[:, None] + 0.5) / 10
        x = np.rint(self.center[0] + fraction * dx).astype(int)
        y = np.rint(self.center[1] + fraction * dy).astype(int)
        height, width = hsv.shape[:2]
        valid = (x >= 0) & (x < width) & (y >= 0) & (y < height)
        h, s, v = hsv[y.clip(0, height - 1), x.clip(0, width - 1)].transpose(2, 0, 1)
        vivid = (s >= 70) & (v >= 60)
        bands = [
            vivid & (h >= 15) & (h <= 40),
            vivid & ((h <= 12) | (h >= 165)),
            vivid & (h >= 85) & (h <= 135),
            v <= 95,
            (s <= 80) & (v >= 140),
        ]
        return all((mask & valid)[i:i + 2].mean() >= 0.35 for i, mask in zip(range(0, 10, 2), bands))

    def normalize(self, point: Point | None) -> Point | None:
        if point is None or any(v is None or not isfinite(v) for v in point):
            return None
        dx, dy = point[0] - self.center[0], point[1] - self.center[1]
        if self.axes is None:
            return dx / self.radius, dy / self.radius
        rotation = radians(self.angle)
        x = dx * cos(rotation) + dy * sin(rotation)
        y = -dx * sin(rotation) + dy * cos(rotation)
        return x / self.axes[0], y / self.axes[1]

    def score(self, point: Point | None) -> int | None:
        """Use rectified pixels. A center exactly on a circle belongs to the inner zone."""
        normalized = self.normalize(point)
        if normalized is None:
            return None
        distance = hypot(*normalized)
        if distance > 1 + 1e-12:
            return 0
        return 11 - max(1, ceil((distance - 1e-12) * 10))


def score_points(prepared: ImageHandlingResult, points: list[Point | None]) -> list[ConfirmedShot]:
    """Project EXIF-corrected source pixels, preserving missing positions in the original order."""
    target = ColorTarget.from_image(prepared)
    confirmed = []
    for order, point in enumerate(points, 1):
        if point is None or any(v is None or not isfinite(v) for v in point):
            continue
        x, y, w = prepared.original_to_output @ [*point, 1.0]
        if not isfinite(w) or abs(w) < 1e-12:
            continue
        pixel = (float(x / w), float(y / w))
        score = target.score(pixel)
        normalized = target.normalize(pixel)
        if score is None or normalized is None:
            continue
        nx, ny = normalized
        hour = int((degrees(atan2(nx, -ny)) + 15) // 30) % 12 or 12
        direction = "Center" if hypot(nx, ny) * target.radius <= 0.5 else f"Clock{hour}"
        confirmed.append(ConfirmedShot(order, direction, nx, ny, score))
    return confirmed


@dataclass(frozen=True)
class ColorScorer:
    """Adapter for SCAN_SCORER. Missing coordinates keep their positions as None."""

    points_for: Callable[[ImageHandlingResult, int], list[Point | None]]

    def __call__(self, prepared: ImageHandlingResult, expected: int) -> list[ConfirmedShot]:
        points = self.points_for(prepared, expected)
        if len(points) > expected:
            raise ValueError("More coordinates than requested")
        return score_points(prepared, points)
