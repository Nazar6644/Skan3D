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
echo "WEB TEST OK"
