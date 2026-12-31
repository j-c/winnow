# Writes a version into the published image of its commit, so that Winnow can show it: the image is built and tested before it gets one.
# Only settings are added here. Every file stays the one that was tested, and publish_image.py checks that.
ARG IMAGE=winnow:dev
FROM ${IMAGE}
ARG VERSION
ENV WINNOW_VERSION=${VERSION}
LABEL org.opencontainers.image.version=${VERSION}
