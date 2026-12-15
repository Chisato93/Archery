import logging
from django.conf import settings
from Api.Services.Scan.scan_results import summarize
from threading import BoundedSemaphore

from rest_framework.decorators import api_view, authentication_classes, permission_classes
from rest_framework.response import Response

from Api.Services.Scan.Image.ImageHandling import ImageHandling
from Api.Services.Scan.Image.ImageHandlingExceptions import InvalidImageError, TargetNotFoundError

MAX_IMAGE_BYTES = 10 * 1024 * 1024
slots = BoundedSemaphore(2)
logger = logging.getLogger(__name__)


@api_view(["POST"])
@authentication_classes([])
@permission_classes([])
def preprocess(request):
    if request.content_type != "application/octet-stream":
        return Response({"code": "UNSUPPORTED_FORMAT"}, status=415)
    count = request.query_params.get("expectedCount", "4")
    if count not in ("2", "3", "4", "5", "6"):
        return Response({"code": "INVALID_COUNT"}, status=400)
    expected = int(count)
    if not slots.acquire(blocking=False):
        return Response({"code": "BUSY"}, status=503)
    try:
        data = request.read(MAX_IMAGE_BYTES + 1)
        if len(data) > MAX_IMAGE_BYTES:
            return Response({"code": "FILE_SIZE_EXCEEDED"}, status=413)
        prepared = ImageHandling().preprocess_with_result(data)
        scorer = getattr(settings, "SCAN_SCORER", None)
        if not callable(scorer):
            return Response({"code": "SCORER_UNAVAILABLE"}, status=503)
        result = summarize(expected, scorer(prepared, expected))
        if result is None:
            return Response({"code": "NO_RESULTS"}, status=422)
        return Response(result)
    except InvalidImageError:
        return Response({"code": "INVALID_IMAGE"}, status=400)
    except TargetNotFoundError:
        return Response({"code": "TARGET_NOT_FOUND"}, status=422)
    except Exception:
        logger.exception("Image preprocessing failed")
        return Response({"code": "PROCESSING_ERROR"}, status=500)
    finally:
        slots.release()
