import unittest
from dataclasses import replace
from pathlib import Path

import cv2 as cv
import numpy as np

from Api.Services.Scan.color_scoring import ColorTarget, score_points
from Api.Services.Scan.Image.ImageHandling import ImageHandling, TargetNotFoundError
from Api.Services.Scan.scan_results import summarize
from config.settings import SCAN_SCORER


class ZoneTests(unittest.TestCase):
    def test_all_boundaries(self):
        target = ColorTarget((118, 90), 100)
        self.assertEqual(target.score((118, 90)), 10)
        for i in range(1, 11):
            with self.subTest(boundary=i):
                self.assertEqual(target.score((118 + i * 10, 90)), 11 - i)
                self.assertEqual(target.score((118, 90 + i * 10 - .001)), 11 - i)
                self.assertEqual(target.score((118 - i * 10 - .001, 90)), 10 - i)

    def test_unknown_and_zero(self):
        target = ColorTarget((50, 50), 40)
        for unknown in (None, (None, 2), (np.nan, 3), (4, np.inf)):
            self.assertIsNone(target.score(unknown))
        self.assertEqual(target.score((80, 80)), 0)
        self.assertEqual(target.score((74, 82)), 1)
        with self.assertRaises(ValueError):
            ColorTarget((50, 50), 0)


class ColorImageTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.path = Path(__file__).resolve().parents[2] / "frontend/public/mock-target.png"
        cls.prepared = ImageHandling().preprocess_with_result(cls.path.read_bytes())

    def test_sample_all_zones(self):
        points = [(240 + 20 * i + 10, 320) for i in range(11)]
        self.assertEqual([shot.score for shot in score_points(self.prepared, points)], list(range(10, -1, -1)))

    def test_default_detector_scores_five_arrows_in_photo(self):
        image = Path(__file__).resolve().parents[2] / "frontend/public/2.jpeg"
        prepared = ImageHandling().preprocess_with_result(image.read_bytes())
        result = summarize(5, SCAN_SCORER(prepared, 5))
        self.assertEqual(result["status"], "completed")
        self.assertEqual(result["detectedCount"], 5)
        self.assertEqual([shot["arrowOrder"] for shot in result["shots"]], [1, 2, 3, 4, 5])
        self.assertTrue(all(0 <= shot["score"] <= 10 for shot in result["shots"]))
        self.assertIsNone(summarize(4, SCAN_SCORER(prepared, 4)))

    def test_partial_includes_zero(self):
        points = [(240, 320), None, (450, 320), (240, 250)]
        result = summarize(4, score_points(self.prepared, points))
        self.assertNotIn("totalScore", result)
        self.assertEqual((result["status"], result["detectedCount"]), ("partial", 3))
        self.assertEqual([s["arrowOrder"] for s in result["shots"]], [1, 3, 4])
        self.assertEqual([s["score"] for s in result["shots"]], [10, 0, 7])
        self.assertIsNone(summarize(2, score_points(self.prepared, [None, None])))

    def test_shifted_synthetic(self):
        image = np.full((440, 550, 3), 235, np.uint8)
        for radius, color in [(160, (30, 30, 30)), (120, (240, 130, 30)), (80, (20, 20, 230)), (40, (10, 220, 250))]:
            cv.circle(image, (216, 218), radius, color, -1)
        prepared = replace(self.prepared, image=image, original_to_output=np.array([[2., 0, 16], [0, 2., 18], [0, 0, 1]]))
        result = summarize(2, score_points(prepared, [(100, 100), (100, 165)]))
        self.assertNotIn("totalScore", result)
        self.assertEqual(result["status"], "completed")
        self.assertEqual([shot["score"] for shot in result["shots"]], [10, 4])

    def test_reject_wrong_bands(self):
        image = np.full_like(self.prepared.image, 250)
        cv.circle(image, (200, 200), 120, (255, 0, 0), -1)
        with self.assertRaises(TargetNotFoundError):
            ColorTarget.from_image(replace(self.prepared, image=image))
