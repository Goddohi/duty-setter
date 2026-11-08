"""Negative compilation test: each pure project must reject four forbidden APIs."""
from pathlib import Path
import subprocess
root=Path(__file__).resolve().parents[2]
for name in ('Domain','Engine'):
 folder=root/f'src/DutySetter.{name}'
 probe=folder/'BannedApiVerificationProbe.cs'
 assert not probe.exists()
 try:
  probe.write_text('namespace AnalyzerVerification; internal static class Probe { static void Run() { _ = System.DateTime.Now; _ = System.DateTime.UtcNow; _ = new System.Random(); _ = System.IO.File.ReadAllText("probe"); } }',encoding='utf-8')
  result=subprocess.run(['dotnet','build',str(folder),'-c','Release','--no-restore'],capture_output=True)
  assert result.returncode!=0 and result.stdout.count(b'error RS0030')>=4, result.stdout.decode(errors='replace')
 finally:
  probe.unlink()
 print(f'PASS {name}: DateTime.Now/UtcNow, Random, File rejected by RS0030')
