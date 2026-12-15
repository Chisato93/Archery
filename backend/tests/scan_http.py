"""Run from backend after dotnet build Api/Archery.Api.csproj."""
import http.client
import json
import os
from pathlib import Path
import socket
import subprocess
import sys
from threading import Thread
import time
from unittest.mock import Mock, patch
from wsgiref.simple_server import make_server

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))
if (ROOT / ".venv/scan-deps").exists():
    sys.path.insert(0, str(ROOT / ".venv/scan-deps"))
os.environ.setdefault("DJANGO_SETTINGS_MODULE", "config.settings")
import cv2 as cv
import numpy as np
from config.wsgi import application
from config.analysis import ImageHandling, slots
from django.test import override_settings
from Api.Services.Scan.scan_results import ConfirmedShot
from Api.Services.Scan.color_scoring import ColorScorer


def check(image, status, expected, mime="image/png", count=None, scores=None):
    body = (b'--scan\r\nContent-Disposition: form-data; name="image"; filename="scan.png"\r\n'
            + b'Content-Type: ' + mime.encode() + b'\r\n\r\n' + (image or b'') + b'\r\n--scan--\r\n')
    if image is None:
        body = b'--scan--\r\n'
    if count is not None:
        field = f'--scan\r\nContent-Disposition: form-data; name="expectedArrowCount"\r\n\r\n{count}\r\n'
        body = field.encode() + body
    conn = http.client.HTTPConnection("127.0.0.1", port, timeout=10)
    conn.request("POST", "/api/v1/scan/target", body, {"Content-Type": "multipart/form-data; boundary=scan"})
    response = conn.getresponse()
    raw = response.read()
    conn.close()
    result = json.loads(raw)
    assert response.status == status and result.get("code", result.get("status")) == expected, (response.status, result)
    assert b"private detail" not in raw
    if status == 200:
        assert result["shots"] and result["detectedCount"] > 0
        assert result["id"] and result["expectedCount"] == (count if count is not None else 4)
        assert "totalScore" not in result
        assert all({"direction", "normalizedX", "normalizedY", "score"} <= row.keys() for row in result["shots"])
        if scores is None:
            assert result["detectedCount"] == result["expectedCount"]
            assert all(0 <= row["score"] <= 10 for row in result["shots"])
        else:
            assert result["detectedCount"] == len(scores)
            actual_scores = [(s["arrowOrder"], s["score"]) for s in result["shots"]]
            assert actual_scores == list(scores.items()), (actual_scores, result["shots"])
    else:
        assert result["statusCode"] == status and "shots" not in result
    print(status, expected, flush=True)
    return result


if __name__ == "__main__":
    with socket.socket() as sock:
        sock.bind(("127.0.0.1", 0))
        port = sock.getsockname()[1]
    blank = np.zeros((400, 500, 3), np.uint8)
    empty = cv.imencode(".png", blank)[1].tobytes()
    for radius in (120, 70):
        cv.circle(blank, (250, 200), radius, (210, 245, 250), 5)
    png = cv.imencode(".png", blank)[1].tobytes()
    server = make_server("127.0.0.1", 0, application)
    Thread(target=server.serve_forever, daemon=True).start()
    env = dict(os.environ, Analysis__BaseUrl=f"http://127.0.0.1:{server.server_port}/", Analysis__TimeoutSeconds="3")
    proc = subprocess.Popen(["dotnet", str(ROOT / "Api/bin/Debug/net10.0/Archery.Api.dll"),
                             "--urls", f"http://127.0.0.1:{port}"], env=env, stdout=subprocess.DEVNULL)
    try:
        for attempt in range(100):
            try:
                with socket.create_connection(("127.0.0.1", port), timeout=.2):
                    break
            except OSError:
                time.sleep(.1)
        upstream = Mock(wraps=application)
        server.set_app(upstream)
        cases = [
            (None, "image/png", 4, 400, "MISSING_FIELD", "画像がないため、再度ご確認ください。"),
            (b"", "image/png", None, 400, "MISSING_FIELD", "画像がないため、再度ご確認ください。"),
            (png, "image/gif", None, 415, "UNSUPPORTED_FORMAT", "指定された画像の形式には対応していません。"),
            (png, "text/plain", None, 400, "INVALID_FORMAT", "画像の形式が正しくありません。"),
            (png[:7], "image/png", None, 400, "INVALID_FORMAT", "画像の形式が正しくありません。"),
            (b"invalid!", "image/jpeg", None, 400, "INVALID_FORMAT", "画像の形式が正しくありません。"),
            (bytes(10485761), "image/png", None, 413, "FILE_SIZE_EXCEEDED", "画像のサイズが上限を超えています。"),
            (png, "image/png", 1, 400, "BAD_REQUEST", "リクエストの内容をご確認ください。"),
            (png, "image/png", 7, 400, "BAD_REQUEST", "リクエストの内容をご確認ください。"),
        ]
        for image, mime, count, status, code, message in cases:
            result = check(image, status, code, mime, count)
            assert result["message"] == message, result
        upstream.assert_not_called()
        print("9 rejected inputs: exact messages, no upstream calls")
        with override_settings(SCAN_SCORER=None):
            missing = check(png, 503, "SCORER_UNAVAILABLE")
            assert missing["message"] == "採点機能が設定されていません。"
        upstream.assert_called_once()
        server.set_app(application)
        jpeg = cv.imencode(".jpg", blank)[1].tobytes()
        with override_settings(SCAN_SCORER=False):
            check(jpeg, 503, "SCORER_UNAVAILABLE", "image/jpeg; charset=binary", count=2)
        with override_settings(SCAN_SCORER=None):
            check(png, 503, "SCORER_UNAVAILABLE", count=6)
        sample_arrows = (ROOT.parent / "frontend/public/2.jpeg").read_bytes()
        check(sample_arrows, 200, "completed", "image/jpeg", count=5)
        check(sample_arrows, 422, "ANALYSIS_FAILED", "image/jpeg", count=4)
        with override_settings(SCAN_SCORER=lambda *_: None):
            check(png, 422, "ANALYSIS_FAILED")
        sample = (ROOT.parent / "frontend/public/mock-target.png").read_bytes()
        with override_settings(SCAN_SCORER=ColorScorer(lambda *_: [(240, 320), None, (450, 320), (240, 250)])):
            check(sample, 200, "partial", count=4, scores={1: 10, 3: 0, 4: 7})
        with override_settings(SCAN_SCORER=ColorScorer(lambda *_: [None, None])):
            check(sample, 422, "ANALYSIS_FAILED", count=2)
        for count, scores in [(4, {1: 10, 2: 9, 4: 7}), (3, {2: 0}), (2, {1: 10, 2: 0}), (6, {})]:
            def score(prepared, requested):
                assert requested == count and prepared.image.size
                return [ConfirmedShot(i, "Center", 0.0, 0.0, n) for i, n in reversed(scores.items())]

            with override_settings(SCAN_SCORER=score):
                if scores:
                    check(png, 200, "completed" if len(scores) == count else "partial", count=count, scores=scores)
                else:
                    check(png, 422, "ANALYSIS_FAILED", count=count)
        with override_settings(SCAN_SCORER=lambda *_: [ConfirmedShot(1, "Center", 0, 0, 11)]):
            check(png, 500, "INTERNAL_SERVER_ERROR")
        invalid = dict(status="partial", expectedCount=4, detectedCount=1,
                       shots=[dict(arrowOrder=1, direction="Center", normalizedX=0, normalizedY=0)])
        with override_settings(SCAN_SCORER=lambda *_: []):
            with patch("config.analysis.summarize", return_value=invalid):
                check(png, 502, "BAD_GATEWAY")
            for state in ("preprocessed", "partial", "completed"):
                reply = dict(status=state, expectedCount=4, detectedCount=0, shots=[])
                with patch("config.analysis.summarize", return_value=reply):
                    check(png, 502, "BAD_GATEWAY")
        check(png[:12], 400, "INVALID_FORMAT")
        check(empty, 422, "ANALYSIS_FAILED")
        with patch.object(ImageHandling, "preprocess_with_result", side_effect=RuntimeError("private detail")):
            check(png, 500, "INTERNAL_SERVER_ERROR")
        with slots, slots:
            check(png, 503, "SERVICE_UNAVAILABLE")

        def malformed(environ, start_response):
            start_response("200 OK", [("Content-Type", "application/json")])
            return [b"{"]

        server.set_app(malformed)
        check(png, 502, "BAD_GATEWAY")
        server.set_app(lambda env, start: time.sleep(3.3) or malformed(env, start))
        check(png, 504, "GATEWAY_TIMEOUT")
        server.shutdown()
        server.server_close()
        check(png, 503, "SERVICE_UNAVAILABLE")
    finally:
        proc.terminate()
        proc.wait()
        server.server_close()
