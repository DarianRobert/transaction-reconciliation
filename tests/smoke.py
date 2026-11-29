"""Exercise the running app over HTTP using the bundled CSVs."""

import json
from pathlib import Path
import sys
from time import monotonic, sleep
from urllib.error import HTTPError, URLError
from urllib.request import Request, urlopen
from uuid import uuid4


SAMPLES = (Path(__file__).resolve().parents[1] / "src" / "Reconciliation.Web"
           / "wwwroot" / "samples")


def wait_for_server(base_url):
    deadline = monotonic() + 30
    while monotonic() < deadline:
        try:
            with urlopen(f"{base_url}/api/health", timeout=2) as response:
                assert json.load(response) == {"status": "ok"}
                return
        except (URLError, ConnectionError, TimeoutError):
            sleep(0.5)
    raise RuntimeError("The application did not start within 30 seconds.")


def post_csvs(base_url, statement, ledger):
    boundary = f"sample-{uuid4().hex}"
    parts = []
    for name, content in [("statement", statement), ("ledger", ledger)]:
        header = (
            f"--{boundary}\r\n"
            f'Content-Disposition: form-data; name="{name}"; filename="{name}.csv"\r\n'
            "Content-Type: text/csv\r\n\r\n"
        )
        parts.extend([header.encode(), content, b"\r\n"])
    parts.append(f"--{boundary}--\r\n".encode())

    request = Request(f"{base_url}/api/reconcile", data=b"".join(parts),
                      headers={"Content-Type": f"multipart/form-data; boundary={boundary}"})
    try:
        with urlopen(request, timeout=5) as response:
            assert response.headers.get("Cache-Control") == "no-store"
            return response.status, json.load(response)
    except HTTPError as error:
        with error:
            return error.code, json.load(error)


def main(base_url):
    wait_for_server(base_url)
    statement = (SAMPLES / "statement.csv").read_bytes()
    ledger = (SAMPLES / "ledger.csv").read_bytes()

    with urlopen(base_url, timeout=5) as response:
        assert b"Transaction Reconciliation" in response.read()
    with urlopen(f"{base_url}/samples/statement.csv", timeout=5) as response:
        assert statement == response.read()

    status, result = post_csvs(base_url, statement, ledger)
    assert status == 200, result
    assert result["summary"] == {
        "statementRows": 5, "ledgerRows": 4, "matchedPairs": 2,
        "reviewGroups": 1, "statementOnlyRows": 1, "ledgerOnlyRows": 1,
    }, result
    assert [group["status"] for group in result["groups"]] == [
        "matched", "statementOnly", "needsReview", "ledgerOnly", "matched",
    ], result

    assert post_csvs(base_url, statement, ledger) == (200, result)

    status, error = post_csvs(base_url, b"wrong,columns\n", ledger)
    assert status == 400 and "statement" in error["errors"], error

    status, error = post_csvs(base_url, b"x" * (256 * 1024 + 1), ledger)
    assert status == 413, error
    print("HTTP checks passed for sample files, repeat uploads, CSV validation, and upload limits.")


if __name__ == "__main__":
    main(sys.argv[1].rstrip("/") if len(sys.argv) > 1 else "http://localhost:5080")
