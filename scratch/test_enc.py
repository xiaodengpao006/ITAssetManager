s = open('scratch/test_collect.vbs', 'r', encoding='utf-8').read()

# Test ANSI (gb18030)
with open('scratch/test_ansi.vbs', 'wb') as f:
    f.write(s.encode('gb18030'))

import subprocess
res_ansi = subprocess.run(['cscript', '//nologo', 'scratch/test_ansi.vbs'], capture_output=True, text=True, encoding='gb18030')
print('ANSI OUT:', res_ansi.stdout)
print('ANSI ERR:', res_ansi.stderr)

# Test UTF-16 LE BOM
with open('scratch/test_utf16.vbs', 'wb') as f:
    f.write(s.encode('utf-16'))

res_utf16 = subprocess.run(['cscript', '//nologo', 'scratch/test_utf16.vbs'], capture_output=True, text=True)
print('UTF16 OUT:', res_utf16.stdout)
print('UTF16 ERR:', res_utf16.stderr)
