from dataclasses import dataclass

import numpy as np


@dataclass(frozen=True, eq=False)
class ImageHandlingResult:
    """中心と軸はEXIF補正後の元画像上の外周楕円を表す。座標は左上原点の (x, y)。
    axes は長径・短径の順で単位はpx。angle は右向きから時計回りの長軸角度 [0, 180) で、真円では0。
    """

    image: np.ndarray
    center: tuple[float, float]
    axes: tuple[float, float]
    angle: float
    original_to_output: np.ndarray
    output_to_original: np.ndarray
