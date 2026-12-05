import sys
import xml.etree.ElementTree as ET

ns = {'t': 'http://microsoft.com/schemas/VisualStudio/TeamTest/2010'}
tree = ET.parse(sys.argv[1])
for r in tree.getroot().iter('{http://microsoft.com/schemas/VisualStudio/TeamTest/2010}UnitTestResult'):
    if r.get('outcome') != 'Failed':
        continue
    name = r.get('testName')
    msg = r.find('.//t:ErrorInfo/t:Message', ns)
    out = r.find('.//t:StdOut', ns)
    print('=== ' + name)
    print((msg.text or '')[:700] if msg is not None else '')
    if out is not None and out.text:
        lines = [l for l in out.text.splitlines() if l.strip()]
        print('\n'.join(lines[:12]))
