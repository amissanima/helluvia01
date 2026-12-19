"""Private tML processes: never operate on existing clients; never bind a wildcard."""
import argparse, contextlib, hashlib, json, os, shutil, socket, subprocess, time, uuid
from pathlib import Path
import xml.etree.ElementTree as ET

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
LIVE = ROOT.parents[1]
TML = Path(next(n.attrib['Project'] for n in ET.parse(ROOT.parent / 'tModLoader.targets').iter() if n.tag.endswith('Import'))).parent
SCRATCH = Path(os.environ['LOCALAPPDATA'])/'hermes/cache/scratch'

def newdir(prefix):
    p = SCRATCH / (prefix + '-' + uuid.uuid4().hex[:12]); p.mkdir(parents=True); return p

def digest(p):
    with p.open('rb') as f: return hashlib.file_digest(f,'sha256').hexdigest()

def profile(run, role, packages=()):
    p = run/role; mods = p/'Mods'; mods.mkdir(parents=True); (p/'Worlds').mkdir(); (p/'Players').mkdir()
    for pkg in packages: shutil.copyfile(pkg, mods/pkg.name)
    (mods/'enabled.json').write_text(json.dumps([pkg.stem for pkg in packages]))
    old=json.loads((LIVE/'config.json').read_text(encoding='utf-8-sig'))
    config={k:v for k,v in old.items() if k.startswith(('LastLaunched','SeenFirstLaunch','LastPreview'))}
    config.update(Language='en-US',Fullscreen=False,WindowBorderless=False,WindowMaximized=False,DisplayWidth=800,DisplayHeight=600,AutoPause=False,AutoSave=False,ThrottleWhenInactive=False,VolumeSound=0.0,VolumeMusic=0.0,VolumeAmbient=0.0,ShowNewUpdatedModsInfo=False,ShowModMenuNotifications=False,WarnedFamilyShareDontShowAgain=True)
    (p/'config.json').write_text(json.dumps(config)); return p

def cmd(p): return [str(TML/'dotnet/dotnet.exe'), 'tModLoader.dll','-tmlsavedirectory',str(p),'-savedirectory',str(p/'vanilla'),'-nosteam']

@contextlib.contextmanager
def child(p,args,env=None):
    with (p/'stdout.log').open('wb') as log:
        proc=subprocess.Popen(cmd(p)+list(map(str,args)),cwd=TML,stdout=log,stderr=subprocess.STDOUT,stdin=subprocess.PIPE,env=dict(os.environ,**(env or {})),creationflags=subprocess.CREATE_NO_WINDOW)
        try: yield proc
        finally:
            if proc.poll() is None:
                if '-server' in args:
                    try: proc.communicate(b'exit\n',timeout=12)
                    except (BrokenPipeError, subprocess.TimeoutExpired): pass
                if proc.poll() is None: proc.terminate(); proc.wait(timeout=15)

def unused_port():
    with socket.socket() as s: s.bind(('127.0.0.1',0)); return s.getsockname()[1]

def wait(test,procs,timeout,reason):
    end=time.monotonic()+timeout
    while time.monotonic()<end:
        if test(): return
        for proc in procs:
            if proc.poll() is not None: raise RuntimeError(f'{reason}: PID {proc.pid} exited {proc.returncode}')
        time.sleep(.5)
    raise TimeoutError(reason)

def server_args(p,port):
    return ['-server','-ip','127.0.0.1','-port',str(port),'-noupnp','-maxplayers','2','-lang','1','-world',str(p/'Worlds/ModTestWorld.wld'),'-banlist',str(p/'banlist.txt')]

def listening(proc,port):
    rows=[line.split() for line in subprocess.check_output(['netstat','-ano','-p','tcp'],encoding='oem',errors='replace',creationflags=subprocess.CREATE_NO_WINDOW).splitlines()]
    matches=[row[1] for row in rows if len(row)==5 and row[4]==str(proc.pid) and row[2]=='0.0.0.0:0']
    if any(not ep.startswith('127.0.0.1:') for ep in matches): raise RuntimeError(f'Unexpected bind: {matches}')
    return f'127.0.0.1:{port}' in matches

def fixtures():
    run=newdir('wand-fixtures'); print(run,flush=True); p=profile(run,'fixture'); port=unused_port()
    with child(p, server_args(p,port)+['-worldname','ModTestWorld','-autocreate','1','-seed','314159']) as proc:
        wait(lambda:listening(proc,port),[proc],180,'fixture world generation'); print(f'Generated world; PID {proc.pid} loopback:{port}',flush=True)
    if not (p/'Worlds/ModTestWorld.wld').is_file(): raise RuntimeError('Missing generated world')
    return p

if __name__=='__main__': fixtures()
