#!/bin/bash
set -euo pipefail
swiftc -o /tmp/web Sources/WebServer.swift Sources/ScanStore.swift Tests/main.swift
/tmp/web & PID=$!
trap 'kill $PID' EXIT
B=http://127.0.0.1:8080
for i in $(seq 20); do curl -s -o /dev/null $B/ && break; sleep 0.5; done
code() { curl -s -o /dev/null -w '%{http_code}' --path-as-is "$1"; }
[ "$(code $B/)" = 404 ]; [ "$(code $B/000000)" = 404 ]
[ "$(code $B/123456/file/..%2F..%2Fetc/passwd)" = 404 ]
curl -sf $B/123456 > /tmp/p.html; grep -q model.stl /tmp/p.html
F=$(grep -o '/123456/file/[^"]*model.stl' /tmp/p.html | head -1)
Z=$(grep -o '/123456/zip/[^"]*' /tmp/p.html | head -1)
curl -sf "$B$F" -o /tmp/dl.stl; cmp /tmp/dl.stl /tmp/scan/model.stl
curl -sf "$B$Z" -o /tmp/dl.zip; unzip -t /tmp/dl.zip
# Програма для Windows
[ "$(code $B/api/scans)" = 401 ]; [ "$(code "$B/api/pair?code=1")" = 403 ]
T=$(curl -sf "$B/api/pair?code=123456" | python3 -c 'import json,sys; print(json.load(sys.stdin)["token"])')
curl -sf -H "X-Token: $T" $B/api/scans | python3 -c '
import json,sys,urllib.parse
s=json.load(sys.stdin); s=[x for x in s if x["name"].startswith("Предмет")][0]
f=[x for x in s["files"] if x["name"]=="model.stl"][0]; assert f["size"]==3000000, f
print(urllib.parse.quote(s["name"]))' > /tmp/name
curl -sf -H "X-Token: $T" "$B/api/file/$(cat /tmp/name)/model.stl" -o /tmp/api.stl; cmp /tmp/api.stl /tmp/scan/model.stl
[ "$(curl -s -o /dev/null -w '%{http_code}' -T /tmp/dl.stl $B/api/upload/x.stl)" = 401 ]
curl -sf -H "X-Token: $T" -T /tmp/dl.stl "$B/api/upload/%D0%BA%D1%83%D0%B1.stl"
curl -sf -H "X-Token: $T" -T /tmp/p.html --path-as-is "$B/api/upload/..%2F..%2Fevil.txt" || true
[ ! -e "$HOME/evil.txt" ]; cmp /tmp/dl.stl "$HOME/Documents/З комп'ютера/куб.stl"
for i in $(seq 12); do code "$B/api/pair?code=2" >/dev/null; done
[ "$(code "$B/api/pair?code=123456")" = 403 ]; [ "$(curl -s -o /dev/null -w '%{http_code}' -H "X-Token: $T" $B/api/scans)" = 200 ]
echo "WEB TEST OK"
