"""Build the internal response from confirmed scores, preserving gaps in order."""
from dataclasses import dataclass
from math import isfinite


@dataclass(frozen=True)
class ConfirmedShot:
    order: int
    direction: str
    x: float
    y: float
    score: int


def summarize(expected, confirmed):
    shots = []
    seen = set()
    for shot in confirmed or ():
        if (type(shot.order) is not int or not 1 <= shot.order <= expected or shot.order in seen
                or type(shot.score) is not int or not 0 <= shot.score <= 10
                or not shot.direction.strip() or not isfinite(shot.x) or not isfinite(shot.y)):
            raise ValueError("Invalid confirmed shot")
        seen.add(shot.order)
        shots.append(dict(arrowOrder=shot.order, direction=shot.direction, normalizedX=shot.x, normalizedY=shot.y, score=shot.score))
    if not shots:
        return None
    shots.sort(key=lambda row: row["arrowOrder"])
    status = "completed" if len(shots) == expected else "partial"
    return dict(status=status, expectedCount=expected, detectedCount=len(shots), shots=shots)
