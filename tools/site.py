"""Сайт на http://127.0.0.1:8123 без кэша: обновил страницу - видишь последние файлы."""
import functools, http.server, pathlib


class Fresh(http.server.SimpleHTTPRequestHandler):
    def end_headers(self):
        self.send_header("Cache-Control", "no-store")
        super().end_headers()


root = pathlib.Path(__file__).resolve().parent.parent / "site"
http.server.ThreadingHTTPServer(("127.0.0.1", 8123), functools.partial(Fresh, directory=str(root))).serve_forever()
