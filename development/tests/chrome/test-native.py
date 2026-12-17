from pathlib import Path
import subprocess,struct,json,time,os,ctypes,sys
from ctypes import wintypes
root=Path(sys.argv[1]) if len(sys.argv)>1 else Path(__file__).resolve().parents[2]/'builds/Floatube-v0.3.4-win-x64-portable'
app=root/'程式檔案/Floatube.exe'
origin='chrome-extension://dklehebgcmjkpfckijndndmoahdokddc/'
results=[]
def check(name,condition):
    results.append({'name':name,'pass':bool(condition)})
    if not condition: raise AssertionError(name)
def call(message=None,*,source=origin,raw=None):
    if raw is None:
        body=json.dumps(message).encode();raw=struct.pack('<I',len(body))+body
    p=subprocess.run([str(app),source],input=raw,stdout=subprocess.PIPE,stderr=subprocess.PIPE,timeout=15)
    if len(p.stdout)<4: raise AssertionError(f'No response {p.returncode}: {p.stderr!r} {p.stdout!r}')
    n=struct.unpack('<I',p.stdout[:4])[0]
    check('binary frame matches payload',len(p.stdout)==n+4)
    return json.loads(p.stdout[4:])
check('native ping',call({'action':'ping'})['ok'])
for message in [{'action':'other'},{'action':'open','url':'https://example.com/'},{'action':'open','url':'file:///C:/Windows/notepad.exe'},{'action':'open','url':'https://youtube.com.evil.test/watch?v=M7lc1UVf-VE'},{'action':'open','url':'" & calc & "'},{}]:
    check('reject message '+str(message),call(message)['ok'] is False)
check('reject other extension origin',call({'action':'ping'},source='chrome-extension://'+'a'*32+'/')['ok'] is False)
check('reject oversized payload before reading',call(raw=struct.pack('<I',65537))['ok'] is False)
check('reject truncated frame',call(raw=b'\x20\x00')['ok'] is False)
check('reject invalid JSON',call(raw=struct.pack('<I',2)+b'xx')['ok'] is False)
report=Path(__file__).with_name('native-boundaries-result.json')
report.write_text(json.dumps(results,indent=2),encoding='utf-8')
print(json.dumps({'passed':len(results)}))
