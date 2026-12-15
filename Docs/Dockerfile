FROM python:3.12-slim
WORKDIR /docs
COPY requirements.txt /tmp/requirements.txt
RUN python -m pip install --no-cache-dir --disable-pip-version-check -r /tmp/requirements.txt
ENTRYPOINT ["python", "-B", "-X", "utf8", "merge_documents.py"]
