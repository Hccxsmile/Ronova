"""Run from any directory. Use --approve only after reviewing translated changes."""
import json,re,sys,hashlib
from pathlib import Path

root=Path(__file__).resolve().parents[1]/'pack/Ronova/localization'
langs='zhs eng jpn kor rus esp spa deu fra'.split()
lock=Path(__file__).with_name('Localization.lock.json')
def unique(items):
    data=dict(items)
    if len(data)!=len(items):raise ValueError('duplicate localization key')
    return data
def read(p):
    return json.loads(p.read_text(encoding='utf-8-sig'),object_pairs_hook=unique)
def tables(lang):
    return {p.name+'/'+k:s for p in sorted((root/lang).glob('*.json')) for k,s in read(p).items()}
def signature(s,strict):
    for name in re.findall(r'\{(\w+):plural(?:\(ru\))?:',s):
        if not re.search(r'\{'+name+r'(?:\}|:diff\(\))',s):raise ValueError(s)
    s=re.sub(r'\{\w+:plural(?:\(ru\))?:[^{}]*\}','',s)
    return sorted(re.findall(r'\{\w+(?::\w+\(\)|:\w+:)?',s))
def tags(s):
    stack=[];out=[]
    for k in re.findall(r'\[([^\]]+)\]',s):
        if k.startswith('/'):
            if not stack or stack.pop()!=k[1:]:raise ValueError(s)
        else:stack.append(k.split('=')[0]);out.append(k)
    if stack:raise ValueError(s)
    return out
data={l:tables(l) for l in langs}
ref=data['eng']
errors=[]
for l,t in data.items():
    for k in t.keys()^ref.keys():errors.append((l,k,'keys'))
    for k in t.keys()&ref.keys():
        a,b=ref[k],t[k]
        strict=l in langs[4:]
        if bool(a.strip())!=bool(b.strip()) or '�' in b or b.count('{')!=b.count('}'):errors.append((l,k,'empty/invalid'))
        if signature(a,strict)!=signature(b,strict):errors.append((l,k,'args'))
        if strict and (a.count(':plural:')>b.count(':plural:')+b.count(':plural(ru):') or tags(a)!=tags(b) or a.count('\n')!=b.count('\n') or a.count('\\n')!=b.count('\\n')):errors.append((l,k,'markup'))
        if strict and re.search('[\u4e00-\u9fff]',b):errors.append((l,k,'untranslated'))
if errors:sys.exit(str(errors[:20]))
snapshot={k:[hashlib.sha256(data[l][k].encode()).hexdigest()[:16] for l in langs] for k in sorted(ref)}
if '--approve' in sys.argv:
    lock.write_text(json.dumps(snapshot,ensure_ascii=False,separators=(',',':')).replace('],"','],\n"')+'\n',encoding='utf8')
old=read(lock)
for k in sorted(old.keys()|snapshot.keys()):
    if old.get(k)!=snapshot.get(k):
        changed=[l for i,l in enumerate(langs) if k not in old or k not in snapshot or old[k][i]!=snapshot[k][i]]
        errors.append((k,changed))
if errors:sys.exit('Review all locales, then run Check-Localization.py --approve. Changed: '+str(errors[:15]))
print('PASS:',len(ref),'keys x',len(langs),'locales, markup, variables and reviewed text.')

# A reused resource pack must contain these exact JSON files, even after approval.
if '--pack' in sys.argv:
    import struct
    with Path(sys.argv[sys.argv.index('--pack')+1]).open('rb') as f:
        header=f.read(112)
        if header[:4]!=b'GDPC' or struct.unpack_from('<I',header,4)[0]!=3:
            sys.exit('Unsupported PCK header. Rebuild resources.')
        base,directory=struct.unpack_from('<QQ',header,24)
        f.seek(directory)
        def u32():
            return struct.unpack('<I',f.read(4))[0]
        required={'Ronova/localization/'+p.relative_to(root).as_posix():p for p in root.glob('*/*.json')}
        for _ in range(u32()):
            name=f.read(u32()).rstrip(bytes(1)).decode()
            offset,size=struct.unpack('<QQ',f.read(16))
            f.read(20)
            if name not in required:continue
            cursor=f.tell()
            f.seek(base+offset)
            if f.read(size)!=required.pop(name).read_bytes():
                sys.exit('Rebuild resources. Stale localization in PCK: '+name)
            f.seek(cursor)
        if required:sys.exit('Missing localization in PCK: '+str(list(required)))
        print('PASS: packed localization matches source.')
