#!/bin/bash
set -euo pipefail
swiftc -o /tmp/web Sources/WebServer.swift Sources/ScanStore.swift Sources/SecureLink.swift Tests/main.swift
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
# Без зашифрованого каналу програмні адреси недоступні
[ "$(code $B/scans)" = 404 ]
for i in $(seq 12); do code "$B/000000" >/dev/null; done
[ "$(code $B/123456)" = 404 ]
# Справжній клієнт із програми для Windows говорить зі справжнім сервером додатка
dotnet run --project Tests/interop -c Release -- 127.0.0.1:8080 1234567890123456 /tmp/pc
cmp "/tmp/pc/scans/$(basename "$(readlink /tmp/scan)")/model.stl" /tmp/scan/model.stl
cmp /tmp/pc/up.stl "$HOME/Documents/З комп'ютера/up.stl"
[ ! -e "$HOME/evil.txt" ]
echo "WEB TEST OK"
