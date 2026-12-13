#!/usr/bin/env python3

import argparse
import requests
import os
import subprocess
import time
from typing import Callable, Iterable

PUBLISH_TOKEN = os.environ["PUBLISH_TOKEN"]
VERSION = os.environ["GITHUB_SHA"]

RELEASE_DIR = "release"
REQUEST_TIMEOUT = (15, 300)
MAX_RETRIES = 3
RETRY_BACKOFF_SECONDS = 5

#
# CONFIGURATION PARAMETERS
# Forks should change these to publish to their own infrastructure.
#
ROBUST_CDN_URL = "https://cdn.heretek.online/"
FORK_ID = "heretekrt"


def request_with_retry(description: str, send: Callable[[], requests.Response]) -> requests.Response:
    for attempt in range(1, MAX_RETRIES + 1):
        try:
            resp = send()
            if resp.status_code in (408, 429) or resp.status_code >= 500:
                if attempt < MAX_RETRIES:
                    delay = RETRY_BACKOFF_SECONDS * (2 ** (attempt - 1))
                    print(
                        f"{description} returned HTTP {resp.status_code}; "
                        f"retrying in {delay}s (attempt {attempt}/{MAX_RETRIES})...",
                        flush=True,
                    )
                    time.sleep(delay)
                    continue
            resp.raise_for_status()
            return resp
        except requests.RequestException as err:
            if attempt >= MAX_RETRIES:
                raise
            delay = RETRY_BACKOFF_SECONDS * (2 ** (attempt - 1))
            print(
                f"{description} failed ({type(err).__name__}: {err}); "
                f"retrying in {delay}s (attempt {attempt}/{MAX_RETRIES})...",
                flush=True,
            )
            time.sleep(delay)
    raise RuntimeError(f"{description} failed after {MAX_RETRIES} attempts")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--fork-id", default=FORK_ID)

    args = parser.parse_args()
    fork_id = args.fork_id

    session = requests.Session()
    session.headers = {
        "Authorization": f"Bearer {PUBLISH_TOKEN}",
    }

    print(f"Starting publish on Robust.Cdn for version {VERSION}", flush=True)

    data = {
        "version": VERSION,
        "engineVersion": get_engine_version(),
    }
    headers = {
        "Content-Type": "application/json"
    }
    request_with_retry(
        "publish/start",
        lambda: session.post(
            f"{ROBUST_CDN_URL}fork/{fork_id}/publish/start",
            json=data,
            headers=headers,
            timeout=REQUEST_TIMEOUT,
        ),
    )
    print("Publish successfully started, adding files...", flush=True)

    for file in get_files_to_publish():
        filename = os.path.basename(file)
        print(f"Publishing {file}", flush=True)
        file_headers = {
            "Content-Type": "application/octet-stream",
            "Robust-Cdn-Publish-File": filename,
            "Robust-Cdn-Publish-Version": VERSION
        }

        def upload_file(path: str = file, hdrs: dict[str, str] = file_headers) -> requests.Response:
            with open(path, "rb") as f:
                return session.post(
                    f"{ROBUST_CDN_URL}fork/{fork_id}/publish/file",
                    data=f,
                    headers=hdrs,
                    timeout=REQUEST_TIMEOUT,
                )

        request_with_retry(f"publish/file ({filename})", upload_file)

    print("Successfully pushed files, finishing publish...", flush=True)

    data = {
        "version": VERSION
    }
    headers = {
        "Content-Type": "application/json"
    }
    request_with_retry(
        "publish/finish",
        lambda: session.post(
            f"{ROBUST_CDN_URL}fork/{fork_id}/publish/finish",
            json=data,
            headers=headers,
            timeout=REQUEST_TIMEOUT,
        ),
    )

    print("SUCCESS!", flush=True)


def get_files_to_publish() -> Iterable[str]:
    for file in os.listdir(RELEASE_DIR):
        yield os.path.join(RELEASE_DIR, file)


def get_engine_version() -> str:
    proc = subprocess.run(["git", "describe","--tags", "--abbrev=0"], stdout=subprocess.PIPE, cwd="RobustToolbox", check=True, encoding="UTF-8")
    tag = proc.stdout.strip()
    assert tag.startswith("v")
    return tag[1:] # Cut off v prefix.


if __name__ == '__main__':
    main()
