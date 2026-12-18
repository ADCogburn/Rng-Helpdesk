import sys, json
d = json.load(sys.stdin)
if 'result' not in d:
    print(json.dumps(d)[:600])
for e in d.get('result', {}).get('events', {}).get('events', []) or []:
    m = e.get('$metadata', {})
    t = m.get('message') or m.get('error') or ''
    if t.startswith(('GET ', 'POST ', 'PUT ', 'API container ready')):
        continue
    print(e.get('timestamp'), t[:400])
