"""Play Mode checks against the local production HTTP handlers with in-memory accounts."""
from pathlib import Path
import subprocess, shutil, os

root = Path(__file__).resolve().parents[3]
server = Path(os.environ.get("POT_SERVER", root.parent / "crazyCombo/server/services/goose-server"))
out = root / "work/pot-region"
stage = out / "project"
stage.mkdir(parents=True, exist_ok=True)
for folder in ("Assets", "Packages", "ProjectSettings"):
    subprocess.run(["rsync", "-a", "--delete", str(root/folder)+"/", str(stage/folder)+"/"], check=True)
if not (stage/"Library").exists() and (root/"Library").exists():
    subprocess.run(["cp", "-cR", str(root/"Library"), str(stage/"Library")], check=True)
shutil.copy(Path(__file__).with_name("PotRegionIntegration.cs"), stage/"Assets/Match3D/Editor")
fixture = """
import {createService} from './src/server.mjs';
const rows=new Map();
const db={transaction:fn=>fn({get:async(t,id)=>structuredClone(rows.get(t+id)),set:async(t,id,u)=>rows.set(t+id,structuredClone(u))})};
const instance=createService({invites:{storeFactory:async()=>db,authenticate:async code=>code}});
instance.server.prependListener('request',req=>{req.headers['x-forwarded-for']='120.24.78.68';});
instance.server.listen(0,'127.0.0.1',()=>console.log(instance.server.address().port));
"""
report = out/"result.txt"
report.unlink(missing_ok=True)
with (out/"server.log").open("w") as log:
    proc = subprocess.Popen(["node", "--input-type=module", "-e", fixture], cwd=server,
        env={**os.environ, "POT_TRUST_PROXY":"cloudbase", "NODE_ENV":"test"}, stdout=subprocess.PIPE, text=True)
    try:
        port = int(proc.stdout.readline())
        (out/"endpoint").write_text(f"http://127.0.0.1:{port}")
        result = subprocess.run(["/Applications/Unity/Unity.app/Contents/MacOS/Unity", "-batchmode",
            "-projectPath", str(stage), "-executeMethod", "PotRegionIntegration.Run",
            "-logFile", str(out/"unity.log")], cwd=stage, timeout=480)
    finally:
        proc.terminate()
        log.write(proc.communicate()[0])
print(report.read_text() if report.exists() else "Check work/pot-region/unity.log")
if result.returncode or not report.read_text().endswith("COMPLETE\n"):
    raise SystemExit(1)
