"""Locate arrow tips from colored fletchings and connected shaft line segments."""
from math import cos, hypot, isfinite, radians

import cv2 as cv
import numpy as np

from .Image.ImageHandlingResult import ImageHandlingResult
from .color_scoring import ColorTarget, Point


# Group warm-color components into likely fletchings and discard target markings near the center.
# Example: the 2.jpeg mask groups overlapping red/orange components into five arrow tails.
def _find_fletchings(image: np.ndarray, target: ColorTarget) -> list[Point]:
    hsv = cv.cvtColor(image, cv.COLOR_BGR2HSV)
    masks = (
        cv.inRange(hsv, (5, 120, 90), (27, 255, 255)),
        cv.inRange(hsv, (0, 100, 70), (12, 255, 255)),
    )
    groups: list[dict[str, float]] = []
    for mask in masks:
        count, _, stats, centers = cv.connectedComponentsWithStats(mask, 8)
        for index in range(1, count):
            area = float(stats[index, cv.CC_STAT_AREA])
            width = int(stats[index, cv.CC_STAT_WIDTH])
            height = int(stats[index, cv.CC_STAT_HEIGHT])
            if area < 250 or area > 8000 or max(width, height) < 20:
                continue
            x, y = (float(value) for value in centers[index])
            group = next(
                (item for item in groups if hypot(item["x"] / item["area"] - x, item["y"] / item["area"] - y) < 85),
                None,
            )
            if group is None:
                groups.append({"x": x * area, "y": y * area, "area": area})
            else:
                group["x"] += x * area
                group["y"] += y * area
                group["area"] += area

    radius = target.radius
    tails = []
    for group in groups:
        x, y = group["x"] / group["area"], group["y"] / group["area"]
        distance = hypot(x - target.center[0], y - target.center[1])
        if group["area"] >= 700 and 0.25 * radius <= distance <= 1.1 * radius:
            tails.append((group["area"], (x, y)))
    tails.sort(key=lambda item: item[0], reverse=True)
    return sorted((point for _, point in tails), key=lambda point: (point[1], point[0]))


# Follow aligned shaft segments from a tail, stopping at gaps that indicate unrelated target lines.
# Example: 2.jpeg's diagonal shaft ends near its tip, before a separate printed ring line.
def _find_shaft_tip(
    segments: list[tuple[np.ndarray, np.ndarray, float]], tail: Point, target: ColorTarget
) -> Point | None:
    center = np.asarray(target.center, dtype=float)
    origin = np.asarray(tail, dtype=float)
    toward_center = center - origin
    distance_to_center = float(np.linalg.norm(toward_center))
    if distance_to_center <= 0:
        return None
    toward_center /= distance_to_center

    seeds = []
    for start, end, length in segments:
        vector = end - start
        direction = vector / length
        alignment = abs(float(np.dot(direction, toward_center)))
        relative = origin - start
        offset = abs(float(direction[0] * relative[1] - direction[1] * relative[0]))
        projections = sorted(float(np.dot(point - origin, toward_center)) for point in (start, end))
        if alignment >= cos(radians(35)) and offset <= 65 and projections[1] >= 40 and projections[0] <= 220:
            seeds.append((length * alignment / (1 + offset * 0.02), start, end, length))
    if not seeds:
        return None

    _, seed_start, seed_end, seed_length = max(seeds, key=lambda item: item[0])
    axis = (seed_end - seed_start) / seed_length
    if np.dot(axis, toward_center) < 0:
        axis = -axis
    normal = np.array([-axis[1], axis[0]])
    baseline = origin + normal * float(np.dot(seed_start - origin, normal))
    seed_projection = sorted(float(np.dot(point - baseline, axis)) for point in (seed_start, seed_end))
    limit = distance_to_center + target.radius * 0.1
    intervals = []
    for start, end, length in segments:
        direction = (end - start) / length
        if abs(float(np.dot(direction, axis))) < cos(radians(8)):
            continue
        offset = max(abs(float(np.dot(point - baseline, normal))) for point in (start, end))
        if offset > 30:
            continue
        projections = sorted(float(np.dot(point - baseline, axis)) for point in (start, end))
        if projections[1] <= limit and projections[1] >= 0:
            intervals.append((projections[0], projections[1]))
    seed_intervals = [
        interval for interval in intervals
        if interval[0] <= seed_projection[1] + 25 and interval[1] >= seed_projection[0] - 25
    ]
    if not seed_intervals:
        return None

    endpoint = max(interval[1] for interval in seed_intervals)
    for start, end in sorted(intervals):
        if start <= endpoint + 35 and end > endpoint:
            endpoint = end
    tip = baseline + axis * endpoint
    if hypot(*target.normalize((float(tip[0]), float(tip[1])))) > 1.1:
        return None
    return float(tip[0]), float(tip[1])


def locate_arrow_points(prepared: ImageHandlingResult, expected: int) -> list[Point | None]:
    """Return one detected source-image point or an explicit unknown for every requested arrow."""
    target = ColorTarget.from_image(prepared)
    tails = _find_fletchings(prepared.image, target)
    if len(tails) > expected:
        return [None] * expected
    gray = cv.cvtColor(prepared.image, cv.COLOR_BGR2GRAY)
    edges = cv.Canny(cv.GaussianBlur(gray, (5, 5), 1.2), 45, 130)
    lines = cv.HoughLinesP(edges, 1, np.pi / 180, 40, minLineLength=35, maxLineGap=20)
    segments = []
    line_values = np.empty((0, 4), dtype=int) if lines is None else np.asarray(lines).reshape(-1, 4)
    for line in line_values:
        start = line[:2].astype(float)
        end = line[2:].astype(float)
        length = float(np.linalg.norm(end - start))
        if length >= 35:
            segments.append((start, end, length))

    points: list[Point | None] = [None] * expected
    for index, tail in enumerate(tails):
        tip = _find_shaft_tip(segments, tail, target)
        if tip is None:
            continue
        x, y, w = prepared.output_to_original @ [tip[0], tip[1], 1.0]
        if isfinite(w) and abs(w) >= 1e-12 and isfinite(x) and isfinite(y):
            points[index] = (float(x / w), float(y / w))
    return points
