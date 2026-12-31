import struct
d = open('/tmp/t.s3d', 'rb').read(); assert d[:4] == b'S3D1'; p = 4
for i in range(2):
    f = struct.unpack_from('<20f5I', d, p); p += 100
    assert f[12:16] == (1, 2, 3, 1) and f[16:] == (700, 701, 480, 360, 960, 720, 3, 2, 4), f
    assert d[p:p + 4] == bytes([1, 2, 3, i]); p += 4
    assert struct.unpack_from('<6H', d, p) == (1000, 2000, 3000, 4000, 5000, 6000); p += 12
    assert d[p:p + 6] == bytes([0, 1, 2, 2, 1, 0]); p += 6
assert p == len(d); print('FRAMES TEST OK')
