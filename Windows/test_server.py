"""Несправжній телефон: відповідає так само, як додаток, щоб перевірити програму для Windows."""
import json, urllib.parse
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
FILES = {("Предмет 1", "model.stl"): b"a" * 2000000, ("Предмет 1", "rozmiry.txt"): b"x" * 10, ("..\\..\\evil", "..\\bad.txt"): b"y" * 5}
class H(BaseHTTPRequestHandler):
    def out(self, code, body):
        body = body if isinstance(body, bytes) else json.dumps(body).encode()
        self.send_response(code); self.send_header("Content-Length", str(len(body))); self.end_headers(); self.wfile.write(body)
    def do_GET(self):
        u = urllib.parse.urlparse(self.path); p = [urllib.parse.unquote(x) for x in u.path.split("/")[1:]]
        if p[1] == "hello": return self.out(200, {"app": "skan3d"})
        if p[1] == "pair": return self.out(200, {"token": "T"}) if u.query == "code=111222" else self.out(403, {})
        if self.headers.get("X-Token") != "T": return self.out(401, {})
        if p[1] == "scans":
            s = {}
            for (a, b), d in FILES.items(): s.setdefault(a, []).append({"name": b, "size": len(d), "time": 1})
            return self.out(200, [{"name": a, "files": f} for a, f in s.items()])
        self.out(200, FILES[(p[2], p[3])])
    def do_PUT(self):
        d = self.rfile.read(int(self.headers["Content-Length"]))
        ok = self.headers.get("X-Token") == "T" and len(d) == 700000 and urllib.parse.unquote(self.path).endswith("Деталь №1.stl")
        self.out(200 if ok else 400, {})
    def log_message(self, *a): pass
ThreadingHTTPServer(("127.0.0.1", 8080), H).serve_forever()
