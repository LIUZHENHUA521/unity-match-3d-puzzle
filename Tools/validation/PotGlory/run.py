from pathlib import Path
from http.server import ThreadingHTTPServer, BaseHTTPRequestHandler
import argparse,json,threading,subprocess,time,shutil
SOURCE=Path(__file__).resolve().parents[3]
parser=argparse.ArgumentParser();parser.add_argument('--stage',type=Path);args=parser.parse_args()
ROOT=args.stage.resolve() if args.stage else SOURCE
if ROOT!=SOURCE:
 ROOT.mkdir(parents=True,exist_ok=True)
 for directory in ('Assets','Packages','ProjectSettings'):
  subprocess.run(['rsync','-a','--delete',str(SOURCE/directory)+'/',str(ROOT/directory)+'/'],check=True)
 if not (ROOT/'Library').exists() and (SOURCE/'Library').exists():subprocess.run(['cp','-cR',str(SOURCE/'Library'),str(ROOT/'Library')],check=True)
OUT=ROOT/'work/pot-glory-validation';OUT.mkdir(parents=True,exist_ok=True)
(OUT/'mode').write_text('ready');requests=[];rank_queries=[]
class Handler(BaseHTTPRequestHandler):
 def log_message(self,*args):pass
 def do_POST(self):
  body=json.loads(self.rfile.read(int(self.headers['Content-Length'])));mode=(OUT/'mode').read_text();requests.append(self.path)
  code=200
  if self.path=='/invites/pot-leaderboards':
   if self.headers.get('Authorization')!='Bearer fixture':
    code=401;data={'ok':False,'error':'invalid fixture authorization'}
   else:
    annual=body['period']=='year'
    rank_queries.append(body['period'])
    start=1767196800000 if annual else 1796054400000
    tiers=[{'throughRank':rank,'amount':amount*(5 if annual else 1)}
           for rank,amount in zip((1,2,3,10,20,50,100),(1000,600,400,200,100,60,30))]
    policy={'active':not annual,'eligibleFrom':start if not annual else 1796666400000,
            'settlesAt':1798754400000,'tiers':tiers}
    if annual:
     if mode=='rank-year-slow':time.sleep(.65)
     if mode=='rank-year-long':time.sleep(3)
     if mode=='rank-year-empty':policy=None
     data={'ok':True,'ready':False,'updating':True,'startAt':start,'fragmentRewards':policy}
     if mode=='rank-year-error':code=503;data={'ok':False,'error':'fixture unavailable'}
    else:
     rows=[{'rank':rank,'value':(101-rank)*8,'nickname':'HTTP fixture player' if rank==1 else f'玩家 {rank}'} for rank in range(1,101)]
     data={'ok':True,'ready':True,'startAt':start,'top':rows,'mine':rows[11],'fragmentRewards':policy}
  elif self.path in ('/rewards/pot-fragments/state','/rewards/pot-fragments/ledger'):
   data={'ok':True,'balance':128,'dailyReward':5,'canClaim':True,'nextRefreshAt':60000,'nextCursor':-1}
   if self.path.endswith('/ledger'):
    time.sleep(.35)
    data['entries']=[{'kind':kind,'delta':delta,'createdAt':1796054400000-i*3600000}
                     for i,(kind,delta) in enumerate([('login',5),('ranking',100),('elite',3),('bachelor',3),('replayWatch',1),('invite',10),('redeem',-1000)])]
  elif self.path.endswith('/honors'):
   if mode=='slow':time.sleep(1)
   if mode=='error':code=503;data={'ok':False,'error':'fixture unavailable'}
   elif mode=='empty':data={'ok':True,'honors':[],'total':0}
   else:
    skip=body.get('skip',0);data={'ok':True,'total':12,'hasMore':skip==0,'honors':[{'certificate':{'certificateKey':'pot:fixture'+str(i),'certificateNo':'POT-fixture'+str(i),'recordId':'record'+str(i),'rewardTier':'elite' if i%2==0 else 'bachelor','dateKey':'2026-11-16','activeDurationMs':208000},'replayId':'a'*64 if i not in (2,3,4) else '',**({'replayState':{2:'unavailable',3:'uploading'}[i]} if i in (2,3) else {})} for i in range(skip,min(skip+10,12))]}
  else:code=503;data={'ok':False,'error':'fixture download failed'}
  content=json.dumps(data).encode();self.send_response(code);self.send_header('Content-Length',str(len(content)));self.end_headers()
  try:self.wfile.write(content)
  except BrokenPipeError:pass
server=ThreadingHTTPServer(('127.0.0.1',0),Handler);threading.Thread(target=server.serve_forever,daemon=True).start();(OUT/'endpoint').write_text('http://127.0.0.1:'+str(server.server_port))
script=ROOT/'Assets/Match3D/Editor/PotGloryValidation.cs';shutil.copy2(Path(__file__).with_name(script.name),script)
try:
 subprocess.run(['/Applications/Unity/Unity.app/Contents/MacOS/Unity','-batchmode','-projectPath',str(ROOT),'-executeMethod','PotGloryValidation.Run','-logFile',str(OUT/'unity.log')],check=True,timeout=600,cwd=ROOT)
 print((OUT/'checks.txt').read_text());assert requests.count('/pot-replays/download-start')==1
 assert rank_queries.count('month')>=2 and rank_queries.count('year')>=4, rank_queries
 assert requests.count('/rewards/pot-fragments/ledger')==1, requests
finally:
 server.shutdown();script.unlink(missing_ok=True);script.with_suffix('.cs.meta').unlink(missing_ok=True)
