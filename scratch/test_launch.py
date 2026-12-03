import subprocess
import time
import os

exe_path = os.path.abspath(r"release\Wpf\ITAssetManager.Wpf.exe")
print(f"Launching {exe_path}...")
p = subprocess.Popen([exe_path], cwd=os.path.dirname(exe_path))

time.sleep(3)
poll = p.poll()
print(f"Process poll status after 3s: {poll}")

# Terminate cleanly
p.terminate()
try:
    p.wait(timeout=2)
except subprocess.TimeoutExpired:
    p.kill()

print("Process terminated cleanly.")
