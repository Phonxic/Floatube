from pathlib import Path
import subprocess,struct,json,time,ctypes,re,sys
from ctypes import wintypes as w
root=Path(sys.argv[1]) if len(sys.argv)>1 else Path(__file__).resolve().parents[2]/'builds/Floatube-v0.3.4-win-x64-portable'
app=root/'程式檔案/Floatube.exe'; data=app.parent/'Data';data.mkdir(exist_ok=True)
(data/'settings.json').write_text(json.dumps({'Opacity':61,'Pinned':False,'Dock':'bottom'}),encoding='utf-8')
origin='chrome-extension://dklehebgcmjkpfckijndndmoahdokddc/'
u=ctypes.WinDLL('user32',use_last_error=True)
u.GetPropW.argtypes=[w.HWND,w.LPCWSTR];u.GetPropW.restype=w.HANDLE
u.GetWindowThreadProcessId.argtypes=[w.HWND,ctypes.POINTER(w.DWORD)]
u.IsIconic.argtypes=[w.HWND];u.ShowWindow.argtypes=[w.HWND,ctypes.c_int]
u.GetWindowRect.argtypes=[w.HWND,ctypes.POINTER(w.RECT)]
u.GetLayeredWindowAttributes.argtypes=[w.HWND,ctypes.POINTER(w.DWORD),ctypes.POINTER(w.BYTE),ctypes.POINTER(w.DWORD)]
u.PostMessageW.argtypes=[w.HWND,w.UINT,w.WPARAM,w.LPARAM]
callback=ctypes.WINFUNCTYPE(w.BOOL,w.HWND,w.LPARAM)
u.EnumWindows.argtypes=[callback,w.LPARAM]
sid=re.search(r'S-1-5-\d+(?:-\d+)+',subprocess.check_output(['whoami','/user','/fo','csv','/nh']).decode(errors='replace'))[0]
property='Floatube.Player.v1.'+sid
results=[]; owned=set()
def check(name,value):
    results.append({'name':name,'pass':bool(value)})
    if not value:raise AssertionError(name)
def windows():
    found=[]
    def visit(h,_):
        if u.GetPropW(h,property):
            pid=w.DWORD();u.GetWindowThreadProcessId(h,ctypes.byref(pid));found.append((h,pid.value))
        return True
    u.EnumWindows(callback(visit),0);return found
def wait(predicate,timeout=25):
    deadline=time.time()+timeout
    while time.time()<deadline:
        value=predicate()
        if value:return value
        time.sleep(.1)
    raise AssertionError('Timeout waiting for expected player state')
def call(id='M7lc1UVf-VE',start=10):
    payload=json.dumps({'action':'open','url':f'https://www.youtube.com/watch?v={id}&t={start}'}).encode()
    p=subprocess.run([str(app),origin],input=struct.pack('<I',len(payload))+payload,stdout=subprocess.PIPE,stderr=subprocess.PIPE,timeout=15)
    assert len(p.stdout)>=4,(p.returncode,p.stderr)
    reply=json.loads(p.stdout[4:]);assert reply.get('ok'),reply
    if not reply.get('reused'):owned.add(reply['pid'])
    return reply
def log():return (data/'session.log').read_text(encoding='utf-8-sig') if (data/'session.log').exists() else ''
def rect(h):
    r=w.RECT();u.GetWindowRect(h,ctypes.byref(r));return (r.left,r.top,r.right,r.bottom)
def alpha(h):
    key=w.DWORD();value=w.BYTE();flags=w.DWORD();assert u.GetLayeredWindowAttributes(h,ctypes.byref(key),ctypes.byref(value),ctypes.byref(flags));return value.value
def close(h):u.PostMessageW(h,0x10,0,0)
try:
    check('isolated baseline has no updated player',not windows())
    first=call();check('cold request creates player',first['reused'] is False)
    h,pid=wait(lambda:next((pair for pair in windows() if pair[1]==first['pid']),None))
    wait(lambda:'startup-video M7lc1UVf-VE start=10' in log())
    before=rect(h);before_alpha=alpha(h)
    second=call('jNQXAC9IVRw',87)
    check('second native request reuses identical PID',second['reused'] is True and second['pid']==pid)
    wait(lambda:'external-video jNQXAC9IVRw start=87' in log())
    check('second request preserves one window',windows()==[(h,pid)])
    check('reuse preserves position, size and opacity',rect(h)==before and alpha(h)==before_alpha)
    u.ShowWindow(h,6);wait(lambda:u.IsIconic(h))
    third=call(start=123)
    wait(lambda:not u.IsIconic(h))
    check('minimized request restores same player',third['pid']==pid and third['reused'])
    check('restore retains alpha',alpha(h)==before_alpha)
    class CopyData(ctypes.Structure):_fields_=[('tag',ctypes.c_size_t),('size',w.DWORD),('data',ctypes.c_void_p)]
    u.SendMessageTimeoutW.argtypes=[w.HWND,w.UINT,w.WPARAM,ctypes.c_void_p,w.UINT,w.UINT,ctypes.POINTER(ctypes.c_size_t)]
    for name,tag,body,size in [('non-YouTube',0x46544231,b'{"url":"file:///C:/Windows/notepad.exe"}',None),('bad JSON',0x46544231,b'xx',None),('bad tag',1,b'{"url":null}',None),('oversized',0x46544231,b'{}',4097)]:
        buffer=ctypes.create_string_buffer(body);message=CopyData(tag,len(body) if size is None else size,ctypes.cast(buffer,ctypes.c_void_p));result=ctypes.c_size_t(999)
        sent=u.SendMessageTimeoutW(h,0x4A,0,ctypes.byref(message),2,3000,ctypes.byref(result))
        check('IPC rejects '+name,bool(sent) and result.value==0)
    again=subprocess.run([str(app),'--url','https://www.youtube.com/watch?v=M7lc1UVf-VE&t=222'],timeout=20)
    check('direct second launch forwards then exits',again.returncode==0 and windows()==[(h,pid)])
    wait(lambda:'external-video M7lc1UVf-VE start=222' in log())
    close(h);wait(lambda:not windows());time.sleep(.3)
    one=subprocess.Popen([str(app),'--url','https://www.youtube.com/watch?v=M7lc1UVf-VE&t=300']);owned.add(one.pid)
    two=subprocess.Popen([str(app),'--url','https://www.youtube.com/watch?v=jNQXAC9IVRw&t=400']);owned.add(two.pid)
    wait(lambda:windows())
    wait(lambda:(one.poll() is not None) != (two.poll() is not None))
    check('simultaneous startup creates one window',len(windows())==1)
    check('racing secondary launch exits cleanly',(one.returncode if one.poll() is not None else two.returncode)==0)
    h2,pid2=windows()[0];owned.add(pid2)
    check('closed player can be restarted',pid2!=pid)
    close(h2);wait(lambda:not windows())
finally:
    for h,pid in windows():
        if pid in owned:close(h)
report=Path(__file__).with_name('reuse-integration-result.json')
report.write_text(json.dumps(results,indent=2),encoding='utf-8')
print(json.dumps({'passed':len(results),'report':str(report)}))
