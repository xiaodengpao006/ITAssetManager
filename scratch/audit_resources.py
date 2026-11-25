import os
import re

def get_keys(xaml_content):
    return set(re.findall(r'x:Key="([^"]+)"', xaml_content))

defined_keys = set()

# Load App.xaml and merged dictionaries
app_path = r"ITAssetManager.Wpf\App.xaml"
with open(app_path, "r", encoding="utf-8") as f:
    app_text = f.read()
defined_keys.update(get_keys(app_text))

merged_files = re.findall(r'Source="([^"]+)"', app_text)
for mf in merged_files:
    p = os.path.join("ITAssetManager.Wpf", mf.replace("/", "\\"))
    if os.path.exists(p):
        with open(p, "r", encoding="utf-8") as f:
            defined_keys.update(get_keys(f.read()))

# Also check any other xaml files in Themes
for root, dirs, files in os.walk(r"ITAssetManager.Wpf\Themes"):
    for file in files:
        if file.endswith(".xaml"):
            p = os.path.join(root, file)
            with open(p, "r", encoding="utf-8") as f:
                defined_keys.update(get_keys(f.read()))

missing = []
for root, dirs, files in os.walk("ITAssetManager.Wpf"):
    for file in files:
        if file.endswith(".xaml"):
            p = os.path.join(root, file)
            with open(p, "r", encoding="utf-8") as f:
                text = f.read()
            local_keys = set(defined_keys)
            local_keys.update(get_keys(text))
            
            # Find all StaticResource
            for m in re.finditer(r'\{StaticResource\s+([a-zA-Z0-9_]+)\}', text):
                res = m.group(1)
                if res not in local_keys:
                    missing.append((file, res))

print(f"TRULY MISSING: {len(missing)}")
for f, r in set(missing):
    print(f"{f}: {r}")
