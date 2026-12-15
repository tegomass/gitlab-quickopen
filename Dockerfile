FROM python:3.13-slim
LABEL org.opencontainers.image.source="https://github.com/tegomass/quickopen-for-gitlab" \
      org.opencontainers.image.description="Fuzzy search suggestions for your GitLab projects" \
      org.opencontainers.image.licenses="MIT"
RUN useradd --system --uid 10001 --no-create-home app \
 && mkdir /data && chown app /data
COPY app.py /app/app.py
USER app
ENV PYTHONDONTWRITEBYTECODE=1 CACHE_PATH=/data/projects.json PORT=8000
EXPOSE 8000
HEALTHCHECK --interval=60s --timeout=5s --start-period=60s \
  CMD python -c "import urllib.request; urllib.request.urlopen('http://127.0.0.1:8000/health', timeout=4)"
CMD ["python", "-u", "/app/app.py"]
