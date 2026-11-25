with open('scratch/test_collect.vbs', 'r', encoding='utf-8') as f:
    s = f.read()

s = s.replace('cleanSN = Replace(cleanSN, """", "_")', 'cleanSN = Replace(cleanSN, Chr(34), "_")')
s = s.replace('res = Replace(res, """", "\\""")', 'res = Replace(res, Chr(34), "\\" & Chr(34))')

# ensure CRLF
s = s.replace('\r\n', '\n').replace('\n', '\r\n')

with open('scratch/test_collect.vbs', 'wb') as f:
    f.write(s.encode('utf-8'))

import subprocess
res = subprocess.run(['cscript', '//nologo', 'scratch/test_collect.vbs'], capture_output=True, text=True)
print('OUT:', res.stdout)
print('ERR:', res.stderr)
