"""장치 이름표만 읽는다 (아무것도 켜지 않음)"""
from eng import *
def devices(): b = C.create_string_buffer(1 << 17); n = D.en_devices(b, 1 << 17); return json.loads(b.value.decode()) if n > 0 else {}
if __name__ == '__main__':
    sys.stdout.reconfigure(encoding='utf-8'); init(); d = devices()
    for k, v in d.items(): print(k, [x['name'] + (' *' if x.get('def') else '') for x in v], flush=True)
    os._exit(0)
