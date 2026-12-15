from .analysis import preprocess
from django.contrib import admin
from django.http import JsonResponse
from django.urls import path


def health(request):
    return JsonResponse({"status": "ok"})


urlpatterns = [
    path("internal/scan/preprocess/", preprocess),
    path("admin/", admin.site.urls),
    path("api/health/", health),
]
