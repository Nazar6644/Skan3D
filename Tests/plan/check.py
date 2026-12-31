import ezdxf
d = ezdxf.readfile('/tmp/plan.dxf'); a = d.audit(); assert not a.errors, a.errors
m = d.modelspace(); w = [e for e in m.query('LINE') if e.dxf.layer == 'STINY']
assert len(w) == 6 and max(round((e.dxf.end - e.dxf.start).magnitude) for e in w) == 4860
t = [e.dxf.text for e in m.query('TEXT')]; assert '4860' in t and 'Krislo' in t, t
print('PLAN TEST OK')
