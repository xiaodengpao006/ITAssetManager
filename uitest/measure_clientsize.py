import re, glob, os, io

os.chdir(os.path.join(os.path.dirname(__file__), '..', 'ITAssetManager', 'Views (视图层)'))
for f in sorted(glob.glob('Form*.Designer.cs')):
    name = f.replace('.Designer.cs', '')
    if name in ('Form1', 'FormAssetDiscovery', 'FormLogin'):
        continue
    text = open(f, encoding='utf-8', errors='ignore').read()
    parts = re.findall(r'(\w+)\s*\.(Location|Size)\s*=\s*new\s+(?:System\.Drawing\.)?(?:Point|Size)\((\d+),\s*(\d+)\)', text)
    ctrl = {}
    for c, prop, v1, v2 in parts:
        if c in ('ClientSize', 'MinimumSize', 'MaximumSize'):
            continue
        ctrl.setdefault(c, {})[prop] = (int(v1), int(v2))
    maxr = maxb = 0
    for c, d in ctrl.items():
        if 'Location' in d and 'Size' in d:
            lx, ly = d['Location']; sx, sy = d['Size']
            maxr = max(maxr, lx + sx); maxb = max(maxb, ly + sy)
    m = re.search(r'(?:this\.)?ClientSize\s*=\s*new\s+(?:System\.Drawing\.)?Size\((\d+),\s*(\d+)\)', text)
    cw = ch = '?'
    if m:
        cw, ch = m.groups()
    print(f"{name:24s} 控件最大右下角=({maxr},{maxb})  ClientSize=({cw},{ch})")
