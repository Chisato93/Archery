import tempfile
import unittest
from io import BytesIO, StringIO
from pathlib import Path
from unittest.mock import patch

import cv2 as cv
import numpy as np
from PIL import Image

from Api.Services.Scan.Image.ImageHandling import (
    ImageHandling,
    ImageLoadError,
    ImageProcessingError,
    InvalidImageError,
    TargetNotFoundError,
)

from Api.Services.Scan.Image.PerspectiveTransformer import PerspectiveTransformer


class ImageHandlingTests(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.path = Path(folder.name) / "input.png"
        self.handler = ImageHandling()

    def test_missing_file(self):
        with self.assertRaises(ImageLoadError) as error:
            self.handler.preprocess(str(self.path))
        self.assertIsInstance(error.exception.__cause__, FileNotFoundError)

    def test_invalid_and_truncated_files(self):
        Image.new("RGB", (128, 128), "red").save(self.path)
        for data in (b"", b"not an image", self.path.read_bytes()[:60]):
            with self.subTest(size=len(data)), self.assertRaises(InvalidImageError) as error:
                self.path.write_bytes(data)
                self.handler.preprocess(str(self.path))
            self.assertIsNotNone(error.exception.__cause__)

    def test_processing_error_preserves_cause(self):
        Image.new("RGB", (128, 128)).save(self.path)
        for failure in (cv.error("blur"), ValueError("shape")):
            with self.subTest(failure=failure), patch.object(cv, "GaussianBlur", side_effect=failure):
                with self.assertRaises(ImageProcessingError) as error:
                    self.handler.preprocess(str(self.path))
                self.assertIs(error.exception.__cause__, failure)

    def test_no_target_remains_distinct(self):
        Image.new("RGB", (128, 128)).save(self.path)
        with self.assertRaises(TargetNotFoundError):
            self.handler.preprocess(str(self.path))

    def test_perspective_and_inverse(self):
        image = np.zeros((800, 800, 3), np.uint8)
        for r in (260, 140):
            cv.circle(image, (400, 400), r, (245, 245, 245), 6)
        angles = np.linspace(0, 2 * np.pi, 100, endpoint=False)
        unit = np.column_stack((np.cos(angles), np.sin(angles)))
        for tilt, scale in [(0, 1), (0.00045, 1), (-0.00045, 3)]:
            with self.subTest(tilt=tilt, scale=scale):
                shift = np.array([[1., 0, -400], [0, 1, -400], [0, 0, 1]])
                projection = np.array([[1., 0.08, 0], [0, 0.73, 0], [0, tilt, 1]])
                matrix = np.diag([scale, scale, 1]) @ np.linalg.inv(shift) @ projection @ shift
                frame = cv.warpPerspective(image, matrix, (800 * scale, 800 * scale))
                self.assertTrue(cv.imwrite(str(self.path), frame))
                result = self.handler.preprocess(str(self.path))
                self.assertEqual(result.shape[0], result.shape[1])
                center = (result.shape[0] - 1) / 2
                for radius in (260, 140):
                    ring = (400 + radius * unit)[None, :, :]
                    original = cv.perspectiveTransform(ring, matrix)
                    corrected = cv.perspectiveTransform(original, self.handler.original_to_output)
                    distances = np.linalg.norm(corrected - center, axis=2)
                    self.assertLess(np.ptp(distances) / distances.mean(), 0.04)
                    restored = cv.perspectiveTransform(corrected, self.handler.output_to_original)
                    np.testing.assert_allclose(restored, original, atol=1e-6, rtol=0)
        self.path.unlink()
        with self.assertRaises(ImageLoadError):
            self.handler.preprocess(str(self.path))
        self.assertIsNone(self.handler.output_to_original)
        self.assertIsNone(self.handler.original_to_output)

    def test_inconsistent_rings(self):
        outer = ((400, 400), (500, 400), 0)
        inner = ((400, 400), (260, 160), 0)
        with self.assertRaisesRegex(ImageProcessingError, "同心円"):
            transformer = PerspectiveTransformer(np.zeros((800, 800, 3), np.uint8))
            transformer.transform((outer, inner), np.zeros((800, 800), np.uint8))

    def test_input_forms_match(self):
        image = np.zeros((400, 500, 3), np.uint8)
        for radius in (120, 70):
            cv.circle(image, (250, 200), radius, (240, 200, 150), 5)
        for extension in (".png", ".jpg"):
            path = self.path.with_suffix(extension)
            self.assertTrue(cv.imwrite(str(path), image))
            expected = self.handler.preprocess(image_path=str(path))
            data = path.read_bytes()
            with path.open("rb") as file, BytesIO(data) as buffer:
                for stream in (file, buffer):
                    stream.seek(8)
                    np.testing.assert_array_equal(self.handler.preprocess(stream), expected)
                    self.assertEqual(stream.tell(), 8)
                np.testing.assert_array_equal(self.handler.preprocess(path), expected)
            path.unlink()
            np.testing.assert_array_equal(self.handler.preprocess(data), expected)

    def test_nonseekable_input(self):
        class ForwardOnly(BytesIO):
            def seekable(self):
                return False

            def seek(self, *args):
                raise AssertionError("unexpected seek")

        data = cv.imencode(".png", np.zeros((100, 100, 3), np.uint8))[1].tobytes()
        with ForwardOnly(b"prefix" + data) as stream:
            stream.read(6)
            with self.assertRaises(TargetNotFoundError):
                self.handler.preprocess(stream)
            self.assertEqual(stream.read(), b"")

    def test_stream_errors(self):
        with BytesIO(b"invalid") as stream:
            stream.seek(2)
            with self.assertRaises(InvalidImageError):
                self.handler.preprocess(stream)
            self.assertEqual(stream.tell(), 2)
            with patch.object(stream, "read", side_effect=OSError("read failed")):
                with self.assertRaises(ImageLoadError):
                    self.handler.preprocess(stream)
            self.assertEqual(stream.tell(), 2)
        with self.assertRaises(ImageLoadError):
            self.handler.preprocess(stream)
        for source in (b"", b"broken", StringIO("text"), None):
            with self.subTest(source=source), self.assertRaises(InvalidImageError):
                self.handler.preprocess(source)

    def test_result_in_original_coordinates(self):
        image = np.zeros((1301, 2103, 3), np.uint8)
        for axes in ((420, 280), (210, 140)):
            cv.ellipse(image, (1120, 621), axes, 32, 0, 360, (220, 240, 250), 8)
        data = cv.imencode(".png", image)[1].tobytes()
        result = self.handler.preprocess_with_result(data)
        np.testing.assert_allclose(result.center, (1120, 621), atol=2)
        np.testing.assert_allclose(result.axes, (840, 560), atol=14)
        self.assertAlmostEqual(result.angle, 32, delta=1)
        np.testing.assert_allclose(result.output_to_original @ result.original_to_output, np.eye(3), atol=1e-8)
        np.testing.assert_array_equal(result.image, self.handler.preprocess(data))
        with self.assertRaises(InvalidImageError):
            self.handler.preprocess(b"invalid")
        self.assertIsNone(self.handler.original_to_output)
        self.assertEqual(result.original_to_output.shape, (3, 3))

    def test_front_result_matches_legacy_image(self):
        image = np.zeros((400, 500, 3), np.uint8)
        for radius in (120, 70):
            cv.circle(image, (250, 200), radius, (210, 245, 250), 5)
        data = cv.imencode(".png", image)[1].tobytes()
        result = self.handler.preprocess_with_result(data)
        np.testing.assert_array_equal(result.image, self.handler.preprocess(image_path=data))
        np.testing.assert_allclose(result.center, (250, 200), atol=1)
        self.assertGreaterEqual(result.axes[0], result.axes[1])
        self.assertTrue(0 <= result.angle < 180)
