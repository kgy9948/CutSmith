"""영어 번역이 없는 화면 글자 찾기"""
import re, glob, sys; sys.stdout.reconfigure(encoding='utf-8')
have = set()
for f in ('src/Kit/kit.i18n_en.tsv', 'src/i18n_en.tsv'):
    for l in open(f, encoding='utf-8'):
        if '\t' in l: have.add(l.split('\t')[0])
seen = []
for f in sorted(glob.glob('src/*.cs')):
    if re.search('UiTest|Script', f): continue
    t = open(f, encoding='utf-8').read(); t = re.sub(r'(?m)^\s*//.*$', '', t); t = re.sub(r'   // .*', '', t); t = re.sub(r'Kit\.Log\("[^"]*"', '', t)
    for m in re.finditer(r'"((?:[^"\\]|\\.)*)"', t):
        s = m.group(1)
        if re.search('[가-힣]', s) and s not in seen and s not in have: seen.append(s)
print('\n'.join(seen))
