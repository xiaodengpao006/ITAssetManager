lines = open('scratch/test_collect.vbs', 'r', encoding='utf-8').readlines()
for i in range(160, 175):
    if i < len(lines):
        print(f"{i+1}: {repr(lines[i])}")
