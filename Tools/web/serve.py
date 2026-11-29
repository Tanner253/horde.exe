"""Serves the web build on this machine the way the host does: Brotli files with the right headers.

    python serve.py [port]
"""
import http.server
import os
import sys

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Builds", "Web")


class Handler(http.server.SimpleHTTPRequestHandler):
    def __init__(self, *a, **k):
        super().__init__(*a, directory=ROOT, **k)

    def guess_type(self, path):
        p = path[:-3] if path.endswith(".br") else path
        return {".wasm": "application/wasm", ".js": "application/javascript", ".data": "application/octet-stream"}.get(os.path.splitext(p)[1]) or super().guess_type(p)

    def end_headers(self):
        if self.path.split("?")[0].endswith(".br"):
            self.send_header("Content-Encoding", "br")
        self.send_header("Cache-Control", "no-store")
        super().end_headers()

    def log_message(self, *a):
        pass


port = int(sys.argv[1]) if len(sys.argv) > 1 else 8123
print("serving", os.path.abspath(ROOT), "on", port, flush=True)
http.server.ThreadingHTTPServer(("127.0.0.1", port), Handler).serve_forever()
